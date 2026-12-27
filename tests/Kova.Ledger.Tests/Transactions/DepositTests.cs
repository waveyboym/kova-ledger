using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Kova.Ledger.Workflows.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class DepositTests(DatabaseFixture database)
{
    private const long LargestAllowedAmountInCents = 9_999_999_999;

    [Fact]
    public async Task A_deposit_is_saved_as_a_settled_transaction_from_the_bank_to_the_customer()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        int transactionId = await DepositAsync(context, customerAccount.Id, amountInCents: 5000, OwnerIdOf(customerAccount));

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction savedDeposit = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == transactionId);

        Assert.Equal(TransactionType.Deposit, savedDeposit.Type);
        Assert.Equal(TransactionStatus.Settled, savedDeposit.Status);
        Assert.Equal(LedgerTestData.BankAccountId, savedDeposit.SourceAccountId);
        Assert.Equal(customerAccount.Id, savedDeposit.DestinationAccountId);
        Assert.Equal(5000, savedDeposit.AmountInCents);
        Assert.Equal(customerAccount.CustomerId, savedDeposit.InitiatedBy);
        Assert.NotNull(savedDeposit.SettledAt);
    }

    [Fact]
    public async Task A_deposit_posts_one_journal_entry_that_debits_the_bank_and_credits_the_customer()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        int transactionId = await DepositAsync(context, customerAccount.Id, amountInCents: 5000, OwnerIdOf(customerAccount));

        await using KovaDbContext freshContext = database.CreateContext();
        JournalEntry savedEntry = await freshContext.JournalEntries.SingleAsync(entry => entry.TransactionId == transactionId);
        List<LedgerLine> savedLines = await freshContext.LedgerLines
            .Where(line => line.JournalEntryId == savedEntry.Id)
            .ToListAsync();
        LedgerLine debit = savedLines.Single(line => line.Direction == LedgerLineDirection.Debit);
        LedgerLine credit = savedLines.Single(line => line.Direction == LedgerLineDirection.Credit);

        Assert.Equal(2, savedLines.Count);
        Assert.Equal(LedgerTestData.BankAccountId, debit.AccountId);
        Assert.Equal(5000, debit.AmountInCents);
        Assert.Equal(customerAccount.Id, credit.AccountId);
        Assert.Equal(5000, credit.AmountInCents);
    }

    [Fact]
    public async Task A_deposit_raises_the_customers_balance_and_the_banks_balance_by_its_amount()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        long bankBalanceBeforeInCents = await LedgerTestData.GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);

        await DepositAsync(context, customerAccount.Id, amountInCents: 5000, OwnerIdOf(customerAccount));

        long customerBalanceInCents = await LedgerTestData.GetBalanceInCentsAsync(context, customerAccount.Id);
        long bankBalanceAfterInCents = await LedgerTestData.GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);

        Assert.Equal(5000, customerBalanceInCents);
        Assert.Equal(5000, bankBalanceAfterInCents - bankBalanceBeforeInCents);
    }

    [Fact]
    public async Task A_customer_can_deposit_into_an_account_they_do_not_own()
    {
        await using KovaDbContext context = database.CreateContext();
        Account depositorAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account receivingAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        int transactionId = await DepositAsync(context, receivingAccount.Id, amountInCents: 5000, OwnerIdOf(depositorAccount));

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction savedDeposit = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == transactionId);
        long receivingBalanceInCents = await LedgerTestData.GetBalanceInCentsAsync(freshContext, receivingAccount.Id);
        long depositorBalanceInCents = await LedgerTestData.GetBalanceInCentsAsync(freshContext, depositorAccount.Id);

        Assert.Equal(depositorAccount.CustomerId, savedDeposit.InitiatedBy);
        Assert.Equal(receivingAccount.Id, savedDeposit.DestinationAccountId);
        Assert.Equal(5000, receivingBalanceInCents);
        Assert.Equal(0, depositorBalanceInCents);
    }

    [Fact]
    public async Task No_settled_transaction_or_journal_entry_remains_when_the_ledger_lines_cannot_be_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositorCustomerId = OwnerIdOf(customerAccount);

        await Assert.ThrowsAsync<LedgerLinesCouldNotBeSavedException>(() => DepositWhenLedgerLinesCannotBeSavedAsync(context, customerAccount.Id, amountInCents: 5000, depositorCustomerId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.DestinationAccountId == customerAccount.Id && transaction.Status == TransactionStatus.Settled));
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.Transaction!.DestinationAccountId == customerAccount.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task A_deposit_of_zero_or_less_is_rejected_and_nothing_is_saved(long amountInCents)
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositorCustomerId = OwnerIdOf(customerAccount);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => DepositAsync(context, customerAccount.Id, amountInCents, depositorCustomerId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.DestinationAccountId == customerAccount.Id));
    }

    [Fact]
    public async Task A_deposit_of_the_largest_allowed_amount_is_accepted()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await DepositAsync(context, customerAccount.Id, LargestAllowedAmountInCents, OwnerIdOf(customerAccount));

        long customerBalanceInCents = await LedgerTestData.GetBalanceInCentsAsync(context, customerAccount.Id);
        Assert.Equal(LargestAllowedAmountInCents, customerBalanceInCents);
    }

    [Fact]
    public async Task A_deposit_above_the_largest_allowed_amount_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositorCustomerId = OwnerIdOf(customerAccount);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => DepositAsync(context, customerAccount.Id, LargestAllowedAmountInCents + 1, depositorCustomerId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.DestinationAccountId == customerAccount.Id));
    }

    [Fact]
    public async Task A_deposit_into_an_account_that_does_not_exist_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account depositorAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositorCustomerId = OwnerIdOf(depositorAccount);
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<InvalidOperationException>(() => DepositAsync(context, accountIdThatDoesNotExist, amountInCents: 5000, depositorCustomerId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.InitiatedBy == depositorCustomerId));
    }

    [Fact]
    public async Task A_deposit_into_the_banks_own_account_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account depositorAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositorCustomerId = OwnerIdOf(depositorAccount);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => DepositAsync(context, LedgerTestData.BankAccountId, amountInCents: 5000, depositorCustomerId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.InitiatedBy == depositorCustomerId));
    }

    private static int OwnerIdOf(Account customerAccount)
    {
        return customerAccount.CustomerId!.Value;
    }

    private static Task<int> DepositAsync(KovaDbContext context, int destinationAccountId, long amountInCents, int depositorCustomerId)
    {
        return DepositAsync(TransactionTestData.CreateWorkflow(context), destinationAccountId, amountInCents, depositorCustomerId);
    }

    private static Task<int> DepositWhenLedgerLinesCannotBeSavedAsync(KovaDbContext context, int destinationAccountId, long amountInCents, int depositorCustomerId)
    {
        return DepositAsync(TransactionTestData.CreateWorkflowWhoseLedgerLinesCannotBeSaved(context), destinationAccountId, amountInCents, depositorCustomerId);
    }

    private static async Task<int> DepositAsync(TransactionWorkflow workflow, int destinationAccountId, long amountInCents, int depositorCustomerId)
    {
        CreateDepositResult result = await workflow.DepositAsync(new CreateDepositCommand
        {
            CustomerId = depositorCustomerId,
            CreditAccountId = destinationAccountId,
            AmountInCents = amountInCents,
            Description = $"Deposit of {amountInCents} cents to account {destinationAccountId}",
            IdempotencyKey = Guid.NewGuid()
        });

        return result.TransactionId;
    }
}

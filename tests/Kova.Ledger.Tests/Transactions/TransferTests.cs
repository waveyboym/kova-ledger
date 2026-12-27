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
public class TransferTests(DatabaseFixture database)
{
    private const long LargestAllowedAmountInCents = 9_999_999_999;

    [Fact]
    public async Task A_transfer_is_saved_as_a_settled_transaction_from_the_sender_to_the_receiver()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        int transactionId = await TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents: 2000);

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction savedTransfer = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == transactionId);

        Assert.Equal(TransactionType.TransferInternal, savedTransfer.Type);
        Assert.Equal(TransactionStatus.Settled, savedTransfer.Status);
        Assert.Equal(senderAccount.Id, savedTransfer.SourceAccountId);
        Assert.Equal(receiverAccount.Id, savedTransfer.DestinationAccountId);
        Assert.Equal(2000, savedTransfer.AmountInCents);
        Assert.Equal(senderAccount.CustomerId, savedTransfer.InitiatedBy);
        Assert.NotNull(savedTransfer.SettledAt);
    }

    [Fact]
    public async Task A_transfer_posts_one_journal_entry_that_debits_the_sender_and_credits_the_receiver()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        int transactionId = await TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents: 2000);

        await using KovaDbContext freshContext = database.CreateContext();
        JournalEntry savedEntry = await freshContext.JournalEntries.SingleAsync(entry => entry.TransactionId == transactionId);
        List<LedgerLine> savedLines = await freshContext.LedgerLines
            .Where(line => line.JournalEntryId == savedEntry.Id)
            .ToListAsync();
        LedgerLine debit = savedLines.Single(line => line.Direction == LedgerLineDirection.Debit);
        LedgerLine credit = savedLines.Single(line => line.Direction == LedgerLineDirection.Credit);

        Assert.Equal(2, savedLines.Count);
        Assert.Equal(senderAccount.Id, debit.AccountId);
        Assert.Equal(2000, debit.AmountInCents);
        Assert.Equal(receiverAccount.Id, credit.AccountId);
        Assert.Equal(2000, credit.AmountInCents);
    }

    [Fact]
    public async Task A_transfer_moves_its_amount_from_the_sender_to_the_receiver_and_leaves_the_banks_balance_unchanged()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        long bankBalanceBeforeInCents = await LedgerTestData.GetBalanceInCentsAsync(context, LedgerTestData.BankAccountId);

        await TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents: 2000);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
        Assert.Equal(bankBalanceBeforeInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, LedgerTestData.BankAccountId));
    }

    [Fact]
    public async Task A_transfer_of_the_senders_whole_balance_is_accepted()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents: 5000);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_of_more_than_the_senders_balance_is_rejected_and_no_money_moves()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents: 5001));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id && transaction.Status == TransactionStatus.Settled));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task A_transfer_of_zero_or_less_is_rejected_and_nothing_is_saved(long amountInCents)
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => TransferAsync(context, senderAccount.Id, receiverAccount.Id, amountInCents));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id));
    }

    [Fact]
    public async Task A_transfer_above_the_largest_allowed_amount_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, LargestAllowedAmountInCents);
        await LedgerTestData.DebitBankAndCreditCustomerAsync(context, senderAccount, amountInCents: 1);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => TransferAsync(context, senderAccount.Id, receiverAccount.Id, LargestAllowedAmountInCents + 1));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id));
    }

    [Fact]
    public async Task A_transfer_from_an_account_that_does_not_exist_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(context, accountIdThatDoesNotExist, receiverAccount.Id, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.DestinationAccountId == receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_to_an_account_that_does_not_exist_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(context, senderAccount.Id, accountIdThatDoesNotExist, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id));
    }

    [Fact]
    public async Task A_transfer_to_the_same_account_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => TransferAsync(context, senderAccount.Id, senderAccount.Id, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id));
    }

    [Fact]
    public async Task A_transfer_from_the_banks_own_account_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => TransferAsync(context, LedgerTestData.BankAccountId, receiverAccount.Id, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.DestinationAccountId == receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_to_the_banks_own_account_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => TransferAsync(context, senderAccount.Id, LedgerTestData.BankAccountId, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id));
    }

    [Fact]
    public async Task No_settled_transaction_or_journal_entry_remains_when_the_ledger_lines_cannot_be_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        TransactionWorkflow workflow = TransactionTestData.CreateWorkflowWhoseLedgerLinesCannotBeSaved(context);

        await Assert.ThrowsAsync<LedgerLinesCouldNotBeSavedException>(() => TransferAsync(workflow, senderAccount.Id, receiverAccount.Id, amountInCents: 2000));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.Transactions.AnyAsync(transaction => transaction.SourceAccountId == senderAccount.Id && transaction.Status == TransactionStatus.Settled));
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.Transaction!.SourceAccountId == senderAccount.Id));
    }

    private static Task<int> TransferAsync(KovaDbContext context, int senderAccountId, int receiverAccountId, long amountInCents)
    {
        return TransferAsync(TransactionTestData.CreateWorkflow(context), senderAccountId, receiverAccountId, amountInCents);
    }

    private static async Task<int> TransferAsync(TransactionWorkflow workflow, int senderAccountId, int receiverAccountId, long amountInCents)
    {
        CreateTransferResult result = await workflow.TransferAsync(new CreateTransferCommand
        {
            DebitAccountId = senderAccountId,
            CreditAccountId = receiverAccountId,
            AmountInCents = amountInCents,
            Description = $"Transfer of {amountInCents} cents from account {senderAccountId} to account {receiverAccountId}",
            IdempotencyKey = Guid.NewGuid()
        });

        return result.TransactionId;
    }
}

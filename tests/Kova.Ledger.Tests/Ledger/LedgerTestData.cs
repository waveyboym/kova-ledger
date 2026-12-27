using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Customers;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Repositories.Accounts;
using Kova.Ledger.Repositories.Common;
using Kova.Ledger.Repositories.Ledger;
using Kova.Ledger.Services.Accounts;
using Kova.Ledger.Services.Ledger;
using Kova.Ledger.Workflows.Ledger;

namespace Kova.Ledger.Tests.Ledger;

internal static class LedgerTestData
{
    public const int BankAccountId = 1;

    public static LedgerWorkflow CreateWorkflow(KovaDbContext context)
    {
        return CreateWorkflow(context, new LedgerLineRepository(context));
    }

    public static LedgerWorkflow CreateWorkflowWhoseLedgerLinesCannotBeSaved(KovaDbContext context)
    {
        return CreateWorkflow(context, new LedgerLineRepositoryThatCannotSave(new LedgerLineRepository(context)));
    }

    public static LedgerWorkflow CreateWorkflow(KovaDbContext context, ILedgerLineRepository ledgerLineRepository)
    {
        return new LedgerWorkflow(
            new JournalEntryService(new JournalEntryRepository(context)),
            new LedgerLineService(ledgerLineRepository),
            new AccountService(new AccountRepository(context)),
            new DatabaseTransactionStarter(context));
    }

    public static async Task<long> GetBalanceInCentsAsync(KovaDbContext context, int accountId)
    {
        GetBalanceResult result = await CreateWorkflow(context).GetBalanceAsync(new GetBalanceQuery { AccountId = accountId });

        return result.BalanceInCents;
    }

    public static async Task<Account> SaveCustomerAccountAsync(KovaDbContext context)
    {
        Customer customer = new() { PublicId = Guid.NewGuid(), Name = "Ledger test", CreatedAt = DateTime.UtcNow };
        Account customerAccount = new() { PublicId = Guid.NewGuid(), Customer = customer, OpenedAt = DateTime.UtcNow };
        context.Accounts.Add(customerAccount);
        await context.SaveChangesAsync();

        return customerAccount;
    }

    public static async Task<Account> SaveCustomerAccountWithBalanceAsync(KovaDbContext context, long balanceInCents)
    {
        Account customerAccount = await SaveCustomerAccountAsync(context);
        await DebitBankAndCreditCustomerAsync(context, customerAccount, balanceInCents);

        return customerAccount;
    }

    public static async Task<Transaction> SaveDepositAsync(KovaDbContext context)
    {
        Customer customer = new() { PublicId = Guid.NewGuid(), Name = "Journal posting test", CreatedAt = DateTime.UtcNow };
        Account customerAccount = new() { PublicId = Guid.NewGuid(), Customer = customer, OpenedAt = DateTime.UtcNow };
        Transaction deposit = new()
        {
            PublicId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid(),
            Type = TransactionType.Deposit,
            Status = TransactionStatus.Settled,
            SourceAccountId = 1,
            DestinationAccount = customerAccount,
            AmountInCents = 5000,
            InitiatedByCustomer = customer,
            InitiatedAt = DateTime.UtcNow,
        };
        context.Transactions.Add(deposit);
        await context.SaveChangesAsync();

        return deposit;
    }

    public static Task DebitBankAndCreditCustomerAsync(KovaDbContext context, Account customerAccount, long amountInCents)
    {
        return PostAsync(context, TransactionType.Deposit, debitAccountId: BankAccountId, creditAccountId: customerAccount.Id, amountInCents, customerAccount);
    }

    public static Task DebitCustomerAndCreditBankAsync(KovaDbContext context, Account customerAccount, long amountInCents)
    {
        return PostAsync(context, TransactionType.TransferInternal, debitAccountId: customerAccount.Id, creditAccountId: BankAccountId, amountInCents, customerAccount);
    }

    private static async Task PostAsync(KovaDbContext context, TransactionType type, int debitAccountId, int creditAccountId, long amountInCents, Account customerAccount)
    {
        Transaction transaction = new()
        {
            PublicId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid(),
            Type = type,
            Status = TransactionStatus.Settled,
            SourceAccountId = debitAccountId,
            DestinationAccountId = creditAccountId,
            AmountInCents = amountInCents,
            InitiatedByCustomer = customerAccount.Customer,
            InitiatedAt = DateTime.UtcNow,
        };
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();

        await CreateWorkflow(context).PostLedgerAsync(new PostLedgerCommand
        {
            TransactionId = transaction.Id,
            SourceAccountId = transaction.SourceAccountId,
            DestinationAccountId = transaction.DestinationAccountId,
            AmountInCents = transaction.AmountInCents,
            Description = "Test journal entry",
            CreatedBy = transaction.InitiatedBy,
        });
    }
}

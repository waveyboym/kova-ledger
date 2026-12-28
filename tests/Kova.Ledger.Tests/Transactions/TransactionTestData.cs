using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Repositories.Accounts;
using Kova.Ledger.Repositories.Common;
using Kova.Ledger.Repositories.Ledger;
using Kova.Ledger.Repositories.Transactions;
using Kova.Ledger.Services.Accounts;
using Kova.Ledger.Services.Ledger;
using Kova.Ledger.Services.Transactions;
using Kova.Ledger.Tests.Ledger;
using Kova.Ledger.Workflows.Transactions;

namespace Kova.Ledger.Tests.Transactions;

internal static class TransactionTestData
{
    public static TransactionWorkflow CreateWorkflow(KovaDbContext context)
    {
        return CreateWorkflow(context, new LedgerLineRepository(context));
    }

    public static TransactionWorkflow CreateWorkflowWhoseLedgerLinesCannotBeSaved(KovaDbContext context)
    {
        return CreateWorkflow(context, new LedgerLineRepositoryThatCannotSave(new LedgerLineRepository(context)));
    }

    private static TransactionWorkflow CreateWorkflow(KovaDbContext context, ILedgerLineRepository ledgerLineRepository)
    {
        return new TransactionWorkflow(
            new LedgerLineService(new LedgerLineRepository(context)),
            LedgerTestData.CreateWorkflow(context, ledgerLineRepository),
            new TransactionService(new TransactionRepository(context)),
            new AccountService(new AccountRepository(context)),
            new AccountLockService(new AccountLockRepository(context)),
            new DatabaseTransactionStarter(context));
    }
}

using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Kova.Ledger.Workflows.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class ConcurrentReversalTests(DatabaseFixture database)
{
    private const long TransferAmountInCents = 100;

    [Fact]
    public async Task Twenty_reversals_of_one_transfer_at_once_with_different_keys_settle_exactly_once()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(senderAccount, receiverAccount);
        List<CreateReversalCommand> reversals = [];
        for (int number = 0; number < 20; number++)
        {
            reversals.Add(ReversalOf(transferId));
        }

        bool[] outcomes = await database.RunAtOnceAsync(reversals, ReverseOrBeRefusedAsync);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Single(outcomes, settled => settled);
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task The_same_reversal_sent_twenty_times_at_once_settles_once_and_every_call_gets_the_same_transaction()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(senderAccount, receiverAccount);
        CreateReversalCommand reversal = ReversalOf(transferId);
        List<CreateReversalCommand> sameReversalTwentyTimes = [.. Enumerable.Repeat(reversal, 20)];

        CreateReversalResult[] results = await database.RunAtOnceAsync(
            sameReversalTwentyTimes,
            (requestContext, request) => TransactionTestData.CreateWorkflow(requestContext).ReverseAsync(request));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.All(results, result => Assert.Equal(results[0].TransactionId, result.TransactionId));
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task Reversals_and_transfers_out_of_one_account_at_once_never_overdraw_it()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 10 * TransferAmountInCents);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        List<Func<TransactionWorkflow, Task>> requests = [];
        for (int number = 0; number < 10; number++)
        {
            int transferId = await TransferAsync(senderAccount, receiverAccount);
            CreateReversalCommand reversal = ReversalOf(transferId);
            CreateTransferCommand transferOut = TransferBetween(receiverAccount, thirdAccount);
            requests.Add(workflow => workflow.ReverseAsync(reversal));
            requests.Add(workflow => workflow.TransferAsync(transferOut));
        }

        await database.RunAtOnceAsync(requests, RunOrBeRefusedAsync);

        await using KovaDbContext freshContext = database.CreateContext();
        int settledReversals = await CountSettledFromAsync(freshContext, receiverAccount, TransactionType.Reversal);
        int settledTransfersOut = await CountSettledFromAsync(freshContext, receiverAccount, TransactionType.TransferInternal);
        Assert.Equal(10, settledReversals + settledTransfersOut);
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
        Assert.Equal(settledReversals * TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(settledTransfersOut * TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, thirdAccount.Id));
    }

    [Fact]
    public async Task Reversals_of_unrelated_transfers_at_once_all_settle()
    {
        await using KovaDbContext context = database.CreateContext();
        List<(Account Sender, Account Receiver, int TransferId)> transfers = [];
        for (int number = 0; number < 20; number++)
        {
            Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: TransferAmountInCents);
            Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
            int transferId = await TransferAsync(senderAccount, receiverAccount);
            transfers.Add((senderAccount, receiverAccount, transferId));
        }

        List<CreateReversalCommand> reversals = [.. transfers.Select(transfer => ReversalOf(transfer.TransferId))];

        await database.RunAtOnceAsync(
            reversals,
            (requestContext, request) => TransactionTestData.CreateWorkflow(requestContext).ReverseAsync(request));

        await using KovaDbContext freshContext = database.CreateContext();
        foreach ((Account sender, Account receiver, int transferId) in transfers)
        {
            Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
            Assert.Equal(TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, sender.Id));
            Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiver.Id));
        }
    }

    private static CreateReversalCommand ReversalOf(int transactionId)
    {
        return new CreateReversalCommand
        {
            ReversesTransactionId = transactionId,
            Description = $"Reversal of transaction {transactionId}",
            IdempotencyKey = Guid.NewGuid()
        };
    }

    private static CreateTransferCommand TransferBetween(Account senderAccount, Account receiverAccount)
    {
        return new CreateTransferCommand
        {
            DebitAccountId = senderAccount.Id,
            CreditAccountId = receiverAccount.Id,
            AmountInCents = TransferAmountInCents,
            Description = $"Transfer of {TransferAmountInCents} cents from account {senderAccount.Id} to account {receiverAccount.Id}",
            IdempotencyKey = Guid.NewGuid()
        };
    }

    private async Task<int> TransferAsync(Account senderAccount, Account receiverAccount)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateTransferResult result = await TransactionTestData.CreateWorkflow(requestContext).TransferAsync(TransferBetween(senderAccount, receiverAccount));

        return result.TransactionId;
    }

    private static Task<bool> ReverseOrBeRefusedAsync(KovaDbContext context, CreateReversalCommand reversal)
    {
        return RunOrBeRefusedAsync(context, workflow => workflow.ReverseAsync(reversal));
    }

    private static async Task<bool> RunOrBeRefusedAsync(KovaDbContext context, Func<TransactionWorkflow, Task> request)
    {
        try
        {
            await request(TransactionTestData.CreateWorkflow(context));

            return true;
        }
        catch (Exception refusal) when (refusal is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static Task<int> CountSettledReversalsOfAsync(KovaDbContext context, int transactionId)
    {
        return context.Transactions.CountAsync(transaction =>
            transaction.Type == TransactionType.Reversal
            && transaction.ReversesTransactionId == transactionId
            && transaction.Status == TransactionStatus.Settled);
    }

    private static Task<int> CountSettledFromAsync(KovaDbContext context, Account sourceAccount, TransactionType type)
    {
        return context.Transactions.CountAsync(transaction =>
            transaction.Type == type
            && transaction.SourceAccountId == sourceAccount.Id
            && transaction.Status == TransactionStatus.Settled);
    }
}

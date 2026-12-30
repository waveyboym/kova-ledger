using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class ConcurrentTransferTests(DatabaseFixture database)
{
    private const long TransferAmountInCents = 100;
    private const string BalanceRefusalReason = "insufficient funds";

    [Fact]
    public async Task Exactly_fifty_of_one_hundred_transfers_at_once_settle_when_the_sender_can_afford_fifty()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 50 * TransferAmountInCents);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        List<CreateTransferCommand> transfers = [];
        for (int number = 0; number < 100; number++)
        {
            transfers.Add(TransferBetween(senderAccount, receiverAccount));
        }

        List<InvalidOperationException> refusals = await TransferAllAtOnceAsync(transfers);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(50, await CountSettledTransfersFromAsync(freshContext, senderAccount));
        Assert.Equal(50, refusals.Count);
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(50 * TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task Fifty_of_one_hundred_transfers_at_once_are_saved_as_failed_when_the_sender_can_afford_fifty()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 50 * TransferAmountInCents);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        List<CreateTransferCommand> transfers = [];
        for (int number = 0; number < 100; number++)
        {
            transfers.Add(TransferBetween(senderAccount, receiverAccount));
        }

        await TransferAllAtOnceAsync(transfers);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(50, await CountSettledTransfersFromAsync(freshContext, senderAccount));
        Assert.Equal(50, await CountFailedTransfersFromAsync(freshContext, senderAccount));
    }

    [Fact]
    public async Task Transfers_in_opposite_directions_at_once_all_settle()
    {
        await using KovaDbContext context = database.CreateContext();
        Account firstAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 50 * TransferAmountInCents);
        Account secondAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 50 * TransferAmountInCents);
        List<CreateTransferCommand> transfers = [];
        for (int pair = 0; pair < 50; pair++)
        {
            transfers.Add(TransferBetween(firstAccount, secondAccount));
            transfers.Add(TransferBetween(secondAccount, firstAccount));
        }

        List<InvalidOperationException> refusals = await TransferAllAtOnceAsync(transfers);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Empty(refusals);
        Assert.Equal(50, await CountSettledTransfersFromAsync(freshContext, firstAccount));
        Assert.Equal(50, await CountSettledTransfersFromAsync(freshContext, secondAccount));
        Assert.Equal(50 * TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstAccount.Id));
        Assert.Equal(50 * TransferAmountInCents, await LedgerTestData.GetBalanceInCentsAsync(freshContext, secondAccount.Id));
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

    private async Task<List<InvalidOperationException>> TransferAllAtOnceAsync(List<CreateTransferCommand> transfers)
    {
        InvalidOperationException?[] outcomes = await database.RunAtOnceAsync(transfers, TransferOrGetRefusalAsync);

        return [.. outcomes.OfType<InvalidOperationException>()];
    }

    private static async Task<InvalidOperationException?> TransferOrGetRefusalAsync(KovaDbContext context, CreateTransferCommand transfer)
    {
        try
        {
            await TransactionTestData.CreateWorkflow(context).TransferAsync(transfer);

            return null;
        }
        catch (InvalidOperationException refusal) when (refusal.Message.Contains(BalanceRefusalReason, StringComparison.OrdinalIgnoreCase))
        {
            return refusal;
        }
    }

    private static Task<int> CountSettledTransfersFromAsync(KovaDbContext context, Account senderAccount)
    {
        return context.Transactions.CountAsync(transaction => transaction.SourceAccountId == senderAccount.Id && transaction.Status == TransactionStatus.Settled);
    }

    private static Task<int> CountFailedTransfersFromAsync(KovaDbContext context, Account senderAccount)
    {
        return context.Transactions.CountAsync(transaction => transaction.SourceAccountId == senderAccount.Id && transaction.Status == TransactionStatus.Failed);
    }
}

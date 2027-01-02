using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Kova.Ledger.Workflows.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class FailedTransferTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_transfer_refused_for_balance_is_saved_as_a_failed_transaction_with_a_reason()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(transfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction? failedTransfer = await freshContext.Transactions.SingleOrDefaultAsync(transaction => transaction.IdempotencyKey == transfer.IdempotencyKey);
        Assert.NotNull(failedTransfer);
        Assert.Equal(TransactionStatus.Failed, failedTransfer.Status);
        Assert.NotNull(failedTransfer.FailedAt);
        Assert.False(string.IsNullOrWhiteSpace(failedTransfer.FailureReason));
        Assert.Null(failedTransfer.SettledAt);
        Assert.Equal(senderAccount.Id, failedTransfer.SourceAccountId);
        Assert.Equal(receiverAccount.Id, failedTransfer.DestinationAccountId);
        Assert.Equal(5000, failedTransfer.AmountInCents);
    }

    [Fact]
    public async Task A_transfer_refused_for_balance_posts_no_journal_entry_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(transfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.Transaction!.IdempotencyKey == transfer.IdempotencyKey));
        Assert.Equal(1000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_settled_transfer_has_no_failed_time_and_no_failure_reason()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 2000);

        await TransferAsync(transfer);

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction settledTransfer = await freshContext.Transactions.SingleAsync(transaction => transaction.IdempotencyKey == transfer.IdempotencyKey);
        Assert.Equal(TransactionStatus.Settled, settledTransfer.Status);
        Assert.Null(settledTransfer.FailedAt);
        Assert.Null(settledTransfer.FailureReason);
    }

    [Fact]
    public async Task A_failed_transfer_sent_again_with_the_same_key_gets_the_same_refusal_even_when_the_balance_now_covers_it()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);
        InvalidOperationException firstRefusal = await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(transfer));
        await DepositAsync(senderAccount, amountInCents: 10000);

        InvalidOperationException secondRefusal = await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(transfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstRefusal.Message, secondRefusal.Message);
        Assert.Equal(TransactionStatus.Failed, Assert.Single(await GetStatusesOfTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey)));
        Assert.Equal(11000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_failed_transfer_sent_again_with_the_same_key_on_one_context_gets_the_same_refusal()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);
        await using KovaDbContext sharedContext = database.CreateContext();
        TransactionWorkflow workflow = TransactionTestData.CreateWorkflow(sharedContext);
        InvalidOperationException firstRefusal = await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.TransferAsync(transfer));

        InvalidOperationException secondRefusal = await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.TransferAsync(transfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstRefusal.Message, secondRefusal.Message);
        Assert.Equal(TransactionStatus.Failed, Assert.Single(await GetStatusesOfTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey)));
        Assert.Equal(1000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_failed_transfers_key_reused_for_a_different_transfer_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account firstReceiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account otherReceiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand failedTransfer = TransferBetween(senderAccount, firstReceiverAccount, amountInCents: 5000);
        CreateTransferCommand otherTransfer = TransferBetween(senderAccount, otherReceiverAccount, amountInCents: 100);
        otherTransfer.IdempotencyKey = failedTransfer.IdempotencyKey;
        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(failedTransfer));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TransferAsync(otherTransfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(TransactionStatus.Failed, Assert.Single(await GetStatusesOfTransactionsWithKeyAsync(freshContext, failedTransfer.IdempotencyKey)));
        Assert.Equal(1000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstReceiverAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, otherReceiverAccount.Id));
    }

    [Fact]
    public async Task The_same_unaffordable_transfer_sent_twenty_times_at_once_fails_once_and_every_call_gets_the_same_refusal()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);
        List<CreateTransferCommand> sameTransferTwentyTimes = [.. Enumerable.Repeat(transfer, 20)];

        string?[] refusals = await database.RunAtOnceAsync(sameTransferTwentyTimes, TransferAndGetRefusalAsync);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.All(refusals, refusal => Assert.NotNull(refusal));
        Assert.All(refusals, refusal => Assert.Equal(refusals[0], refusal));
        Assert.Equal(TransactionStatus.Failed, Assert.Single(await GetStatusesOfTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey)));
        Assert.Equal(1000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    private static async Task<string?> TransferAndGetRefusalAsync(KovaDbContext context, CreateTransferCommand transfer)
    {
        try
        {
            await TransactionTestData.CreateWorkflow(context).TransferAsync(transfer);

            return null;
        }
        catch (InvalidOperationException refusal)
        {
            return refusal.Message;
        }
    }

    private static CreateTransferCommand TransferBetween(Account senderAccount, Account receiverAccount, long amountInCents)
    {
        return new CreateTransferCommand
        {
            DebitAccountId = senderAccount.Id,
            CreditAccountId = receiverAccount.Id,
            AmountInCents = amountInCents,
            Description = $"Transfer of {amountInCents} cents from account {senderAccount.Id} to account {receiverAccount.Id}",
            IdempotencyKey = Guid.NewGuid()
        };
    }

    private async Task TransferAsync(CreateTransferCommand transfer)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        await TransactionTestData.CreateWorkflow(requestContext).TransferAsync(transfer);
    }

    private async Task DepositAsync(Account customerAccount, long amountInCents)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        await TransactionTestData.CreateWorkflow(requestContext).DepositAsync(new CreateDepositCommand
        {
            CustomerId = customerAccount.CustomerId!.Value,
            CreditAccountId = customerAccount.Id,
            AmountInCents = amountInCents,
            Description = $"Deposit of {amountInCents} cents into account {customerAccount.Id}",
            IdempotencyKey = Guid.NewGuid()
        });
    }

    private static Task<List<TransactionStatus>> GetStatusesOfTransactionsWithKeyAsync(KovaDbContext context, Guid idempotencyKey)
    {
        return context.Transactions
            .Where(transaction => transaction.IdempotencyKey == idempotencyKey)
            .Select(transaction => transaction.Status)
            .ToListAsync();
    }
}

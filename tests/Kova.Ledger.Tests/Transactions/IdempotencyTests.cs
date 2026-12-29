using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class IdempotencyTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_transfer_sent_again_with_the_same_key_returns_the_first_transaction_and_moves_no_more_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 2000);

        int firstTransactionId = await TransferAsync(transfer);
        int secondTransactionId = await TransferAsync(transfer);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstTransactionId, secondTransactionId);
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_deposit_sent_again_with_the_same_key_returns_the_first_transaction_and_adds_no_more_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateDepositCommand deposit = DepositInto(customerAccount, amountInCents: 5000);

        int firstTransactionId = await DepositAsync(deposit);
        int secondTransactionId = await DepositAsync(deposit);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstTransactionId, secondTransactionId);
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, deposit.IdempotencyKey));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, customerAccount.Id));
    }

    [Fact]
    public async Task The_same_transfer_sent_twenty_times_at_once_settles_once_and_every_call_gets_the_same_transaction()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 100);
        List<CreateTransferCommand> sameTransferTwentyTimes = [.. Enumerable.Repeat(transfer, 20)];

        CreateTransferResult[] results = await database.RunAtOnceAsync(
            sameTransferTwentyTimes,
            (requestContext, request) => TransactionTestData.CreateWorkflow(requestContext).TransferAsync(request));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.All(results, result => Assert.Equal(results[0].TransactionId, result.TransactionId));
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey));
        Assert.Equal(4900, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(100, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task The_same_deposit_sent_twenty_times_at_once_settles_once_and_every_call_gets_the_same_transaction()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateDepositCommand deposit = DepositInto(customerAccount, amountInCents: 5000);
        List<CreateDepositCommand> sameDepositTwentyTimes = [.. Enumerable.Repeat(deposit, 20)];

        CreateDepositResult[] results = await database.RunAtOnceAsync(
            sameDepositTwentyTimes,
            (requestContext, request) => TransactionTestData.CreateWorkflow(requestContext).DepositAsync(request));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.All(results, result => Assert.Equal(results[0].TransactionId, result.TransactionId));
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, deposit.IdempotencyKey));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, customerAccount.Id));
    }

    [Fact]
    public async Task A_transfer_of_the_whole_balance_sent_again_with_the_same_key_returns_the_first_transaction()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);

        int firstTransactionId = await TransferAsync(transfer);
        int secondTransactionId = await TransferAsync(transfer);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstTransactionId, secondTransactionId);
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_of_the_whole_balance_sent_twenty_times_at_once_settles_once_and_every_call_gets_the_same_transaction()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 5000);
        List<CreateTransferCommand> sameTransferTwentyTimes = [.. Enumerable.Repeat(transfer, 20)];

        CreateTransferResult[] results = await database.RunAtOnceAsync(
            sameTransferTwentyTimes,
            (requestContext, request) => TransactionTestData.CreateWorkflow(requestContext).TransferAsync(request));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.All(results, result => Assert.Equal(results[0].TransactionId, result.TransactionId));
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task One_key_sent_at_once_for_twenty_different_transfers_moves_money_for_only_one_of_them()
    {
        await using KovaDbContext context = database.CreateContext();
        Guid sharedKey = Guid.NewGuid();
        List<Account> receiverAccounts = [];
        List<CreateTransferCommand> transfers = [];
        for (int number = 0; number < 20; number++)
        {
            Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 100);
            Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
            CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 100);
            transfer.IdempotencyKey = sharedKey;
            receiverAccounts.Add(receiverAccount);
            transfers.Add(transfer);
        }

        await database.RunAtOnceAsync(transfers, TransferOrBeRefusedAsync);

        await using KovaDbContext freshContext = database.CreateContext();
        int receiversThatWerePaid = 0;
        foreach (Account receiverAccount in receiverAccounts)
        {
            if (await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id) > 0)
            {
                receiversThatWerePaid++;
            }
        }

        Assert.Equal(1, receiversThatWerePaid);
    }

    private static async Task<bool> TransferOrBeRefusedAsync(KovaDbContext context, CreateTransferCommand transfer)
    {
        try
        {
            await TransactionTestData.CreateWorkflow(context).TransferAsync(transfer);

            return true;
        }
        catch (Exception refusal) when (refusal is ArgumentException or InvalidOperationException)
        {
            return false;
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

    private static CreateDepositCommand DepositInto(Account customerAccount, long amountInCents)
    {
        return new CreateDepositCommand
        {
            CustomerId = customerAccount.CustomerId!.Value,
            CreditAccountId = customerAccount.Id,
            AmountInCents = amountInCents,
            Description = $"Deposit of {amountInCents} cents into account {customerAccount.Id}",
            IdempotencyKey = Guid.NewGuid()
        };
    }

    private async Task<int> TransferAsync(CreateTransferCommand transfer)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateTransferResult result = await TransactionTestData.CreateWorkflow(requestContext).TransferAsync(transfer);

        return result.TransactionId;
    }

    private async Task<int> DepositAsync(CreateDepositCommand deposit)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateDepositResult result = await TransactionTestData.CreateWorkflow(requestContext).DepositAsync(deposit);

        return result.TransactionId;
    }

    private static Task<int> CountSettledTransactionsWithKeyAsync(KovaDbContext context, Guid idempotencyKey)
    {
        return context.Transactions.CountAsync(transaction => transaction.IdempotencyKey == idempotencyKey && transaction.Status == TransactionStatus.Settled);
    }
}

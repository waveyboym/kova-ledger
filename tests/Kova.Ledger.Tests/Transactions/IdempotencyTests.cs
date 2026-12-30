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

    [Fact]
    public async Task A_key_reused_for_a_transfer_to_a_different_receiver_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account firstReceiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account otherReceiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand firstTransfer = TransferBetween(senderAccount, firstReceiverAccount, amountInCents: 2000);
        CreateTransferCommand otherTransfer = TransferBetween(senderAccount, otherReceiverAccount, amountInCents: 2000);
        otherTransfer.IdempotencyKey = firstTransfer.IdempotencyKey;
        await TransferAsync(firstTransfer);

        await AssertRefusedAsync(() => TransferAsync(otherTransfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstTransfer.IdempotencyKey));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstReceiverAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, otherReceiverAccount.Id));
    }

    [Fact]
    public async Task A_key_reused_for_a_transfer_from_a_different_sender_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account firstSenderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account otherSenderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand firstTransfer = TransferBetween(firstSenderAccount, receiverAccount, amountInCents: 2000);
        CreateTransferCommand otherTransfer = TransferBetween(otherSenderAccount, receiverAccount, amountInCents: 2000);
        otherTransfer.IdempotencyKey = firstTransfer.IdempotencyKey;
        await TransferAsync(firstTransfer);

        await AssertRefusedAsync(() => TransferAsync(otherTransfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstTransfer.IdempotencyKey));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstSenderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, otherSenderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_key_reused_for_a_transfer_of_a_different_amount_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand firstTransfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 2000);
        CreateTransferCommand otherTransfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 1000);
        otherTransfer.IdempotencyKey = firstTransfer.IdempotencyKey;
        await TransferAsync(firstTransfer);

        await AssertRefusedAsync(() => TransferAsync(otherTransfer));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstTransfer.IdempotencyKey));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_key_reused_for_a_deposit_of_a_different_amount_is_refused_and_adds_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateDepositCommand firstDeposit = DepositInto(customerAccount, amountInCents: 5000);
        CreateDepositCommand otherDeposit = DepositInto(customerAccount, amountInCents: 100);
        otherDeposit.IdempotencyKey = firstDeposit.IdempotencyKey;
        await DepositAsync(firstDeposit);

        await AssertRefusedAsync(() => DepositAsync(otherDeposit));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstDeposit.IdempotencyKey));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, customerAccount.Id));
    }

    [Fact]
    public async Task A_key_reused_for_a_deposit_into_a_different_account_is_refused_and_adds_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account firstCustomerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account otherCustomerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateDepositCommand firstDeposit = DepositInto(firstCustomerAccount, amountInCents: 5000);
        CreateDepositCommand otherDeposit = DepositInto(otherCustomerAccount, amountInCents: 5000);
        otherDeposit.IdempotencyKey = firstDeposit.IdempotencyKey;
        await DepositAsync(firstDeposit);

        await AssertRefusedAsync(() => DepositAsync(otherDeposit));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstDeposit.IdempotencyKey));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstCustomerAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, otherCustomerAccount.Id));
    }

    [Fact]
    public async Task A_key_reused_for_a_deposit_by_a_different_customer_is_refused_and_adds_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account otherCustomersAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateDepositCommand firstDeposit = DepositInto(customerAccount, amountInCents: 5000);
        CreateDepositCommand otherDeposit = DepositInto(customerAccount, amountInCents: 5000);
        otherDeposit.CustomerId = otherCustomersAccount.CustomerId!.Value;
        otherDeposit.IdempotencyKey = firstDeposit.IdempotencyKey;
        await DepositAsync(firstDeposit);

        await AssertRefusedAsync(() => DepositAsync(otherDeposit));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, firstDeposit.IdempotencyKey));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, customerAccount.Id));
    }

    [Fact]
    public async Task A_transfers_key_reused_for_a_deposit_into_its_receiver_is_refused_and_adds_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        CreateTransferCommand transfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 2000);
        CreateDepositCommand deposit = DepositInto(receiverAccount, amountInCents: 2000);
        deposit.IdempotencyKey = transfer.IdempotencyKey;
        await TransferAsync(transfer);

        await AssertRefusedAsync(() => DepositAsync(deposit));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledTransactionsWithKeyAsync(freshContext, transfer.IdempotencyKey));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    private static async Task AssertRefusedAsync(Func<Task> request)
    {
        Exception refusal = await Assert.ThrowsAnyAsync<Exception>(request);

        Assert.True(
            refusal is ArgumentException or InvalidOperationException,
            $"Expected the request to be refused, but it failed with {refusal.GetType().Name}: {refusal.Message}");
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

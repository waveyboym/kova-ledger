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
public class ReversalTests(DatabaseFixture database)
{
    [Fact]
    public async Task Reversing_a_transfer_moves_the_money_back_from_the_receiver_to_the_sender()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);

        await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_and_its_reversal_on_one_context_both_settle()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        await using KovaDbContext sharedContext = database.CreateContext();
        TransactionWorkflow workflow = TransactionTestData.CreateWorkflow(sharedContext);
        CreateTransferResult transfer = await workflow.TransferAsync(TransferBetween(senderAccount, receiverAccount, amountInCents: 2000));

        await workflow.ReverseAsync(ReversalOf(transfer.TransactionId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transfer.TransactionId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_reversal_is_saved_as_its_own_settled_transaction_that_names_the_transfer_it_reverses()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);

        int reversalId = await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction savedReversal = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == reversalId);

        Assert.NotEqual(transferId, reversalId);
        Assert.Equal(TransactionType.Reversal, savedReversal.Type);
        Assert.Equal(TransactionStatus.Settled, savedReversal.Status);
        Assert.Equal(transferId, savedReversal.ReversesTransactionId);
        Assert.Equal(receiverAccount.Id, savedReversal.SourceAccountId);
        Assert.Equal(senderAccount.Id, savedReversal.DestinationAccountId);
        Assert.Equal(2000, savedReversal.AmountInCents);
        Assert.NotNull(savedReversal.SettledAt);
        Assert.Null(savedReversal.FailedAt);
        Assert.Null(savedReversal.FailureReason);
    }

    [Fact]
    public async Task A_reversal_posts_its_own_journal_entry_that_debits_the_receiver_and_credits_the_sender()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);

        int reversalId = await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        JournalEntry savedEntry = await freshContext.JournalEntries.SingleAsync(entry => entry.TransactionId == reversalId);
        List<LedgerLine> savedLines = await freshContext.LedgerLines
            .Where(line => line.JournalEntryId == savedEntry.Id)
            .ToListAsync();
        LedgerLine debit = savedLines.Single(line => line.Direction == LedgerLineDirection.Debit);
        LedgerLine credit = savedLines.Single(line => line.Direction == LedgerLineDirection.Credit);

        Assert.Equal(2, savedLines.Count);
        Assert.Equal(receiverAccount.Id, debit.AccountId);
        Assert.Equal(2000, debit.AmountInCents);
        Assert.Equal(senderAccount.Id, credit.AccountId);
        Assert.Equal(2000, credit.AmountInCents);
    }

    [Fact]
    public async Task Reversing_a_transfer_leaves_the_transfer_and_its_journal_entry_as_they_were()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        Transaction transferBefore = await context.Transactions.SingleAsync(transaction => transaction.Id == transferId);

        await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction transferAfter = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == transferId);
        JournalEntry transferEntry = await freshContext.JournalEntries.SingleAsync(entry => entry.TransactionId == transferId);

        Assert.Equal(TransactionType.TransferInternal, transferAfter.Type);
        Assert.Equal(TransactionStatus.Settled, transferAfter.Status);
        Assert.Equal(transferBefore.SettledAt, transferAfter.SettledAt);
        Assert.Null(transferAfter.FailedAt);
        Assert.Null(transferAfter.FailureReason);
        Assert.Null(transferAfter.ReversesTransactionId);
        Assert.Equal(2, await freshContext.LedgerLines.CountAsync(line => line.JournalEntryId == transferEntry.Id));
    }

    [Fact]
    public async Task A_transfer_that_was_already_reversed_cannot_be_reversed_again_and_the_money_moves_back_only_once()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await ReverseAsync(transferId);

        await AssertRefusedAsync(() => ReverseAsync(transferId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_failed_transfer_cannot_be_reversed()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 1000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        CreateTransferCommand failedTransfer = TransferBetween(senderAccount, receiverAccount, amountInCents: 3000);
        await AssertRefusedAsync(() => TransferAsync(failedTransfer));
        int failedTransferId = await GetTransactionIdWithKeyAsync(context, failedTransfer.IdempotencyKey);

        await AssertRefusedAsync(() => ReverseAsync(failedTransferId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, failedTransferId));
        Assert.Equal(1000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_deposit_cannot_be_reversed()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int depositId = await DepositAsync(customerAccount, amountInCents: 5000);

        await AssertRefusedAsync(() => ReverseAsync(depositId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, depositId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, customerAccount.Id));
    }

    [Fact]
    public async Task A_reversal_cannot_itself_be_reversed()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        int reversalId = await ReverseAsync(transferId);

        await AssertRefusedAsync(() => ReverseAsync(reversalId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, reversalId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task Reversing_a_transaction_that_does_not_exist_is_refused()
    {
        await AssertRefusedAsync(() => ReverseAsync(int.MaxValue));
    }

    [Fact]
    public async Task A_reversal_the_receiver_can_no_longer_cover_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);

        await AssertRefusedAsync(() => ReverseAsync(transferId));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(500, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
        Assert.Equal(1500, await LedgerTestData.GetBalanceInCentsAsync(freshContext, thirdAccount.Id));
    }

    [Fact]
    public async Task A_reversal_refused_for_balance_is_saved_as_a_failed_reversal_with_a_reason()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);
        CreateReversalCommand reversal = ReversalOf(transferId);

        await AssertRefusedAsync(() => ReverseAsync(reversal));

        await using KovaDbContext freshContext = database.CreateContext();
        Transaction failedReversal = await freshContext.Transactions.SingleAsync(transaction => transaction.IdempotencyKey == reversal.IdempotencyKey);

        Assert.Equal(TransactionType.Reversal, failedReversal.Type);
        Assert.Equal(TransactionStatus.Failed, failedReversal.Status);
        Assert.Equal(transferId, failedReversal.ReversesTransactionId);
        Assert.NotNull(failedReversal.FailedAt);
        Assert.False(string.IsNullOrWhiteSpace(failedReversal.FailureReason));
        Assert.Null(failedReversal.SettledAt);
        Assert.Equal(receiverAccount.Id, failedReversal.SourceAccountId);
        Assert.Equal(senderAccount.Id, failedReversal.DestinationAccountId);
        Assert.Equal(2000, failedReversal.AmountInCents);
    }

    [Fact]
    public async Task A_failed_reversal_sent_again_with_the_same_key_gets_the_same_refusal_even_when_the_receiver_can_now_cover_it()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);
        CreateReversalCommand reversal = ReversalOf(transferId);
        Exception firstRefusal = await AssertRefusedAsync(() => ReverseAsync(reversal));
        await TransferAsync(thirdAccount, receiverAccount, amountInCents: 1500);

        Exception secondRefusal = await AssertRefusedAsync(() => ReverseAsync(reversal));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstRefusal.Message, secondRefusal.Message);
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_failed_reversal_sent_again_with_the_same_key_on_one_context_gets_the_same_refusal()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);
        CreateReversalCommand reversal = ReversalOf(transferId);
        await using KovaDbContext sharedContext = database.CreateContext();
        TransactionWorkflow workflow = TransactionTestData.CreateWorkflow(sharedContext);
        Exception firstRefusal = await AssertRefusedAsync(() => workflow.ReverseAsync(reversal));

        Exception secondRefusal = await AssertRefusedAsync(() => workflow.ReverseAsync(reversal));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstRefusal.Message, secondRefusal.Message);
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(500, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_whose_reversal_failed_can_still_be_reversed_with_a_new_key_once_the_receiver_can_cover_it()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);
        await AssertRefusedAsync(() => ReverseAsync(transferId));
        await TransferAsync(thirdAccount, receiverAccount, amountInCents: 1500);

        await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfer_whose_reversal_failed_twice_can_still_be_reversed_with_a_new_key_once_the_receiver_can_cover_it()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 2000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account thirdAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await TransferAsync(receiverAccount, thirdAccount, amountInCents: 1500);
        await AssertRefusedAsync(() => ReverseAsync(transferId));
        await AssertRefusedAsync(() => ReverseAsync(transferId));
        await TransferAsync(thirdAccount, receiverAccount, amountInCents: 1500);

        await ReverseAsync(transferId);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(0, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_reversal_sent_again_with_the_same_key_returns_the_first_reversal_and_moves_no_more_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        CreateReversalCommand reversal = ReversalOf(transferId);

        int firstReversalId = await ReverseAsync(reversal);
        int secondReversalId = await ReverseAsync(reversal);

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(firstReversalId, secondReversalId);
        Assert.Equal(1, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_reversals_key_reused_to_reverse_another_transfer_between_the_same_accounts_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int firstTransferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 1000);
        int otherTransferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 1000);
        CreateReversalCommand firstReversal = ReversalOf(firstTransferId);
        CreateReversalCommand otherReversal = ReversalOf(otherTransferId);
        otherReversal.IdempotencyKey = firstReversal.IdempotencyKey;
        await ReverseAsync(firstReversal);

        await AssertRefusedAsync(() => ReverseAsync(otherReversal));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, otherTransferId));
        Assert.Equal(4000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(6000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    [Fact]
    public async Task A_transfers_key_reused_for_a_reversal_between_the_same_accounts_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account firstAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account secondAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        int transferId = await TransferAsync(firstAccount, secondAccount, amountInCents: 1000);
        CreateTransferCommand transferBack = TransferBetween(secondAccount, firstAccount, amountInCents: 1000);
        await TransferAsync(transferBack);
        CreateReversalCommand reversal = ReversalOf(transferId);
        reversal.IdempotencyKey = transferBack.IdempotencyKey;

        await AssertRefusedAsync(() => ReverseAsync(reversal));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, secondAccount.Id));
    }

    [Fact]
    public async Task A_reversals_key_reused_for_a_transfer_between_the_same_accounts_of_one_customer_is_refused_and_moves_no_money()
    {
        await using KovaDbContext context = database.CreateContext();
        Account firstAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account secondAccount = await SaveAccountOfSameCustomerWithBalanceAsync(context, firstAccount, balanceInCents: 5000);
        int transferId = await TransferAsync(firstAccount, secondAccount, amountInCents: 1000);
        CreateReversalCommand reversal = ReversalOf(transferId);
        await ReverseAsync(reversal);
        CreateTransferCommand transferBack = TransferBetween(secondAccount, firstAccount, amountInCents: 1000);
        transferBack.IdempotencyKey = reversal.IdempotencyKey;

        await AssertRefusedAsync(() => TransferAsync(transferBack));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, firstAccount.Id));
        Assert.Equal(5000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, secondAccount.Id));
    }

    [Fact]
    public async Task No_settled_reversal_or_journal_entry_remains_when_the_ledger_lines_cannot_be_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountWithBalanceAsync(context, balanceInCents: 5000);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        int transferId = await TransferAsync(senderAccount, receiverAccount, amountInCents: 2000);
        await using KovaDbContext requestContext = database.CreateContext();
        TransactionWorkflow workflow = TransactionTestData.CreateWorkflowWhoseLedgerLinesCannotBeSaved(requestContext);

        await Assert.ThrowsAsync<LedgerLinesCouldNotBeSavedException>(() => workflow.ReverseAsync(ReversalOf(transferId)));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.Equal(0, await CountSettledReversalsOfAsync(freshContext, transferId));
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.Transaction!.ReversesTransactionId == transferId));
        Assert.Equal(3000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, senderAccount.Id));
        Assert.Equal(2000, await LedgerTestData.GetBalanceInCentsAsync(freshContext, receiverAccount.Id));
    }

    private static async Task<Exception> AssertRefusedAsync(Func<Task> request)
    {
        Exception refusal = await Assert.ThrowsAnyAsync<Exception>(request);

        Assert.True(
            refusal is ArgumentException or InvalidOperationException,
            $"Expected the request to be refused, but it failed with {refusal.GetType().Name}: {refusal.Message}");

        return refusal;
    }

    private static async Task<Account> SaveAccountOfSameCustomerWithBalanceAsync(KovaDbContext context, Account existingAccount, long balanceInCents)
    {
        Account account = new() { PublicId = Guid.NewGuid(), Customer = existingAccount.Customer, OpenedAt = DateTime.UtcNow };
        context.Accounts.Add(account);
        await context.SaveChangesAsync();
        await LedgerTestData.DebitBankAndCreditCustomerAsync(context, account, balanceInCents);

        return account;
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

    private Task<int> ReverseAsync(int transactionId)
    {
        return ReverseAsync(ReversalOf(transactionId));
    }

    private async Task<int> ReverseAsync(CreateReversalCommand reversal)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateReversalResult result = await TransactionTestData.CreateWorkflow(requestContext).ReverseAsync(reversal);

        return result.TransactionId;
    }

    private Task<int> TransferAsync(Account senderAccount, Account receiverAccount, long amountInCents)
    {
        return TransferAsync(TransferBetween(senderAccount, receiverAccount, amountInCents));
    }

    private async Task<int> TransferAsync(CreateTransferCommand transfer)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateTransferResult result = await TransactionTestData.CreateWorkflow(requestContext).TransferAsync(transfer);

        return result.TransactionId;
    }

    private async Task<int> DepositAsync(Account customerAccount, long amountInCents)
    {
        await using KovaDbContext requestContext = database.CreateContext();
        CreateDepositResult result = await TransactionTestData.CreateWorkflow(requestContext).DepositAsync(new CreateDepositCommand
        {
            CustomerId = customerAccount.CustomerId!.Value,
            CreditAccountId = customerAccount.Id,
            AmountInCents = amountInCents,
            Description = $"Deposit of {amountInCents} cents into account {customerAccount.Id}",
            IdempotencyKey = Guid.NewGuid()
        });

        return result.TransactionId;
    }

    private static Task<int> GetTransactionIdWithKeyAsync(KovaDbContext context, Guid idempotencyKey)
    {
        return context.Transactions
            .Where(transaction => transaction.IdempotencyKey == idempotencyKey)
            .Select(transaction => transaction.Id)
            .SingleAsync();
    }

    private static Task<int> CountSettledReversalsOfAsync(KovaDbContext context, int transactionId)
    {
        return context.Transactions.CountAsync(transaction =>
            transaction.Type == TransactionType.Reversal
            && transaction.ReversesTransactionId == transactionId
            && transaction.Status == TransactionStatus.Settled);
    }
}

using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Services;
using Kova.Ledger.Contracts.Common;
using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Services;
using Kova.Ledger.Contracts.Ledger.Workflows;
using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Contracts.Transactions.Services;
using Kova.Ledger.Workflows.Transactions;

namespace Kova.Ledger.Tests.Transactions;

public class TransferLockingTests
{
    private static readonly string[] _beforeLockCompletion = ["begin", "lock"];
    private static readonly string[] _successfulTransfer = ["begin", "lock", "balance", "create", "post", "commit", "dispose"];
    private static readonly string[] _failedLock = ["begin", "lock", "dispose"];
    private static readonly string[] _failedBalanceCheck = ["begin", "lock", "balance", "dispose"];

    [Theory]
    [InlineData(8, 3)]
    [InlineData(3, 8)]
    public async Task Transfer_waits_for_both_account_locks_before_checking_the_sender_balance(int senderId, int receiverId)
    {
        TransferDependencies dependencies = new();
        TaskCompletionSource lockAcquired = new(TaskCreationOptions.RunContinuationsAsynchronously);
        dependencies.LockTask = lockAcquired.Task;
        CreateTransferCommand input = Transfer(senderId, receiverId);

        Task<CreateTransferResult> transfer = dependencies.CreateWorkflow().TransferAsync(input);

        Assert.Equal(_beforeLockCompletion, dependencies.Events);
        Assert.Equal(new[] { senderId, receiverId }, dependencies.LockedAccountIds);
        Assert.False(transfer.IsCompleted);

        lockAcquired.SetResult();
        CreateTransferResult result = await transfer;

        Assert.Equal(42, result.TransactionId);
        Assert.Equal(_successfulTransfer, dependencies.Events);
        Assert.NotNull(dependencies.BalanceCheck);
        Assert.Equal(senderId, dependencies.BalanceCheck.AccountId);
        Assert.Equal(input.AmountInCents, dependencies.BalanceCheck.AmountInCents);
    }

    [Fact]
    public async Task A_failed_lock_disposes_the_transaction_without_checking_the_balance_or_posting()
    {
        InvalidOperationException failure = new("lock failed");
        TransferDependencies dependencies = new() { LockTask = Task.FromException(failure) };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dependencies.CreateWorkflow().TransferAsync(Transfer(8, 3)));

        Assert.Same(failure, thrown);
        Assert.Equal(_failedLock, dependencies.Events);
    }

    [Fact]
    public async Task A_failed_balance_check_disposes_the_transaction_without_posting_or_committing()
    {
        InvalidOperationException failure = new("insufficient balance");
        TransferDependencies dependencies = new() { BalanceFailure = failure };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dependencies.CreateWorkflow().TransferAsync(Transfer(8, 3)));

        Assert.Same(failure, thrown);
        Assert.Equal(_failedBalanceCheck, dependencies.Events);
    }

    private static CreateTransferCommand Transfer(int senderId, int receiverId) => new()
    {
        DebitAccountId = senderId,
        CreditAccountId = receiverId,
        AmountInCents = 500,
        Description = "Locking test",
        IdempotencyKey = Guid.NewGuid()
    };

    private sealed class TransferDependencies : IAccountService, IAccountLockService, ILedgerLineService,
        ILedgerWorkflow, ITransactionService, IDatabaseTransactionStarter, IDatabaseTransaction
    {
        public List<string> Events { get; } = [];
        public List<int>? LockedAccountIds { get; private set; }
        public EnsureBalanceCoversAmountCommand? BalanceCheck { get; private set; }
        public Task LockTask { get; set; } = Task.CompletedTask;
        public Exception? BalanceFailure { get; set; }

        public TransactionWorkflow CreateWorkflow() => new(this, this, this, this, this, this);

        public Task EnsureAccountExistsAsync(GetAccountQuery input) => Task.CompletedTask;
        public Task EnsureNotBanksOwnAccountAsync(GetAccountQuery input) => Task.CompletedTask;
        public Task<GetAccountResult> GetAsync(GetAccountQuery input) => Task.FromResult(new GetAccountResult { AccountId = input.AccountId, CustomerId = 7 });
        public Task<GetAccountResult> GetBanksOwnAccountAsync() => throw new NotSupportedException();

        public Task<IDatabaseTransaction> BeginAsync()
        {
            Events.Add("begin");
            return Task.FromResult<IDatabaseTransaction>(this);
        }

        public Task AcquireAsync(List<int> accountIds)
        {
            Events.Add("lock");
            LockedAccountIds = accountIds;
            return LockTask;
        }

        public Task EnsureBalanceCoversAmountAsync(EnsureBalanceCoversAmountCommand input)
        {
            Events.Add("balance");
            BalanceCheck = input;
            return BalanceFailure is null ? Task.CompletedTask : Task.FromException(BalanceFailure);
        }

        public Task<CreateTransactionResult> CreateAsync(CreateTransactionCommand input)
        {
            Events.Add("create");
            return Task.FromResult(new CreateTransactionResult { TransactionId = 42 });
        }

        public Task<PostLedgerResult> PostLedgerAsync(PostLedgerCommand input)
        {
            Events.Add("post");
            return Task.FromResult(new PostLedgerResult { Ids = [] });
        }

        public Task CommitAsync()
        {
            Events.Add("commit");
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Events.Add("dispose");
            return ValueTask.CompletedTask;
        }

        public Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input) => throw new NotSupportedException();
        public Task<GetBalanceResult> GetCustomerAccountBalanceAsync(GetBalanceQuery input) => throw new NotSupportedException();
        public Task<GetBalanceResult> GetBankAccountBalanceAsync(GetBalanceQuery input) => throw new NotSupportedException();
        public Task<GetBalanceResult> GetBalanceAsync(GetBalanceQuery input) => throw new NotSupportedException();
    }
}

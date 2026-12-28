using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Services.Accounts;

namespace Kova.Ledger.Tests.Accounts;

public class AccountLockUnitTests
{
    [Fact]
    public async Task Service_forwards_all_account_ids_and_waits_for_the_repository()
    {
        RecordingLockRepository repository = new();
        AccountLockService service = new(repository);
        List<int> accountIds = [9, 2];

        Task acquisition = service.AcquireAsync(accountIds);

        Assert.Same(accountIds, repository.AccountIds);
        Assert.False(acquisition.IsCompleted);
        repository.Completion.SetResult();
        await acquisition;
    }

    [Fact]
    public async Task Service_propagates_a_repository_failure()
    {
        RecordingLockRepository repository = new();
        AccountLockService service = new(repository);
        InvalidOperationException failure = new("lock failed");
        Task acquisition = service.AcquireAsync([9, 2]);

        repository.Completion.SetException(failure);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => acquisition));
    }

    private sealed class RecordingLockRepository : IAccountLockRepository
    {
        public List<int>? AccountIds { get; private set; }
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task AcquireAsync(List<int> accountIds)
        {
            AccountIds = accountIds;
            return Completion.Task;
        }
    }
}

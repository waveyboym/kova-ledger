using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Repositories.Accounts;
using Kova.Ledger.Services.Accounts;
using Microsoft.EntityFrameworkCore;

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Repository_refuses_to_lock_without_a_transaction_even_for_an_empty_list(bool empty)
    {
        DbContextOptions<KovaDbContext> options = new DbContextOptionsBuilder<KovaDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;User Id=unused;Password=unused;TrustServerCertificate=True")
            .Options;
        await using KovaDbContext context = new(options);
        AccountLockRepository repository = new(context);

        InvalidOperationException failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.AcquireAsync(empty ? [] : [1]));

        Assert.Equal("Lock cannot be acquired outside the scope of a transaction", failure.Message);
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

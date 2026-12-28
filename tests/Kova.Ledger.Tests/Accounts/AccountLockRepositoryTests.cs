using System.Data.Common;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Repositories.Accounts;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Kova.Ledger.Tests.Accounts;

[Collection(nameof(SharedDatabase))]
public class AccountLockRepositoryTests(DatabaseFixture database)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Locks_accounts_in_ascending_order_regardless_of_the_requested_order(bool reverse)
    {
        await using KovaDbContext setup = database.CreateContext();
        Account first = await LedgerTestData.SaveCustomerAccountAsync(setup);
        Account second = await LedgerTestData.SaveCustomerAccountAsync(setup);
        int lowId = Math.Min(first.Id, second.Id);
        int highId = Math.Max(first.Id, second.Id);
        List<int> requested = reverse ? [highId, lowId] : [lowId, highId];
        AccountQueryRecorder recorder = new();
        await using KovaDbContext context = CreateContext(setup, recorder);
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();

        await new AccountLockRepository(context).AcquireAsync(requested);

        Assert.Equal(new[] { lowId, highId }, recorder.AccountIds);
        Assert.Equal(reverse ? new[] { highId, lowId } : new[] { lowId, highId }, requested);
    }

    [Fact]
    public async Task Missing_account_causes_lock_acquisition_to_fail()
    {
        await using KovaDbContext context = database.CreateContext();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new AccountLockRepository(context).AcquireAsync([int.MaxValue]));
    }

    [Fact]
    public async Task An_empty_list_inside_a_transaction_does_not_query_accounts()
    {
        await using KovaDbContext setup = database.CreateContext();
        AccountQueryRecorder recorder = new();
        await using KovaDbContext context = CreateContext(setup, recorder);
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();

        await new AccountLockRepository(context).AcquireAsync([]);

        Assert.Empty(recorder.AccountIds);
    }

    private static KovaDbContext CreateContext(KovaDbContext setup, AccountQueryRecorder recorder)
    {
        DbContextOptions<KovaDbContext> options = new DbContextOptionsBuilder<KovaDbContext>()
            .UseSqlServer(setup.Database.GetConnectionString())
            .AddInterceptors(recorder)
            .Options;
        return new KovaDbContext(options);
    }

    private sealed class AccountQueryRecorder : DbCommandInterceptor
    {
        public List<int> AccountIds { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            AccountIds.Add((int)command.Parameters.Cast<DbParameter>().Single().Value!);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}

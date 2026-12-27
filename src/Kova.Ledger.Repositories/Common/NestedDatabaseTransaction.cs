using Kova.Ledger.Contracts.Common;

namespace Kova.Ledger.Repositories.Common;

public sealed class NestedDatabaseTransaction() : IDatabaseTransaction
{
    public Task CommitAsync() => Task.CompletedTask;

    ValueTask IAsyncDisposable.DisposeAsync() => ValueTask.CompletedTask;

}

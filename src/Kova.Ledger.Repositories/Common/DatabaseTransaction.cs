using Kova.Ledger.Contracts.Common;
using Microsoft.EntityFrameworkCore.Storage;

namespace Kova.Ledger.Repositories.Common;

public class DatabaseTransaction(IDbContextTransaction transaction) : IDatabaseTransaction
{
    private readonly IDbContextTransaction _transaction = transaction;

    public Task CommitAsync()
    {
        return _transaction.CommitAsync();
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await _transaction.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}

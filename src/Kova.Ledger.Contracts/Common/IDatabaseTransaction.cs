namespace Kova.Ledger.Contracts.Common;

public interface IDatabaseTransaction : IAsyncDisposable
{
    public Task CommitAsync();
}

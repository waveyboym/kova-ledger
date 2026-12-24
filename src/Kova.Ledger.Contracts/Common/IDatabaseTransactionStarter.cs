namespace Kova.Ledger.Contracts.Common;

public interface IDatabaseTransactionStarter
{
    public Task<IDatabaseTransaction> BeginAsync();
}

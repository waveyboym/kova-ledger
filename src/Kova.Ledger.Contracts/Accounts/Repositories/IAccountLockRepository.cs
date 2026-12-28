namespace Kova.Ledger.Contracts.Accounts.Repositories;

public interface IAccountLockRepository
{
    public Task AcquireAsync(List<int> accountIds);
}

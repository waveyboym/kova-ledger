namespace Kova.Ledger.Contracts.Accounts.Services;

public interface IAccountLockService
{
    public Task AcquireAsync(List<int> accountIds);
}

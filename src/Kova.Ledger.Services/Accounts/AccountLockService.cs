using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Contracts.Accounts.Services;

namespace Kova.Ledger.Services.Accounts;

public class AccountLockService(IAccountLockRepository accountLockRepository) : IAccountLockService
{
    private readonly IAccountLockRepository _accountLockRepository = accountLockRepository;

    public Task AcquireAsync(List<int> accountIds)
    {
        return _accountLockRepository.AcquireAsync(accountIds);
    }
}

using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;

namespace Kova.Ledger.Contracts.Accounts.Services;

public interface IAccountService
{
    public Task EnsureAccountExistsAsync(GetAccountCommand input);
    public Task<GetAccountResult> GetAsync(GetAccountCommand input);
    public Task<GetAccountResult> GetBanksOwnAccountAsync();
    public Task EnsureNotBanksOwnAccountAsync(GetAccountCommand input);
}

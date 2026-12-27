using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;

namespace Kova.Ledger.Contracts.Accounts.Repositories;

public interface IAccountRepository
{
    public Task<GetAccountResult?> GetAsync(GetAccountQuery input);
    public Task<GetAccountResult> GetBanksOwnAccountAsync();
}

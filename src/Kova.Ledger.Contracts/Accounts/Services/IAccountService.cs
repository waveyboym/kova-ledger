using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;

namespace Kova.Ledger.Contracts.Accounts.Services;

public interface IAccountService
{
    public Task<GetAccountResult> GetAsync(GetAccountQuery input);
}

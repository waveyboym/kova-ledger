using System.Diagnostics.CodeAnalysis;
using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Contracts.Accounts.Services;

namespace Kova.Ledger.Services.Accounts;

public class AccountService(IAccountRepository accountRepository) : IAccountService
{
    private readonly IAccountRepository _accountRepository = accountRepository;

    public async Task<GetAccountResult> GetAsync(GetAccountQuery input)
    {
        GetAccountResult? account = await _accountRepository.GetAsync(input);
        EnsureAccountExists(account);

        return account;
    }

    private static void EnsureAccountExists([NotNull] GetAccountResult? account)
    {
        if (account is null)
        {
            throw new InvalidOperationException("Account not found");
        }
    }
}

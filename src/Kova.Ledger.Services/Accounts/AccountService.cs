using System.Diagnostics.CodeAnalysis;
using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Contracts.Accounts.Services;

namespace Kova.Ledger.Services.Accounts;

public class AccountService(IAccountRepository accountRepository) : IAccountService
{
    private readonly IAccountRepository _accountRepository = accountRepository;

    public async Task EnsureAccountExistsAsync(GetAccountCommand input)
    {
        GetAccountResult? account = await _accountRepository.GetAsync(input);
        EnsureAccountExists(account);
    }

    public async Task<GetAccountResult> GetAsync(GetAccountCommand input)
    {
        GetAccountResult? account = await _accountRepository.GetAsync(input);
        EnsureAccountExists(account);

        return account;
    }

    public Task<GetAccountResult> GetBanksOwnAccountAsync()
    {
        return _accountRepository.GetBanksOwnAccountAsync();
    }

    public async Task EnsureNotBanksOwnAccountAsync(GetAccountCommand input)
    {
        GetAccountResult account = await _accountRepository.GetBanksOwnAccountAsync();

        if (account.AccountId == input.AccountId)
        {
            throw new ArgumentException("The bank's own account cannot be used for this transaction");
        }
    }

    private static void EnsureAccountExists([NotNull] GetAccountResult? account)
    {
        if (account is null)
        {
            throw new InvalidOperationException("Account not found");
        }
    }
}

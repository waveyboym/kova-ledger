using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Repositories.Accounts;

public class AccountRepository(KovaDbContext database) : IAccountRepository
{
    public async Task<GetAccountResult?> GetAsync(GetAccountCommand input)
    {
        Account? account = await database.Accounts.FindAsync(input.AccountId);
        if (account is null)
        {
            return null;
        }

        return new GetAccountResult
        {
            AccountId = account.Id,
            PublicId = account.PublicId,
            CustomerId = account.CustomerId,
            OpenedAt = account.OpenedAt
        };
    }

    public async Task<GetAccountResult> GetBanksOwnAccountAsync()
    {
        return await database.Accounts
            .Where(account => account.CustomerId == null)
            .Select(account => new GetAccountResult
            {
                AccountId = account.Id,
                PublicId = account.PublicId,
                CustomerId = account.CustomerId,
                OpenedAt = account.OpenedAt
            }).SingleAsync();
    }
}

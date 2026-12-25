using Kova.Ledger.Contracts.Accounts.Inputs;
using Kova.Ledger.Contracts.Accounts.Outputs;
using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;

namespace Kova.Ledger.Repositories.Accounts;

public class AccountRepository(KovaDbContext database) : IAccountRepository
{
    public async Task<GetAccountResult?> GetAsync(GetAccountQuery input)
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
}

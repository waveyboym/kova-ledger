using Kova.Ledger.Contracts.Accounts.Repositories;
using Kova.Ledger.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Kova.Ledger.Repositories.Accounts;

public class AccountLockRepository(KovaDbContext database) : IAccountLockRepository
{
    public async Task AcquireAsync(List<int> accountIds)
    {
        IDbContextTransaction? currentTransaction = database.Database.CurrentTransaction;
        if (currentTransaction == null)
        {
            throw new InvalidOperationException("Lock cannot be acquired outside the scope of a transaction");
        }

        IOrderedEnumerable<int> sortedAccountIds = accountIds.Order();

        foreach (int accountId in sortedAccountIds)
        {
            await database.Accounts
                .FromSqlInterpolated($"""
                    SELECT *
                    FROM dbo.Accounts WITH (UPDLOCK, ROWLOCK)
                    WHERE Id = {accountId}
                    """)
                .Select(x => x.Id)
                .SingleAsync();
        }

    }
}

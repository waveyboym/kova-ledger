using Kova.Ledger.Contracts.Common;
using Kova.Ledger.Database;
using Microsoft.EntityFrameworkCore.Storage;

namespace Kova.Ledger.Repositories.Common;

public class DatabaseTransactionStarter(KovaDbContext context) : IDatabaseTransactionStarter
{
    private readonly KovaDbContext _context = context;

    public async Task<IDatabaseTransaction> BeginAsync()
    {
        IDbContextTransaction? currentTransaction = _context.Database.CurrentTransaction;
        if (currentTransaction != null)
        {
            return new NestedDatabaseTransaction();
        }

        IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync();
        return new DatabaseTransaction(transaction);
    }
}

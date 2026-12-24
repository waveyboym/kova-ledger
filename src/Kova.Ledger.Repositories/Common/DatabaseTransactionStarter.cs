using Kova.Ledger.Contracts.Common;
using Kova.Ledger.Database;
using Microsoft.EntityFrameworkCore.Storage;

namespace Kova.Ledger.Repositories.Common;

public class DatabaseTransactionStarter : IDatabaseTransactionStarter
{
    private readonly KovaDbContext _context;

    public DatabaseTransactionStarter(KovaDbContext context)
    {
        _context = context;
    }

    public async Task<IDatabaseTransaction> BeginAsync()
    {
        IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync();
        return new DatabaseTransaction(transaction);
    }
}

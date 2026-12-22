using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Database;

public class KovaDbContext(DbContextOptions<KovaDbContext> options) : DbContext(options)
{
}

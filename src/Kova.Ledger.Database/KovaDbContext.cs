using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Customers;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Entities.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Database;

public class KovaDbContext(DbContextOptions<KovaDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<LedgerLine> LedgerLines => Set<LedgerLine>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<Transaction> Transactions => Set<Transaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KovaDbContext).Assembly);

        modelBuilder.Entity<Account>().HasData(new Account
        {
            Id = 1,
            PublicId = new Guid("00000000-0000-0000-0000-000000000001"),
            CustomerId = null,
            OpenedAt = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc),
        });
    }
}

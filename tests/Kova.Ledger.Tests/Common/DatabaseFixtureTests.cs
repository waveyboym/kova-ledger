using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Common;

[Collection(nameof(SharedDatabase))]
public class DatabaseFixtureTests(DatabaseFixture database)
{
    [Fact]
    public async Task Migrated_database_holds_the_banks_own_account()
    {
        await using KovaDbContext context = database.CreateContext();

        Account bankAccount = await context.Accounts.SingleAsync(account => account.Id == 1);

        Assert.Null(bankAccount.CustomerId);
    }
}

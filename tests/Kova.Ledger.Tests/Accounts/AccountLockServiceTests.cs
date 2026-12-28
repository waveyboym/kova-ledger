using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Repositories.Accounts;
using Kova.Ledger.Services.Accounts;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;

namespace Kova.Ledger.Tests.Accounts;

[Collection(nameof(SharedDatabase))]
public class AccountLockServiceTests(DatabaseFixture database)
{
    [Fact]
    public async Task An_account_lock_is_refused_when_no_database_transaction_is_open()
    {
        await using KovaDbContext context = database.CreateContext();
        Account customerAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        AccountLockService accountLockService = new(new AccountLockRepository(context));

        await Assert.ThrowsAsync<InvalidOperationException>(() => accountLockService.AcquireAsync([customerAccount.Id]));
    }
}

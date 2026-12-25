using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Customers;
using Kova.Ledger.Entities.Transactions;

namespace Kova.Ledger.Tests.Ledger;

internal static class LedgerTestData
{
    public static async Task<Transaction> SaveDepositAsync(KovaDbContext context)
    {
        Customer customer = new() { PublicId = Guid.NewGuid(), Name = "Journal posting test", CreatedAt = DateTime.UtcNow };
        Account customerAccount = new() { PublicId = Guid.NewGuid(), Customer = customer, OpenedAt = DateTime.UtcNow };
        Transaction deposit = new()
        {
            PublicId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid(),
            Type = TransactionType.Deposit,
            Status = TransactionStatus.Settled,
            SourceAccountId = 1,
            DestinationAccount = customerAccount,
            AmountInCents = 5000,
            InitiatedByCustomer = customer,
            InitiatedAt = DateTime.UtcNow,
        };
        context.Transactions.Add(deposit);
        await context.SaveChangesAsync();

        return deposit;
    }
}

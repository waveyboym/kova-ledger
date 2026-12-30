using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Repositories.Transactions;
using Kova.Ledger.Services.Transactions;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Tests.Ledger;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Transactions;

[Collection(nameof(SharedDatabase))]
public class TransactionServiceTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_transaction_that_is_not_settled_has_no_settled_time()
    {
        await using KovaDbContext context = database.CreateContext();
        Account senderAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        Account receiverAccount = await LedgerTestData.SaveCustomerAccountAsync(context);
        TransactionService transactionService = new(new TransactionRepository(context));

        CreateTransactionResult? result = await transactionService.CreateAsync(new CreateTransactionCommand
        {
            Type = Contracts.Transactions.Enums.TransactionType.TransferInternal,
            Status = Contracts.Transactions.Enums.TransactionStatus.Initiated,
            CustomerId = senderAccount.CustomerId!.Value,
            SourceAccountId = senderAccount.Id,
            DestinationAccountId = receiverAccount.Id,
            AmountInCents = 2000,
            IdempotencyKey = Guid.NewGuid(),
            Description = "Transfer that has only been initiated",
        });

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.NotNull(result);
        Transaction savedTransaction = await freshContext.Transactions.SingleAsync(transaction => transaction.Id == result.TransactionId);

        Assert.Equal(TransactionStatus.Initiated, savedTransaction.Status);
        Assert.Null(savedTransaction.SettledAt);
    }
}

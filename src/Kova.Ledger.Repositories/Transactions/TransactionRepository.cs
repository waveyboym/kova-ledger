using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Contracts.Transactions.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Transactions;

namespace Kova.Ledger.Repositories.Transactions;

public class TransactionRepository(KovaDbContext database) : ITransactionRepository
{
    public async Task<CreateTransactionResult> CreateAsync(CreateTransactionCommand input)
    {
        TransactionStatus status = (TransactionStatus)input.Status;

        Transaction transaction = new()
        {
            PublicId = Guid.NewGuid(),
            IdempotencyKey = input.IdempotencyKey,
            Type = (TransactionType)input.Type,
            Status = status,
            SourceAccountId = input.SourceAccountId,
            DestinationAccountId = input.DestinationAccountId,
            AmountInCents = input.AmountInCents,
            Description = input.Description,
            InitiatedBy = input.CustomerId,
            InitiatedAt = DateTime.UtcNow,
            SettledAt = status == TransactionStatus.Settled ? DateTime.UtcNow : null
        };

        database.Transactions.Add(transaction);
        await database.SaveChangesAsync();

        return new CreateTransactionResult
        {
            TransactionId = transaction.Id
        };
    }
}

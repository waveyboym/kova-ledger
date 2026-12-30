using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Contracts.Transactions.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Transactions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Repositories.Transactions;

public class TransactionRepository(KovaDbContext database) : ITransactionRepository
{
    public async Task<CreateTransactionResult?> CreateAsync(CreateTransactionCommand input)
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

        try
        {
            database.Transactions.Add(transaction);
            await database.SaveChangesAsync();

            return new CreateTransactionResult
            {
                TransactionId = transaction.Id
            };
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            database.Entry(transaction).State = EntityState.Detached;

            return null;
        }
    }

    public async Task<GetTransactionResult?> GetAsync(GetTransactionCommand input)
    {
        Transaction? transaction = await database.Transactions.SingleOrDefaultAsync(transaction => transaction.IdempotencyKey == input.IdempotencyKey);

        if (transaction == null)
        {
            return null;
        }

        return new GetTransactionResult
        {
            TransactionId = transaction.Id,
            SourceAccountId = transaction.SourceAccountId,
            DestinationAccountId = transaction.DestinationAccountId,
            AmountInCents = transaction.AmountInCents,
            InitiatedBy = transaction.InitiatedBy
        };
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 };
}

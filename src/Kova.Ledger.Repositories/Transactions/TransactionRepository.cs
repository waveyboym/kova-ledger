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
            ReversesTransactionId = input.ReversesTransactionId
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
        Transaction? transaction = await database.Transactions.AsNoTracking().SingleOrDefaultAsync(transaction => transaction.IdempotencyKey == input.IdempotencyKey);

        return ToResult(transaction);
    }

    public async Task<GetTransactionResult?> GetByIdAsync(int transactionId)
    {
        Transaction? transaction = await database.Transactions.AsNoTracking().SingleOrDefaultAsync(transaction => transaction.Id == transactionId);

        return ToResult(transaction);
    }

    public async Task<GetTransactionResult?> GetSettledReversalAsync(int reversesTransactionId)
    {
        Transaction? transaction = await database.Transactions.AsNoTracking().SingleOrDefaultAsync(transaction => transaction.ReversesTransactionId == reversesTransactionId && transaction.Status == TransactionStatus.Settled);

        return ToResult(transaction);
    }

    public async Task SettleTransactionAsync(SettleTransactionCommand input)
    {
        await database.Transactions.Where(transaction => transaction.IdempotencyKey == input.IdempotencyKey)
            .ExecuteUpdateAsync(setters => setters
            .SetProperty(transaction => transaction.Status, TransactionStatus.Settled)
            .SetProperty(transaction => transaction.SettledAt, DateTime.UtcNow));
    }

    public async Task FailTransactionAsync(FailTransactionCommand input)
    {
        await database.Transactions.Where(transaction => transaction.IdempotencyKey == input.IdempotencyKey)
            .ExecuteUpdateAsync(setters => setters
            .SetProperty(transaction => transaction.Status, TransactionStatus.Failed)
            .SetProperty(transaction => transaction.FailedAt, DateTime.UtcNow)
            .SetProperty(transaction => transaction.FailureReason, input.FailureReason));
    }

    private static GetTransactionResult? ToResult(Transaction? transaction)
    {
        if (transaction == null)
        {
            return null;
        }

        return new GetTransactionResult
        {
            TransactionId = transaction.Id,
            SourceAccountId = transaction.SourceAccountId,
            DestinationAccountId = transaction.DestinationAccountId,
            IdempotencyKey = transaction.IdempotencyKey,
            AmountInCents = transaction.AmountInCents,
            InitiatedBy = transaction.InitiatedBy,
            Status = (Contracts.Transactions.Enums.TransactionStatus)transaction.Status,
            Type = (Contracts.Transactions.Enums.TransactionType)transaction.Type,
            FailureReason = transaction.FailureReason,
            ReversesTransactionId = transaction.ReversesTransactionId
        };
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 };
}

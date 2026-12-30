using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;
using Kova.Ledger.Contracts.Transactions.Repositories;
using Kova.Ledger.Contracts.Transactions.Services;

namespace Kova.Ledger.Services.Transactions;

public class TransactionService(ITransactionRepository transactionRepository) : ITransactionService
{
    private const long LargestAllowedAmountInCents = 9_999_999_999;
    private readonly ITransactionRepository _transactionRepository = transactionRepository;

    public async Task<CreateTransactionResult?> CreateAsync(CreateTransactionCommand input)
    {
        EnsureNotSelfTransaction(input.SourceAccountId, input.DestinationAccountId);
        EnsureAmountIsInRange(input.AmountInCents);
        return await _transactionRepository.CreateAsync(input);
    }

    public async Task<GetTransactionResult> GetAsync(GetTransactionCommand input)
    {
        return await _transactionRepository.GetAsync(input) ?? throw new InvalidOperationException("Transaction does not exist and exists at the same time");
    }

    public void EnsureRepeatMatchesOriginal(CreateTransactionCommand repeat, GetTransactionResult original)
    {
        if (repeat.AmountInCents != original.AmountInCents || repeat.DestinationAccountId != original.DestinationAccountId || repeat.SourceAccountId != original.SourceAccountId || repeat.CustomerId != original.InitiatedBy)
        {
            throw new InvalidOperationException("Cannot repeat a different transaction with an existing idempotency key");
        }
    }

    private static void EnsureAmountIsInRange(long amountInCents)
    {
        if (amountInCents <= 0 || amountInCents > LargestAllowedAmountInCents)
        {
            throw new ArgumentOutOfRangeException(nameof(amountInCents), "Amount must be greater than zero and less than or equal to the largest allowed amount.");
        }
    }

    private static void EnsureNotSelfTransaction(int sourceAccountId, int destinationAccountId)
    {
        if (sourceAccountId == destinationAccountId)
        {
            throw new ArgumentException("Cannot move money to same account");
        }
    }
}

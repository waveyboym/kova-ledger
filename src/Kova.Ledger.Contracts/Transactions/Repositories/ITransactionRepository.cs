using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;

namespace Kova.Ledger.Contracts.Transactions.Repositories;

public interface ITransactionRepository
{
    public Task<CreateTransactionResult?> CreateAsync(CreateTransactionCommand input);
    public Task<GetTransactionResult?> GetAsync(GetTransactionCommand input);
    public Task<GetTransactionResult?> GetByIdAsync(int transactionId);
    public Task<GetTransactionResult?> GetSettledReversalAsync(int reversesTransactionId);
    public Task SettleTransactionAsync(SettleTransactionCommand input);
    public Task FailTransactionAsync(FailTransactionCommand input);
}

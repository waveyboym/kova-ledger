using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;

namespace Kova.Ledger.Contracts.Transactions.Services;

public interface ITransactionService
{
    public Task<CreateTransactionResult?> CreateAsync(CreateTransactionCommand input);
    public Task<GetTransactionResult> GetAsync(GetTransactionCommand input);
    public void EnsureRepeatMatchesOriginal(CreateTransactionCommand repeat, GetTransactionResult original);
}

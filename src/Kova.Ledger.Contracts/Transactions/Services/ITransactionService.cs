using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;

namespace Kova.Ledger.Contracts.Transactions.Services;

public interface ITransactionService
{
    public Task<CreateTransactionResult?> CreateAsync(CreateTransactionCommand input);
    public Task SettleTransactionAsync(SettleTransactionCommand input);
    public Task FailTransactionAsync(FailTransactionCommand input);
    public Task<GetTransactionResult> GetAsync(GetTransactionCommand input);
    public void EnsureRepeatMatchesOriginal(CreateTransactionCommand repeat, GetTransactionResult original);
    public void EnsureTransactionHasNotPreviouslyFailed(CreateTransactionCommand repeat, GetTransactionResult original);
}

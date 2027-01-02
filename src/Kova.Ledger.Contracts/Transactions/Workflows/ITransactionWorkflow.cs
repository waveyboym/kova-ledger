using Kova.Ledger.Contracts.Transactions.Inputs;
using Kova.Ledger.Contracts.Transactions.Outputs;

namespace Kova.Ledger.Contracts.Transactions.Workflows;

public interface ITransactionWorkflow
{
    public Task<CreateDepositResult> DepositAsync(CreateDepositCommand input);
    public Task<CreateTransferResult> TransferAsync(CreateTransferCommand input);
    public Task<CreateReversalResult> ReverseAsync(CreateReversalCommand input);
}

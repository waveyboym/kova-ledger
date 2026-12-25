using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;

namespace Kova.Ledger.Contracts.Ledger.Workflows;

public interface ILedgerWorkflow
{
    public Task<PostLedgerResult> PostLedgerAsync(PostLedgerCommand input);
    public Task<GetBalanceResult> GetBalanceAsync(GetBalanceQuery input);
}

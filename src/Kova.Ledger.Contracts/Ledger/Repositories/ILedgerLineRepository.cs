using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;

namespace Kova.Ledger.Contracts.Ledger.Repositories;

public interface ILedgerLineRepository
{
    public Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input);
    public Task<GetLedgerLineTotalsResult> GetTotalsAsync(GetBalanceQuery input);
}

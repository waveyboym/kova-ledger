using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;

namespace Kova.Ledger.Tests.Ledger;

internal sealed class LedgerLineRepositoryThatCannotSave(ILedgerLineRepository ledgerLineRepository) : ILedgerLineRepository
{
    public Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input)
    {
        throw new LedgerLinesCouldNotBeSavedException();
    }

    public Task<GetLedgerLineTotalsResult> GetTotalsAsync(GetBalanceQuery input)
    {
        return ledgerLineRepository.GetTotalsAsync(input);
    }
}

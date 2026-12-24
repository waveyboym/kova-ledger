using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;

namespace Kova.Ledger.Contracts.Ledger.Services;

public interface IJournalEntryService
{
    public Task<CreateJournalResult> CreateAsync(CreateJournalCommand input);
}

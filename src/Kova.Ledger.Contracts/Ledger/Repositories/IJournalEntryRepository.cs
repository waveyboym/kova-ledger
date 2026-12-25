using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;

namespace Kova.Ledger.Contracts.Ledger.Repositories;

public interface IJournalEntryRepository
{
    public Task<CreateJournalResult> CreateAsync(CreateJournalCommand input);
}

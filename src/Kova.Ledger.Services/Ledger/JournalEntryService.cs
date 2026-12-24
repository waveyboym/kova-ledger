using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Contracts.Ledger.Services;

namespace Kova.Ledger.Services.Ledger;

public class JournalEntryService(IJournalEntryRepository journalEntryRepository) : IJournalEntryService
{
    private readonly IJournalEntryRepository _journalEntryRepository = journalEntryRepository;

    public async Task<CreateJournalResult> CreateAsync(CreateJournalCommand input)
    {
        return await _journalEntryRepository.CreateAsync(input);
    }
}

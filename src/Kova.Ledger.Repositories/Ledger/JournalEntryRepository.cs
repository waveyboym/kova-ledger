using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;

namespace Kova.Ledger.Repositories.Ledger;

public class JournalEntryRepository(KovaDbContext database) : IJournalEntryRepository
{
    public async Task<CreateJournalResult> CreateAsync(CreateJournalCommand input)
    {
        JournalEntry entry = new()
        {
            TransactionId = input.TransactionId,
            Description = input.Description,
            PostedAt = input.PostedAt,
            CreatedBy = input.CreatedBy
        };

        database.JournalEntries.Add(entry);
        await database.SaveChangesAsync();

        return new CreateJournalResult { Id = entry.Id };
    }
}

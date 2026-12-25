using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;

namespace Kova.Ledger.Repositories.Ledger;

public class LedgerLineRepository(KovaDbContext database) : ILedgerLineRepository
{
    public async Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input)
    {
        List<LedgerLine> lines = [.. input.Select(line => new LedgerLine
        {
            JournalEntryId = line.JournalEntryId,
            AccountId = line.AccountId,
            AmountInCents = line.AmountInCents,
            Direction = (LedgerLineDirection)line.Direction
        })];

        database.LedgerLines.AddRange(lines);
        await database.SaveChangesAsync();

        return new CreateLedgerLineResult { Ids = lines.Select(l => l.Id).ToList() };
    }
}

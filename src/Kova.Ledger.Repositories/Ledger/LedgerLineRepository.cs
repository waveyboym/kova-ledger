using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;
using Microsoft.EntityFrameworkCore;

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

    public async Task<GetLedgerLineTotalsResult> GetTotalsAsync(GetBalanceQuery input)
    {
        GetLedgerLineTotalsResult? totals = await database.LedgerLines
            .Where(line => line.AccountId == input.AccountId)
            .GroupBy(line => line.AccountId)
            .Select(accountLines => new GetLedgerLineTotalsResult
            {
                DebitTotalInCents = accountLines.Sum(line => line.Direction == LedgerLineDirection.Debit ? line.AmountInCents : 0L),
                CreditTotalInCents = accountLines.Sum(line => line.Direction == LedgerLineDirection.Credit ? line.AmountInCents : 0L),
            })
            .SingleOrDefaultAsync();

        return totals ?? new GetLedgerLineTotalsResult();
    }
}

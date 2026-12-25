using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Repositories.Ledger;
using Kova.Ledger.Services.Ledger;
using Kova.Ledger.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Ledger;

[Collection(nameof(SharedDatabase))]
public class LedgerLineServiceTests(DatabaseFixture database)
{
    [Fact]
    public async Task Unbalanced_lines_are_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction deposit = await LedgerTestData.SaveDepositAsync(context);
        JournalEntry entry = await SaveJournalEntryAsync(context, deposit);
        LedgerLineService service = new(new LedgerLineRepository(context));
        List<CreateLedgerLineCommand> unbalancedLines =
        [
            new() { JournalEntryId = entry.Id, AccountId = deposit.SourceAccountId, AmountInCents = 5000, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Debit },
            new() { JournalEntryId = entry.Id, AccountId = deposit.DestinationAccountId, AmountInCents = 4000, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Credit },
        ];

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateManyAsync(unbalancedLines));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.LedgerLines.AnyAsync(line => line.JournalEntryId == entry.Id));
    }

    [Fact]
    public async Task A_single_line_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction deposit = await LedgerTestData.SaveDepositAsync(context);
        JournalEntry entry = await SaveJournalEntryAsync(context, deposit);
        LedgerLineService service = new(new LedgerLineRepository(context));
        List<CreateLedgerLineCommand> singleLine =
        [
            new() { JournalEntryId = entry.Id, AccountId = deposit.SourceAccountId, AmountInCents = 5000, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Debit },
        ];

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateManyAsync(singleLine));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.LedgerLines.AnyAsync(line => line.JournalEntryId == entry.Id));
    }

    [Fact]
    public async Task No_lines_are_rejected()
    {
        await using KovaDbContext context = database.CreateContext();
        LedgerLineService service = new(new LedgerLineRepository(context));
        List<CreateLedgerLineCommand> noLines = [];

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateManyAsync(noLines));
    }

    [Fact]
    public async Task Lines_for_different_journal_entries_are_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction firstDeposit = await LedgerTestData.SaveDepositAsync(context);
        Transaction secondDeposit = await LedgerTestData.SaveDepositAsync(context);
        JournalEntry firstEntry = await SaveJournalEntryAsync(context, firstDeposit);
        JournalEntry secondEntry = await SaveJournalEntryAsync(context, secondDeposit);
        LedgerLineService service = new(new LedgerLineRepository(context));
        List<CreateLedgerLineCommand> linesForTwoEntries =
        [
            new() { JournalEntryId = firstEntry.Id, AccountId = firstDeposit.SourceAccountId, AmountInCents = 5000, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Debit },
            new() { JournalEntryId = secondEntry.Id, AccountId = secondDeposit.DestinationAccountId, AmountInCents = 5000, Direction = Contracts.Ledger.Enums.LedgerLineDirection.Credit },
        ];

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateManyAsync(linesForTwoEntries));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.LedgerLines.AnyAsync(line => line.JournalEntryId == firstEntry.Id || line.JournalEntryId == secondEntry.Id));
    }

    private static async Task<JournalEntry> SaveJournalEntryAsync(KovaDbContext context, Transaction deposit)
    {
        JournalEntry entry = new()
        {
            TransactionId = deposit.Id,
            Description = "Test journal entry",
            PostedAt = DateTime.UtcNow,
            CreatedBy = deposit.InitiatedBy,
        };
        context.JournalEntries.Add(entry);
        await context.SaveChangesAsync();

        return entry;
    }
}

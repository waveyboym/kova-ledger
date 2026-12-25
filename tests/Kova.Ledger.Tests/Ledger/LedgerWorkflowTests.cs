using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Repositories.Common;
using Kova.Ledger.Repositories.Ledger;
using Kova.Ledger.Services.Ledger;
using Kova.Ledger.Tests.Common;
using Kova.Ledger.Workflows.Ledger;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Tests.Ledger;

[Collection(nameof(SharedDatabase))]
public class LedgerWorkflowTests(DatabaseFixture database)
{
    [Fact]
    public async Task A_balanced_entry_is_saved_with_all_its_lines()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction deposit = await LedgerTestData.SaveDepositAsync(context);

        PostLedgerResult result = await CreateWorkflow(context).PostLedgerAsync(new PostLedgerCommand
        {
            TransactionId = deposit.Id,
            SourceAccountId = deposit.SourceAccountId,
            DestinationAccountId = deposit.DestinationAccountId,
            AmountInCents = deposit.AmountInCents,
            Description = "Test journal entry",
            CreatedBy = deposit.InitiatedBy,
        });

        await using KovaDbContext freshContext = database.CreateContext();
        JournalEntry savedEntry = await freshContext.JournalEntries.SingleAsync(saved => saved.Id == result.JournalId);
        List<LedgerLine> savedLines = await freshContext.LedgerLines
            .Where(line => line.JournalEntryId == result.JournalId)
            .ToListAsync();

        Assert.Equal(deposit.Id, savedEntry.TransactionId);
        Assert.Equal(2, savedLines.Count);
        Assert.Equal(deposit.AmountInCents, savedLines.Single(line => line.Direction == Entities.Ledger.LedgerLineDirection.Debit).AmountInCents);
        Assert.Equal(deposit.AmountInCents, savedLines.Single(line => line.Direction == Entities.Ledger.LedgerLineDirection.Credit).AmountInCents);
    }

    [Fact]
    public async Task No_entry_or_lines_remain_when_a_line_cannot_be_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction deposit = await LedgerTestData.SaveDepositAsync(context);
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<DbUpdateException>(() => CreateWorkflow(context).PostLedgerAsync(new PostLedgerCommand
        {
            TransactionId = deposit.Id,
            SourceAccountId = accountIdThatDoesNotExist,
            DestinationAccountId = deposit.DestinationAccountId,
            AmountInCents = deposit.AmountInCents,
            Description = "Test journal entry",
            CreatedBy = deposit.InitiatedBy,
        }));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.TransactionId == deposit.Id));
        Assert.False(await freshContext.LedgerLines.AnyAsync(line => line.AccountId == deposit.DestinationAccountId));
    }

    private static LedgerWorkflow CreateWorkflow(KovaDbContext context)
    {
        return new LedgerWorkflow(
            new JournalEntryService(new JournalEntryRepository(context)),
            new LedgerLineService(new LedgerLineRepository(context)),
            new DatabaseTransactionStarter(context));
    }
}

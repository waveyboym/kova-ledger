using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Database;
using Kova.Ledger.Entities.Ledger;
using Kova.Ledger.Entities.Transactions;
using Kova.Ledger.Tests.Common;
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

        PostLedgerResult result = await LedgerTestData.CreateWorkflow(context).PostLedgerAsync(new PostLedgerCommand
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

        await Assert.ThrowsAsync<LedgerLinesCouldNotBeSavedException>(() => LedgerTestData.CreateWorkflowWhoseLedgerLinesCannotBeSaved(context).PostLedgerAsync(new PostLedgerCommand
        {
            TransactionId = deposit.Id,
            SourceAccountId = deposit.SourceAccountId,
            DestinationAccountId = deposit.DestinationAccountId,
            AmountInCents = deposit.AmountInCents,
            Description = "Test journal entry",
            CreatedBy = deposit.InitiatedBy,
        }));

        await using KovaDbContext freshContext = database.CreateContext();
        Assert.False(await freshContext.JournalEntries.AnyAsync(entry => entry.TransactionId == deposit.Id));
        Assert.False(await freshContext.LedgerLines.AnyAsync(line => line.AccountId == deposit.DestinationAccountId));
    }

    [Fact]
    public async Task An_entry_for_an_account_that_does_not_exist_is_rejected_and_nothing_is_saved()
    {
        await using KovaDbContext context = database.CreateContext();
        Transaction deposit = await LedgerTestData.SaveDepositAsync(context);
        int accountIdThatDoesNotExist = int.MaxValue;

        await Assert.ThrowsAsync<InvalidOperationException>(() => LedgerTestData.CreateWorkflow(context).PostLedgerAsync(new PostLedgerCommand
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
}

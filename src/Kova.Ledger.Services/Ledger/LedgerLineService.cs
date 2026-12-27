using Kova.Ledger.Contracts.Ledger.Inputs;
using Kova.Ledger.Contracts.Ledger.Outputs;
using Kova.Ledger.Contracts.Ledger.Repositories;
using Kova.Ledger.Contracts.Ledger.Services;

namespace Kova.Ledger.Services.Ledger;

public class LedgerLineService(ILedgerLineRepository ledgerLineRepository) : ILedgerLineService
{
    private readonly ILedgerLineRepository _ledgerLineRepository = ledgerLineRepository;

    public async Task<CreateLedgerLineResult> CreateManyAsync(List<CreateLedgerLineCommand> input)
    {
        EnsureAtLeastTwoLines(input);
        EnsureBalancedLines(input);
        EnsureBelongsToSameJournalEntry(input);
        return await _ledgerLineRepository.CreateManyAsync(input);
    }

    public async Task<GetBalanceResult> GetCustomerAccountBalanceAsync(GetBalanceQuery input)
    {
        GetLedgerLineTotalsResult totals = await _ledgerLineRepository.GetTotalsAsync(input);

        return new GetBalanceResult { BalanceInCents = totals.CreditTotalInCents - totals.DebitTotalInCents };
    }

    public async Task<GetBalanceResult> GetBankAccountBalanceAsync(GetBalanceQuery input)
    {
        GetLedgerLineTotalsResult totals = await _ledgerLineRepository.GetTotalsAsync(input);

        return new GetBalanceResult { BalanceInCents = totals.DebitTotalInCents - totals.CreditTotalInCents };
    }

    public async Task EnsureBalanceCoversAmountAsync(EnsureBalanceCoversAmountCommand input)
    {
        GetBalanceResult result = await GetCustomerAccountBalanceAsync(new GetBalanceQuery { AccountId = input.AccountId });

        if (result.BalanceInCents < input.AmountInCents)
        {
            throw new InvalidOperationException("Cannot transfer more than your account balance");
        }
    }

    private static void EnsureBelongsToSameJournalEntry(List<CreateLedgerLineCommand> lines)
    {
        int journalEntryId = lines.First().JournalEntryId;
        if (lines.Any(line => line.JournalEntryId != journalEntryId))
        {
            throw new ArgumentException("All ledger lines must belong to the same journal entry.");
        }
    }

    private static void EnsureAtLeastTwoLines(List<CreateLedgerLineCommand> lines)
    {
        if (lines.Count < 2)
        {
            throw new ArgumentException("At least two ledger lines are required.");
        }
    }

    private static void EnsureBalancedLines(List<CreateLedgerLineCommand> lines)
    {
        long totalDebit = lines.Where(line => line.Direction == Contracts.Ledger.Enums.LedgerLineDirection.Debit).Sum(line => line.AmountInCents);
        long totalCredit = lines.Where(line => line.Direction == Contracts.Ledger.Enums.LedgerLineDirection.Credit).Sum(line => line.AmountInCents);

        if (totalDebit != totalCredit)
        {
            throw new ArgumentException("The total debit and credit amounts must be equal.");
        }
    }
}

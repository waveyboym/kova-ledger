using Kova.Ledger.Contracts.Ledger.Enums;

namespace Kova.Ledger.Contracts.Ledger.Inputs;

public class CreateLedgerLineCommand
{
    public int JournalEntryId { get; set; }
    public int AccountId { get; set; }
    public long AmountInCents { get; set; }
    public LedgerLineDirection Direction { get; set; }
}

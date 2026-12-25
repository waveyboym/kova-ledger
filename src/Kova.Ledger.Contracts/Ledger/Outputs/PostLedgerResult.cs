namespace Kova.Ledger.Contracts.Ledger.Outputs;

public class PostLedgerResult
{
    public int JournalId { get; set; }
    public required List<int> Ids { get; set; }
}

namespace Kova.Ledger.Contracts.Ledger.Inputs;

public class CreateJournalCommand
{
    public int TransactionId { get; set; }
    public required string Description { get; set; }
    public DateTime PostedAt { get; set; }
    public int CreatedBy { get; set; }
}

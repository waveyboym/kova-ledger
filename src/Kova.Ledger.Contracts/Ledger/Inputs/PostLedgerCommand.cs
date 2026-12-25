namespace Kova.Ledger.Contracts.Ledger.Inputs;

public class PostLedgerCommand
{
    public int TransactionId { get; set; }
    public long AmountInCents { get; set; }
    public int CreatedBy { get; set; }
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public required string Description { get; set; }
}

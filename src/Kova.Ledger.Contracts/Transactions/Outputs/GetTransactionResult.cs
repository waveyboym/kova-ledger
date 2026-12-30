namespace Kova.Ledger.Contracts.Transactions.Outputs;

public class GetTransactionResult
{
    public int TransactionId { get; set; }
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public long AmountInCents { get; set; }
    public int InitiatedBy { get; set; }
}

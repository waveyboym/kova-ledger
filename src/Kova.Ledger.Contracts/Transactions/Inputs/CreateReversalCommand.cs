namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class CreateReversalCommand
{
    public int ReversesTransactionId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string Description { get; set; }
}

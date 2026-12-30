namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class FailTransactionCommand
{
    public Guid IdempotencyKey { get; set; }
    public string? FailureReason { get; set; }
}

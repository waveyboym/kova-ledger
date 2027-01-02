using Kova.Ledger.Contracts.Transactions.Enums;

namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class CreateTransactionCommand
{
    public TransactionType Type { get; set; }
    public TransactionStatus Status { get; set; }
    public int CustomerId { get; set; }
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public long AmountInCents { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string? Description { get; set; }
    public int? ReversesTransactionId { get; set; }
}

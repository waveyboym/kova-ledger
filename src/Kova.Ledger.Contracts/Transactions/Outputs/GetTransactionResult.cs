using Kova.Ledger.Contracts.Transactions.Enums;

namespace Kova.Ledger.Contracts.Transactions.Outputs;

public class GetTransactionResult
{
    public int TransactionId { get; set; }
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public long AmountInCents { get; set; }
    public int InitiatedBy { get; set; }
    public TransactionStatus Status { get; set; }
    public TransactionType Type { get; set; }
    public string? FailureReason { get; set; }
    public int? ReversesTransactionId { get; set; }
}

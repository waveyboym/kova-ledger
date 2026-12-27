namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class CreateTransferCommand
{
    public int DebitAccountId { get; set; }
    public int CreditAccountId { get; set; }
    public long AmountInCents { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string Description { get; set; }
}

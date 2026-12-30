namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class GetTransactionCommand
{
    public Guid IdempotencyKey { get; set; }
}

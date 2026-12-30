namespace Kova.Ledger.Contracts.Transactions.Inputs;

public class SettleTransactionCommand
{
    public Guid IdempotencyKey { get; set; }
}

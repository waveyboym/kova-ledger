namespace Kova.Ledger.Contracts.Ledger.Inputs;

public class HasBalanceCommand
{
    public int AccountId { get; set; }
    public long AmountInCents { get; set; }
}

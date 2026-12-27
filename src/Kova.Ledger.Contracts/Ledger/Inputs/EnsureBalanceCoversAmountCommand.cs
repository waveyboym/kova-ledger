namespace Kova.Ledger.Contracts.Ledger.Inputs;

public class EnsureBalanceCoversAmountCommand
{
    public int AccountId { get; set; }
    public long AmountInCents { get; set; }
}

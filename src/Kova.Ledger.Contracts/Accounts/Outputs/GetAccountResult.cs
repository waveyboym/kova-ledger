namespace Kova.Ledger.Contracts.Accounts.Outputs;

public class GetAccountResult
{
    public int AccountId { get; set; }
    public Guid PublicId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime OpenedAt { get; set; }
}

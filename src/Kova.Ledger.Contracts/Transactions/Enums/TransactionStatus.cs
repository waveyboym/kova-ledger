namespace Kova.Ledger.Contracts.Transactions.Enums;

public enum TransactionStatus
{
    Initiated = 1,
    Authorized = 2,
    Processing = 3,
    Settled = 4,
    Failed = 5,
    Cancelled = 6
}

using System.Runtime.Serialization;

namespace Kova.Ledger.Entities.Transactions;

public enum TransactionStatus
{
    [EnumMember(Value = "Initiated")]
    Initiated = 1,
    [EnumMember(Value = "Authorized")]
    Authorized = 2,
    [EnumMember(Value = "Processing")]
    Processing = 3,
    [EnumMember(Value = "Settled")]
    Settled = 4,
    [EnumMember(Value = "Failed")]
    Failed = 5,
    [EnumMember(Value = "Cancelled")]
    Cancelled = 6
}

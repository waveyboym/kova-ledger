using System.Runtime.Serialization;

namespace Kova.Ledger.Entities.Transactions;

public enum TransactionType
{
    [EnumMember(Value = "Deposit")]
    Deposit = 1,
    [EnumMember(Value = "TransferInternal")]
    TransferInternal = 2,
    [EnumMember(Value = "Reversal")]
    Reversal = 3
}

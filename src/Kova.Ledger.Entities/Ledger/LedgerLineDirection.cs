using System.Runtime.Serialization;

namespace Kova.Ledger.Entities.Ledger;

public enum LedgerLineDirection
{
    [EnumMember(Value = "Debit")]
    Debit = 1,
    [EnumMember(Value = "Credit")]
    Credit = 2
}

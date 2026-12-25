using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Kova.Ledger.Entities.Accounts;
using Kova.Ledger.Entities.Common;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Entities.Ledger;

[Table("LedgerLines")]
public class LedgerLine : EntityBase
{
    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(JournalEntry))]
    public int JournalEntryId { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public JournalEntry? JournalEntry { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(Account))]
    public int AccountId { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Account? Account { get; set; }

    [Required]
    [Range(typeof(long), "1", "9999999999", ErrorMessage = "Amount must be a positive value.")]
    public long AmountInCents { get; set; }

    [Required]
    [EnumDataType(typeof(LedgerLineDirection))]
    public LedgerLineDirection Direction { get; set; }
}

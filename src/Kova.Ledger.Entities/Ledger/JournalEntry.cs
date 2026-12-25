using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Kova.Ledger.Entities.Common;
using Kova.Ledger.Entities.Customers;
using Kova.Ledger.Entities.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Entities.Ledger;

[Table("JournalEntries")]
public class JournalEntry : EntityBase
{
    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(Transaction))]
    public int TransactionId { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Transaction? Transaction { get; set; }

    [Required]
    [StringLength(255)]
    public required string Description { get; set; }

    [Required]
    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime PostedAt { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    [ForeignKey(nameof(CreatedByCustomer))]
    public int CreatedBy { get; set; }

    [Required]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Customer? CreatedByCustomer { get; set; }
}

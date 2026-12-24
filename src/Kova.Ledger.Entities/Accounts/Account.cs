using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Kova.Ledger.Entities.Common;
using Kova.Ledger.Entities.Customers;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Entities.Accounts;

[Table("Accounts")]
public class Account : EntityWithPublicId
{
    [ForeignKey(nameof(Customer))]
    public int? CustomerId { get; set; }

    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Customer? Customer { get; set; }

    [Required]
    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime OpenedAt { get; set; }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Kova.Ledger.Entities.Common;

namespace Kova.Ledger.Entities.Customers;

[Table("Customers")]
public class Customer : EntityWithPublicId
{
    [Required]
    [StringLength(100)]
    public required string Name { get; set; }

    [Required]
    [Range(typeof(DateTime), "2026-12-23", "2099-12-31", ErrorMessage = "Date must be between 2026-12-23 and 2099-12-31.")]
    public DateTime CreatedAt { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace Kova.Ledger.Entities;

public abstract class EntityBase
{
    [Required]
    [Range(1, int.MaxValue)]
    public int Id { get; set; }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Kova.Ledger.Entities.Common;

[Index(nameof(PublicId), IsUnique = true)]
public abstract class EntityWithPublicId : EntityBase
{
    [Required]
    public Guid PublicId { get; set; }
}

using Kova.Ledger.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kova.Ledger.Database;

public class LedgerLineConfiguration : IEntityTypeConfiguration<LedgerLine>
{
    public void Configure(EntityTypeBuilder<LedgerLine> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_LedgerLines_AmountInCents_Positive", "[AmountInCents] > 0"));
    }
}

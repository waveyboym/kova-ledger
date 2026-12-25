using Kova.Ledger.Entities.Ledger;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kova.Ledger.Database.Ledger;

public class LedgerLineConfiguration : IEntityTypeConfiguration<LedgerLine>
{
    public void Configure(EntityTypeBuilder<LedgerLine> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_LedgerLines_AmountInCents_Positive", "[AmountInCents] > 0");
            table.HasCheckConstraint("CK_LedgerLines_Direction_Defined", "[Direction] IN (1, 2)");
        });
    }
}

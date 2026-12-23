using Kova.Ledger.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kova.Ledger.Database;

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_Transactions_AmountInCents_Positive", "[AmountInCents] > 0"));
    }
}

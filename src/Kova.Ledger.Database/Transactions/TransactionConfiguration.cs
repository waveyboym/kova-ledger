using Kova.Ledger.Entities.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kova.Ledger.Database.Transactions;

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Transactions_AmountInCents_Positive", "[AmountInCents] > 0");
            table.HasCheckConstraint("CK_Transactions_Type_Defined", "[Type] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_Transactions_Status_Defined", "[Status] IN (1, 2, 3, 4, 5, 6)");
        });
    }
}

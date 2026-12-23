using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kova.Ledger.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddEnumCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Status_Defined",
                table: "Transactions",
                sql: "[Status] IN (1, 2, 3, 4, 5, 6)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Type_Defined",
                table: "Transactions",
                sql: "[Type] IN (1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LedgerLines_Direction_Defined",
                table: "LedgerLines",
                sql: "[Direction] IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Status_Defined",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Type_Defined",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LedgerLines_Direction_Defined",
                table: "LedgerLines");
        }
    }
}

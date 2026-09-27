using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMFlorafern.infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveShadowCustomerId1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesTransactions_Customers_CustomerId1",
                table: "SalesTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SalesTransactions_CustomerId1",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "CustomerId1",
                table: "SalesTransactions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerId1",
                table: "SalesTransactions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesTransactions_CustomerId1",
                table: "SalesTransactions",
                column: "CustomerId1");

            migrationBuilder.AddForeignKey(
                name: "FK_SalesTransactions_Customers_CustomerId1",
                table: "SalesTransactions",
                column: "CustomerId1",
                principalTable: "Customers",
                principalColumn: "CustomerId");
        }
    }
}

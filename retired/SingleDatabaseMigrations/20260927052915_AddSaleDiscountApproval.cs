using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMFlorafern.infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleDiscountApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DiscountApprovedByUserId",
                table: "SalesTransactions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscountCode",
                table: "SalesTransactions",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscountReason",
                table: "SalesTransactions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ManualDiscount",
                table: "SalesTransactions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiscountApprovedByUserId",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "DiscountCode",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "DiscountReason",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "ManualDiscount",
                table: "SalesTransactions");
        }
    }
}

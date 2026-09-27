using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMFlorafern.infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_ProductCode",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_DedupeKey",
                table: "Notifications");

            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "SalesTransactions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "SalesTransactions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "SalesDetails",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "Notifications",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "LoyaltyRewards",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "Customers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "CustomerPreferences",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "CustomerOccasions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "CustomerFeedbacks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "CreditPayments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "CreditPayments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    TenantId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.TenantId);
                });

            migrationBuilder.CreateTable(
                name: "Branches",
                columns: table => new
                {
                    BranchId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContactNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsMain = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.BranchId);
                    table.ForeignKey(
                        name: "FK_Branches_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Subscriptions",
                columns: table => new
                {
                    SubscriptionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MonthlyFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subscriptions", x => x.SubscriptionId);
                    table.ForeignKey(
                        name: "FK_Subscriptions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            // Existing single-shop databases: move all current data into one shop so the foreign keys
            // below can be created (the new TenantId/BranchId columns are 0 until now). The shop and
            // branch match DbSeeder's "florafern" Enterprise shop and its "Main Branch", so the seeder
            // finds and completes them instead of creating duplicates. Tier 3 = Enterprise, Role 1 = SuperAdmin.
            // On an empty database this does nothing.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM Users WHERE Role <> 1)
   OR EXISTS (SELECT 1 FROM Customers)
   OR EXISTS (SELECT 1 FROM Products)
   OR EXISTS (SELECT 1 FROM LoyaltyRewards)
   OR EXISTS (SELECT 1 FROM Notifications)
   OR EXISTS (SELECT 1 FROM CustomerFeedbacks)
BEGIN
    DECLARE @now datetime2 = SYSUTCDATETIME();

    INSERT INTO Tenants (Name, Slug, Tier, IsActive, ContactEmail, ContactNumber, Address, CreatedAt)
    VALUES (N'Florafern Flowers', N'florafern', 3, 1, N'hello@florafern.ph', N'09171234567', N'Matina, Davao City', @now);
    DECLARE @tenantId int = SCOPE_IDENTITY();

    INSERT INTO Branches (TenantId, Name, Address, ContactNumber, IsMain, IsActive, CreatedAt)
    VALUES (@tenantId, N'Main Branch', N'Matina, Davao City', N'09171234567', 1, 1, @now);
    DECLARE @branchId int = SCOPE_IDENTITY();

    UPDATE Customers           SET TenantId = @tenantId;
    UPDATE CustomerPreferences SET TenantId = @tenantId;
    UPDATE CustomerOccasions   SET TenantId = @tenantId;
    UPDATE Products            SET TenantId = @tenantId;
    UPDATE SalesDetails        SET TenantId = @tenantId;
    UPDATE LoyaltyRewards      SET TenantId = @tenantId;
    UPDATE CustomerFeedbacks   SET TenantId = @tenantId;
    UPDATE Notifications       SET TenantId = @tenantId;
    UPDATE SalesTransactions   SET TenantId = @tenantId, BranchId = @branchId;
    UPDATE CreditPayments      SET TenantId = @tenantId, BranchId = @branchId;
    UPDATE Users               SET TenantId = @tenantId WHERE Role <> 1;
END");

            migrationBuilder.CreateIndex(
                name: "IX_Users_BranchId",
                table: "Users",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId",
                table: "Users",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesTransactions_BranchId",
                table: "SalesTransactions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesTransactions_TenantId",
                table: "SalesTransactions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDetails_TenantId",
                table: "SalesDetails",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId_ProductCode",
                table: "Products",
                columns: new[] { "TenantId", "ProductCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications",
                columns: new[] { "TenantId", "DedupeKey" });

            migrationBuilder.CreateIndex(
                name: "IX_LoyaltyRewards_TenantId",
                table: "LoyaltyRewards",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId",
                table: "Customers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPreferences_TenantId",
                table: "CustomerPreferences",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOccasions_TenantId",
                table: "CustomerOccasions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerFeedbacks_TenantId",
                table: "CustomerFeedbacks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditPayments_BranchId",
                table: "CreditPayments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditPayments_TenantId",
                table: "CreditPayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TenantId_Name",
                table: "Branches",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_TenantId",
                table: "Subscriptions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Slug",
                table: "Tenants",
                column: "Slug",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CreditPayments_Branches_BranchId",
                table: "CreditPayments",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "BranchId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CreditPayments_Tenants_TenantId",
                table: "CreditPayments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerFeedbacks_Tenants_TenantId",
                table: "CustomerFeedbacks",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerOccasions_Tenants_TenantId",
                table: "CustomerOccasions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPreferences_Tenants_TenantId",
                table: "CustomerPreferences",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Tenants_TenantId",
                table: "Customers",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LoyaltyRewards_Tenants_TenantId",
                table: "LoyaltyRewards",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Tenants_TenantId",
                table: "Notifications",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Tenants_TenantId",
                table: "Products",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesDetails_Tenants_TenantId",
                table: "SalesDetails",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesTransactions_Branches_BranchId",
                table: "SalesTransactions",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "BranchId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesTransactions_Tenants_TenantId",
                table: "SalesTransactions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Branches_BranchId",
                table: "Users",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "BranchId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Tenants_TenantId",
                table: "Users",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "TenantId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CreditPayments_Branches_BranchId",
                table: "CreditPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_CreditPayments_Tenants_TenantId",
                table: "CreditPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerFeedbacks_Tenants_TenantId",
                table: "CustomerFeedbacks");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerOccasions_Tenants_TenantId",
                table: "CustomerOccasions");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPreferences_Tenants_TenantId",
                table: "CustomerPreferences");

            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Tenants_TenantId",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_LoyaltyRewards_Tenants_TenantId",
                table: "LoyaltyRewards");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Tenants_TenantId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Tenants_TenantId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesDetails_Tenants_TenantId",
                table: "SalesDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesTransactions_Branches_BranchId",
                table: "SalesTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesTransactions_Tenants_TenantId",
                table: "SalesTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Branches_BranchId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Tenants_TenantId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Branches");

            migrationBuilder.DropTable(
                name: "Subscriptions");

            migrationBuilder.DropTable(
                name: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Users_BranchId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_SalesTransactions_BranchId",
                table: "SalesTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SalesTransactions_TenantId",
                table: "SalesTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SalesDetails_TenantId",
                table: "SalesDetails");

            migrationBuilder.DropIndex(
                name: "IX_Products_TenantId_ProductCode",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_LoyaltyRewards_TenantId",
                table: "LoyaltyRewards");

            migrationBuilder.DropIndex(
                name: "IX_Customers_TenantId",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPreferences_TenantId",
                table: "CustomerPreferences");

            migrationBuilder.DropIndex(
                name: "IX_CustomerOccasions_TenantId",
                table: "CustomerOccasions");

            migrationBuilder.DropIndex(
                name: "IX_CustomerFeedbacks_TenantId",
                table: "CustomerFeedbacks");

            migrationBuilder.DropIndex(
                name: "IX_CreditPayments_BranchId",
                table: "CreditPayments");

            migrationBuilder.DropIndex(
                name: "IX_CreditPayments_TenantId",
                table: "CreditPayments");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SalesTransactions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SalesDetails");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "LoyaltyRewards");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerPreferences");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerOccasions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerFeedbacks");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "CreditPayments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CreditPayments");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ProductCode",
                table: "Products",
                column: "ProductCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_DedupeKey",
                table: "Notifications",
                column: "DedupeKey");
        }
    }
}

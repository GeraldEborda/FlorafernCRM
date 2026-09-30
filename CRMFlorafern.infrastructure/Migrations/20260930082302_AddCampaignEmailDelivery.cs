using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMFlorafern.infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignEmailDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedCount",
                table: "MarketingCampaigns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SentCount",
                table: "MarketingCampaigns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryStatus",
                table: "CampaignRecipients",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "CampaignRecipients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Error",
                table: "CampaignRecipients",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SentAt",
                table: "CampaignRecipients",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FailedCount",
                table: "MarketingCampaigns");

            migrationBuilder.DropColumn(
                name: "SentCount",
                table: "MarketingCampaigns");

            migrationBuilder.DropColumn(
                name: "DeliveryStatus",
                table: "CampaignRecipients");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "CampaignRecipients");

            migrationBuilder.DropColumn(
                name: "Error",
                table: "CampaignRecipients");

            migrationBuilder.DropColumn(
                name: "SentAt",
                table: "CampaignRecipients");
        }
    }
}

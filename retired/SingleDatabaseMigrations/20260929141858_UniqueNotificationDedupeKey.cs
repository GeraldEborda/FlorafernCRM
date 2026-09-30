using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMFlorafern.infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UniqueNotificationDedupeKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications");

            // Remove duplicates first so the unique index can be created on existing data: per
            // (TenantId, DedupeKey) keep one row - a sent one if there is any (it is history), otherwise
            // the oldest - and delete the rest.
            migrationBuilder.Sql(@"
WITH ranked AS (
    SELECT NotificationId,
           ROW_NUMBER() OVER (
               PARTITION BY TenantId, DedupeKey
               ORDER BY CASE WHEN Status = 'sent' THEN 0 ELSE 1 END, CreatedAt, NotificationId) AS rn
    FROM Notifications
    WHERE DedupeKey IS NOT NULL
)
DELETE FROM Notifications WHERE NotificationId IN (SELECT NotificationId FROM ranked WHERE rn > 1);");

            // Reminders for occasions of type "Other" used to be created as "System" / "Upcoming System".
            migrationBuilder.Sql(@"
UPDATE Notifications SET Type = 'Occasion', Title = 'Upcoming occasion'
WHERE Type = 'System' AND CustomerOccasionId IS NOT NULL;");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications",
                columns: new[] { "TenantId", "DedupeKey" },
                unique: true,
                filter: "[DedupeKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_DedupeKey",
                table: "Notifications",
                columns: new[] { "TenantId", "DedupeKey" });
        }
    }
}

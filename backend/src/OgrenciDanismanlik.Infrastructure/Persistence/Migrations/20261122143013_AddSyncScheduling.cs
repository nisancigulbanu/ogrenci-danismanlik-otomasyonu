using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_OneRecipient",
                table: "Notifications");

            migrationBuilder.AddColumn<string>(
                name: "Trigger",
                table: "SyncRuns",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                // Bu migration'dan önceki çalışmaların hepsi geliştirmedeki açılış senkronizasyonuydu
                defaultValue: "Startup");

            migrationBuilder.AddColumn<string>(
                name: "TriggeredByUserId",
                table: "SyncRuns",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecipientRole",
                table: "Notifications",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientRole_ReadAt_CreatedAt",
                table: "Notifications",
                columns: new[] { "RecipientRole", "ReadAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_Notifications_OpenRoleGroup",
                table: "Notifications",
                columns: new[] { "RecipientRole", "GroupKey" },
                unique: true,
                filter: "[RecipientRole] IS NOT NULL AND [GroupKey] IS NOT NULL AND [ReadAt] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_OneRecipient",
                table: "Notifications",
                sql: "(CASE WHEN [RecipientStudentId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [RecipientAdvisorId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [RecipientRole] IS NULL THEN 0 ELSE 1 END) = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_RecipientRole_ReadAt_CreatedAt",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "UX_Notifications_OpenRoleGroup",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_OneRecipient",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "Trigger",
                table: "SyncRuns");

            migrationBuilder.DropColumn(
                name: "TriggeredByUserId",
                table: "SyncRuns");

            migrationBuilder.DropColumn(
                name: "RecipientRole",
                table: "Notifications");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_OneRecipient",
                table: "Notifications",
                sql: "([RecipientStudentId] IS NOT NULL AND [RecipientAdvisorId] IS NULL) OR ([RecipientStudentId] IS NULL AND [RecipientAdvisorId] IS NOT NULL)");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecipientStudentId = table.Column<int>(type: "int", nullable: true),
                    RecipientAdvisorId = table.Column<int>(type: "int", nullable: true),
                    RelatedStudentId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Link = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    GroupKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Payload = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.CheckConstraint("CK_Notifications_OneRecipient", "([RecipientStudentId] IS NOT NULL AND [RecipientAdvisorId] IS NULL) OR ([RecipientStudentId] IS NULL AND [RecipientAdvisorId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Notifications_Advisors_RecipientAdvisorId",
                        column: x => x.RecipientAdvisorId,
                        principalTable: "Advisors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Students_RecipientStudentId",
                        column: x => x.RecipientStudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Students_RelatedStudentId",
                        column: x => x.RelatedStudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientAdvisorId_ReadAt_CreatedAt",
                table: "Notifications",
                columns: new[] { "RecipientAdvisorId", "ReadAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientStudentId_ReadAt_CreatedAt",
                table: "Notifications",
                columns: new[] { "RecipientStudentId", "ReadAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RelatedStudentId",
                table: "Notifications",
                column: "RelatedStudentId");

            migrationBuilder.CreateIndex(
                name: "UX_Notifications_OpenGroup",
                table: "Notifications",
                columns: new[] { "RecipientAdvisorId", "GroupKey" },
                unique: true,
                filter: "[GroupKey] IS NOT NULL AND [ReadAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Notifications");
        }
    }
}

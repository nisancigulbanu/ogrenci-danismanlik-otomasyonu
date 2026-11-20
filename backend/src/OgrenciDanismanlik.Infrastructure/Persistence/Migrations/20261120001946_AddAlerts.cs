using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Alerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TermId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DiscussedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DiscussedInMeetingNoteId = table.Column<int>(type: "int", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Alerts_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Alerts_MeetingNotes_DiscussedInMeetingNoteId",
                        column: x => x.DiscussedInMeetingNoteId,
                        principalTable: "MeetingNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Alerts_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Alerts_Terms_TermId",
                        column: x => x.TermId,
                        principalTable: "Terms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DepartmentAlertSettings",
                columns: table => new
                {
                    DepartmentId = table.Column<int>(type: "int", nullable: false),
                    GpaThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    AbsenceMarginWeeks = table.Column<int>(type: "int", nullable: false),
                    RepeatAttemptThreshold = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartmentAlertSettings", x => x.DepartmentId);
                    table.CheckConstraint("CK_DepartmentAlertSettings_AbsenceMargin", "[AbsenceMarginWeeks] BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_DepartmentAlertSettings_Gpa", "[GpaThreshold] > 0 AND [GpaThreshold] <= 4.00");
                    table.CheckConstraint("CK_DepartmentAlertSettings_Repeat", "[RepeatAttemptThreshold] BETWEEN 2 AND 10");
                    table.ForeignKey(
                        name: "FK_DepartmentAlertSettings_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_CourseId",
                table: "Alerts",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_DiscussedInMeetingNoteId",
                table: "Alerts",
                column: "DiscussedInMeetingNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_StudentId_ResolvedAt",
                table: "Alerts",
                columns: new[] { "StudentId", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_TermId",
                table: "Alerts",
                column: "TermId");

            migrationBuilder.CreateIndex(
                name: "UX_Alerts_Key",
                table: "Alerts",
                columns: new[] { "StudentId", "Type", "TermId", "CourseId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alerts");

            migrationBuilder.DropTable(
                name: "DepartmentAlertSettings");
        }
    }
}

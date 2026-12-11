using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicTitleAndFollowUpReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FollowUpReason",
                table: "MeetingNotes",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TopicTitle",
                table: "Appointments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_MeetingNotes_FollowUpReason",
                table: "MeetingNotes",
                sql: "[FollowUpReason] IS NULL OR [RequiresFollowUp] = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_TopicTitle",
                table: "Appointments",
                sql: "[TopicTitle] IS NULL OR [Topic] = 'Other'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_MeetingNotes_FollowUpReason",
                table: "MeetingNotes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_TopicTitle",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "FollowUpReason",
                table: "MeetingNotes");

            migrationBuilder.DropColumn(
                name: "TopicTitle",
                table: "Appointments");
        }
    }
}

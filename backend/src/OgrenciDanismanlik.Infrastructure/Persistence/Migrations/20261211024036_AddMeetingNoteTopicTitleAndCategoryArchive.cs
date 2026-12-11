using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMeetingNoteTopicTitleAndCategoryArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TopicTitle",
                table: "MeetingNotes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "DocumentCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_MeetingNotes_TopicTitle",
                table: "MeetingNotes",
                sql: "[TopicTitle] IS NULL OR [Topic] = 'Other'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_MeetingNotes_TopicTitle",
                table: "MeetingNotes");

            migrationBuilder.DropColumn(
                name: "TopicTitle",
                table: "MeetingNotes");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "DocumentCategories");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMeetingNoteAuthorSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthorFullName",
                table: "MeetingNotes",
                type: "nvarchar(201)",
                maxLength: 201,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AuthorTitle",
                table: "MeetingNotes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            // Mevcut notlar veri kaybı olmadan doldurulur: yazarın bugünkü unvanı ve adı (yeni notlarda yazıldığı anki değer)
            migrationBuilder.Sql("""
                UPDATE n
                SET n.AuthorTitle = a.Title,
                    n.AuthorFullName = a.FirstName + N' ' + a.LastName
                FROM MeetingNotes n
                INNER JOIN Advisors a ON a.Id = n.AdvisorId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AuthorFullName",
                table: "MeetingNotes");

            migrationBuilder.DropColumn(
                name: "AuthorTitle",
                table: "MeetingNotes");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAvailabilityTerm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdvisorAvailabilities_AdvisorId_DayOfWeek",
                table: "AdvisorAvailabilities");

            migrationBuilder.AddColumn<string>(
                name: "AcademicYear",
                table: "AdvisorAvailabilities",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Season",
                table: "AdvisorAvailabilities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // Mevcut (dönemsiz) programlar güncel döneme atanır; uygulamadaki kuralla aynı (AvailabilityTermRules.ForDate):
            // bugünü içeren OBİS güz / bahar dönemi, yoksa ay kuralı (Eylül–Ocak güz, Şubat–Ağustos bahar). Veri kaybı olmaz.
            migrationBuilder.Sql("""
                DECLARE @today date = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'Turkey Standard Time' AS date);

                UPDATE a SET a.AcademicYear = t.AcademicYear, a.Season = t.Season
                FROM AdvisorAvailabilities a
                CROSS JOIN (
                    SELECT TOP 1 AcademicYear, Season FROM Terms
                    WHERE Season IN ('Fall', 'Spring') AND StartDate <= @today AND EndDate >= @today
                    ORDER BY StartDate DESC) t;

                UPDATE AdvisorAvailabilities SET
                    AcademicYear = CASE WHEN MONTH(@today) >= 9
                        THEN CONCAT(YEAR(@today), '-', YEAR(@today) + 1)
                        ELSE CONCAT(YEAR(@today) - 1, '-', YEAR(@today)) END,
                    Season = CASE WHEN MONTH(@today) >= 9 OR MONTH(@today) = 1 THEN 'Fall' ELSE 'Spring' END
                WHERE AcademicYear = '';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorAvailabilities_AdvisorId_AcademicYear_Season_DayOfWeek",
                table: "AdvisorAvailabilities",
                columns: new[] { "AdvisorId", "AcademicYear", "Season", "DayOfWeek" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdvisorAvailabilities_AdvisorId_AcademicYear_Season_DayOfWeek",
                table: "AdvisorAvailabilities");

            migrationBuilder.DropColumn(
                name: "AcademicYear",
                table: "AdvisorAvailabilities");

            migrationBuilder.DropColumn(
                name: "Season",
                table: "AdvisorAvailabilities");

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorAvailabilities_AdvisorId_DayOfWeek",
                table: "AdvisorAvailabilities",
                columns: new[] { "AdvisorId", "DayOfWeek" });
        }
    }
}

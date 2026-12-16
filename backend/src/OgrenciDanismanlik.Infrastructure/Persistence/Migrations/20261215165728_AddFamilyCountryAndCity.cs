using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFamilyCountryAndCity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FamilyCity",
                table: "StudentInfoForms",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FamilyCountryCode",
                table: "StudentInfoForms",
                type: "varchar(2)",
                unicode: false,
                maxLength: 2,
                nullable: true);

            // Mevcut formlarda ülke sorulmuyordu; il seçilmiş olanlar Türkiye'dir
            migrationBuilder.Sql("UPDATE StudentInfoForms SET FamilyCountryCode = 'TR' WHERE FamilyProvinceCode IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FamilyCity",
                table: "StudentInfoForms");

            migrationBuilder.DropColumn(
                name: "FamilyCountryCode",
                table: "StudentInfoForms");
        }
    }
}

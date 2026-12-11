using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddObisConnectionSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ObisConnectionSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    BaseUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ApiKeyProtected = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DepartmentCodes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestDelayMilliseconds = table.Column<int>(type: "int", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ObisConnectionSettings", x => x.Id);
                    table.CheckConstraint("CK_ObisConnectionSettings_Single", "[Id] = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ObisConnectionSettings");
        }
    }
}

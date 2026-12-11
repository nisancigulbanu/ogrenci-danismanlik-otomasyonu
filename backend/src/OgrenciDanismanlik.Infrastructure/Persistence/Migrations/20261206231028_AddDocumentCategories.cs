using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DocumentCategoryId",
                table: "Documents",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdvisorId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OpensOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ClosesOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentCategories", x => x.Id);
                    table.CheckConstraint("CK_DocumentCategories_Dates", "[ClosesOn] >= [OpensOn]");
                    table.ForeignKey(
                        name: "FK_DocumentCategories_Advisors_AdvisorId",
                        column: x => x.AdvisorId,
                        principalTable: "Advisors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentCategoryStudents",
                columns: table => new
                {
                    DocumentCategoryId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentCategoryStudents", x => new { x.DocumentCategoryId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_DocumentCategoryStudents_DocumentCategories_DocumentCategoryId",
                        column: x => x.DocumentCategoryId,
                        principalTable: "DocumentCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentCategoryStudents_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_DocumentCategoryId",
                table: "Documents",
                column: "DocumentCategoryId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Documents_Category",
                table: "Documents",
                sql: "([Type] = 'Category' AND [DocumentCategoryId] IS NOT NULL) OR ([Type] <> 'Category' AND [DocumentCategoryId] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCategories_AdvisorId_ClosesOn",
                table: "DocumentCategories",
                columns: new[] { "AdvisorId", "ClosesOn" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCategoryStudents_StudentId",
                table: "DocumentCategoryStudents",
                column: "StudentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_DocumentCategories_DocumentCategoryId",
                table: "Documents",
                column: "DocumentCategoryId",
                principalTable: "DocumentCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Kategoriye yüklenmiş belgeler "Diğer"e çevrilir; kategori adı açıklamanın başına yazılır (veri kaybolmaz,
            // migration yeniden uygulanabilir). Önce kontrol kuralı kaldırılır, yoksa tür değişikliğini engeller.
            migrationBuilder.DropCheckConstraint(
                name: "CK_Documents_Category",
                table: "Documents");

            migrationBuilder.Sql(@"
UPDATE d
SET d.Type = 'Other',
    d.Description = LEFT(c.Name + CASE WHEN d.Description IS NULL THEN '' ELSE N' · ' + d.Description END, 300)
FROM Documents d
JOIN DocumentCategories c ON c.Id = d.DocumentCategoryId
WHERE d.Type = 'Category';");

            migrationBuilder.DropForeignKey(
                name: "FK_Documents_DocumentCategories_DocumentCategoryId",
                table: "Documents");

            migrationBuilder.DropTable(
                name: "DocumentCategoryStudents");

            migrationBuilder.DropTable(
                name: "DocumentCategories");

            migrationBuilder.DropIndex(
                name: "IX_Documents_DocumentCategoryId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "DocumentCategoryId",
                table: "Documents");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ObisAcademicStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Students",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<bool>(
                name: "CanGraduate",
                table: "Students",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "EducationType",
                table: "Students",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Day");                        // mevcut öğrenciler I. öğretim sayılır; ilk senkronizasyon gerçeğini yazar

            migrationBuilder.AddColumn<bool>(
                name: "ExceedsNormalDuration",
                table: "Students",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDisciplinaryPenalty",
                table: "Students",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "HeadAdvisorId",
                table: "Departments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_HeadAdvisorId",
                table: "Departments",
                column: "HeadAdvisorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Advisors_HeadAdvisorId",
                table: "Departments",
                column: "HeadAdvisorId",
                principalTable: "Advisors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Mevcut veriyi koru: eski kısa bölüm kodu 6 haneli OBİS koduna çevrilir. Böylece senkronizasyon yeni bir
            // bölüm açmaz; bölüm yetkilisi, uyarı ayarları ve müfredat aynı bölüm kaydında kalır.
            migrationBuilder.Sql("UPDATE Departments SET Code = '331100' WHERE Code = 'BM' AND NOT EXISTS (SELECT 1 FROM Departments WHERE Code = '331100');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Departments SET Code = 'BM' WHERE Code = '331100' AND NOT EXISTS (SELECT 1 FROM Departments WHERE Code = 'BM');");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Advisors_HeadAdvisorId",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_Departments_HeadAdvisorId",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "CanGraduate",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "EducationType",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "ExceedsNormalDuration",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "HasDisciplinaryPenalty",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "HeadAdvisorId",
                table: "Departments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Students",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);
        }
    }
}

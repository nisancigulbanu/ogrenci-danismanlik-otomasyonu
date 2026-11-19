using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentObisAdvisor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ObisAdvisorId",
                table: "Students",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_ObisAdvisorId",
                table: "Students",
                column: "ObisAdvisorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Students_Advisors_ObisAdvisorId",
                table: "Students",
                column: "ObisAdvisorId",
                principalTable: "Advisors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Students_Advisors_ObisAdvisorId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Students_ObisAdvisorId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "ObisAdvisorId",
                table: "Students");
        }
    }
}

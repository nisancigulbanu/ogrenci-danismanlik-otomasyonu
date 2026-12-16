using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAppointmentStudentAcknowledgement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousDate",
                table: "Appointments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "PreviousStartTime",
                table: "Appointments",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StudentAcknowledgedAt",
                table: "Appointments",
                type: "datetime2",
                nullable: true);

            // Bu sürümden önce yanıtlanmış randevular için öğrenciye geriye dönük kutu açılmasın
            migrationBuilder.Sql("UPDATE Appointments SET StudentAcknowledgedAt = RespondedAt WHERE RespondedAt IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PreviousDate",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "PreviousStartTime",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "StudentAcknowledgedAt",
                table: "Appointments");
        }
    }
}

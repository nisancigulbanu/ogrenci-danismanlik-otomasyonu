using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentInfoForm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudentInfoForms",
                columns: table => new
                {
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BirthProvinceCode = table.Column<int>(type: "int", nullable: true),
                    Gender = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MaritalStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BloodType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MobilePhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PersonalEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Housing = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CurrentAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HighSchool = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ForeignLanguages = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Hobbies = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HasReportedDisability = table.Column<bool>(type: "bit", nullable: false),
                    DisabilityPercentage = table.Column<int>(type: "int", nullable: true),
                    DisabilityDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HasUnreportedHealthIssue = table.Column<bool>(type: "bit", nullable: false),
                    UnreportedHealthIssueDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HasChronicCondition = table.Column<bool>(type: "bit", nullable: false),
                    ChronicConditionDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsMartyrOrVeteranRelative = table.Column<bool>(type: "bit", nullable: false),
                    GrewUpInStateCare = table.Column<bool>(type: "bit", nullable: false),
                    IsNationalAthlete = table.Column<bool>(type: "bit", nullable: false),
                    IsDisasterVictim = table.Column<bool>(type: "bit", nullable: false),
                    MotherFullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MotherIsAlive = table.Column<bool>(type: "bit", nullable: false),
                    MotherDeathYear = table.Column<int>(type: "int", nullable: true),
                    MotherPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MotherEducation = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MotherEmployment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MotherOccupation = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MotherMonthlyIncome = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    FatherFullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FatherIsAlive = table.Column<bool>(type: "bit", nullable: false),
                    FatherDeathYear = table.Column<int>(type: "int", nullable: true),
                    FatherPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FatherEducation = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FatherEmployment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FatherOccupation = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FatherMonthlyIncome = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    ParentsRelationship = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FamilyProvinceCode = table.Column<int>(type: "int", nullable: true),
                    FamilyAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HouseholdSize = table.Column<int>(type: "int", nullable: false),
                    HouseholdMonthlyIncome = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    FamilyHome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RealEstateCount = table.Column<int>(type: "int", nullable: false),
                    VehicleCount = table.Column<int>(type: "int", nullable: false),
                    HasDisabledOrDependentFamilyMember = table.Column<bool>(type: "bit", nullable: false),
                    DisabledOrDependentFamilyMemberDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SiblingCount = table.Column<int>(type: "int", nullable: false),
                    SiblingsInUniversity = table.Column<int>(type: "int", nullable: false),
                    SiblingsInHighSchool = table.Column<int>(type: "int", nullable: false),
                    SiblingsInPrimarySchool = table.Column<int>(type: "int", nullable: false),
                    Employment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StudentMonthlyIncome = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    OtherNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentInfoForms", x => x.StudentId);
                    table.CheckConstraint("CK_StudentInfoForms_DisabilityPercentage", "[DisabilityPercentage] IS NULL OR ([DisabilityPercentage] BETWEEN 1 AND 100)");
                    table.CheckConstraint("CK_StudentInfoForms_HouseholdSize", "[HouseholdSize] >= 1");
                    table.ForeignKey(
                        name: "FK_StudentInfoForms_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentInfoForms_BirthProvinceCode",
                table: "StudentInfoForms",
                column: "BirthProvinceCode");

            migrationBuilder.CreateIndex(
                name: "IX_StudentInfoForms_FamilyProvinceCode",
                table: "StudentInfoForms",
                column: "FamilyProvinceCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentInfoForms");
        }
    }
}

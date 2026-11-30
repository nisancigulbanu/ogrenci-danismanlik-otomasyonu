using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScholarshipScoringSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScholarshipScoringSettings",
                columns: table => new
                {
                    DepartmentId = table.Column<int>(type: "int", nullable: false),
                    NetMinimumWage = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    NeedThreshold = table.Column<int>(type: "int", nullable: false),
                    PriorityBonus = table.Column<int>(type: "int", nullable: false),
                    IncomeBand1Percent = table.Column<int>(type: "int", nullable: false),
                    IncomeBand1Points = table.Column<int>(type: "int", nullable: false),
                    IncomeBand2Percent = table.Column<int>(type: "int", nullable: false),
                    IncomeBand2Points = table.Column<int>(type: "int", nullable: false),
                    IncomeBand3Percent = table.Column<int>(type: "int", nullable: false),
                    IncomeBand3Points = table.Column<int>(type: "int", nullable: false),
                    IncomeBand4Percent = table.Column<int>(type: "int", nullable: false),
                    IncomeBand4Points = table.Column<int>(type: "int", nullable: false),
                    IncomeAbovePoints = table.Column<int>(type: "int", nullable: false),
                    IncomeMax = table.Column<int>(type: "int", nullable: false),
                    BothParentsDeceasedPoints = table.Column<int>(type: "int", nullable: false),
                    OneParentDeceasedPoints = table.Column<int>(type: "int", nullable: false),
                    ParentsSeparatedPoints = table.Column<int>(type: "int", nullable: false),
                    DisabledFamilyMemberPoints = table.Column<int>(type: "int", nullable: false),
                    FamilyMax = table.Column<int>(type: "int", nullable: false),
                    FamilyRentPoints = table.Column<int>(type: "int", nullable: false),
                    PrivateHousingPoints = table.Column<int>(type: "int", nullable: false),
                    KykDormitoryPoints = table.Column<int>(type: "int", nullable: false),
                    WithFamilyPoints = table.Column<int>(type: "int", nullable: false),
                    HousingMax = table.Column<int>(type: "int", nullable: false),
                    UniversitySiblingPoints = table.Column<int>(type: "int", nullable: false),
                    UniversitySiblingMax = table.Column<int>(type: "int", nullable: false),
                    SchoolSiblingPoints = table.Column<int>(type: "int", nullable: false),
                    SchoolSiblingMax = table.Column<int>(type: "int", nullable: false),
                    SiblingsMax = table.Column<int>(type: "int", nullable: false),
                    NoIncomePoints = table.Column<int>(type: "int", nullable: false),
                    LoanOnlyPoints = table.Column<int>(type: "int", nullable: false),
                    PartTimePoints = table.Column<int>(type: "int", nullable: false),
                    GrantPoints = table.Column<int>(type: "int", nullable: false),
                    FullTimePoints = table.Column<int>(type: "int", nullable: false),
                    IncomeStatusMax = table.Column<int>(type: "int", nullable: false),
                    GpaHighMin = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    GpaHighPoints = table.Column<int>(type: "int", nullable: false),
                    GpaMidMin = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    GpaMidPoints = table.Column<int>(type: "int", nullable: false),
                    GpaLowMin = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    GpaLowPoints = table.Column<int>(type: "int", nullable: false),
                    GpaMax = table.Column<int>(type: "int", nullable: false),
                    RealEstateWarningCount = table.Column<int>(type: "int", nullable: false),
                    VehicleWarningCount = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScholarshipScoringSettings", x => x.DepartmentId);
                    table.CheckConstraint("CK_ScholarshipScoringSettings_IncomeBands", "[IncomeBand1Percent] > 0 AND [IncomeBand1Percent] < [IncomeBand2Percent] AND [IncomeBand2Percent] < [IncomeBand3Percent] AND [IncomeBand3Percent] < [IncomeBand4Percent]");
                    table.CheckConstraint("CK_ScholarshipScoringSettings_Threshold", "[NeedThreshold] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ScholarshipScoringSettings_Wage", "[NetMinimumWage] IS NULL OR [NetMinimumWage] > 0");
                    table.ForeignKey(
                        name: "FK_ScholarshipScoringSettings_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScholarshipScoringSettings");
        }
    }
}

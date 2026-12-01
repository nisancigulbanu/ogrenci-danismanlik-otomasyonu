using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCourseData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 5.9 Kapsam dışı temizliği: ders listesi, ders notları, devamsızlık ve müfredat kaldırılır.
            // Silinmeden önce korunması gereken veri yeni yerine kopyalanır (sıra önemlidir).

            // 1) Bu dönem kayıtlı AKTS: artık OBİS toplam olarak verir. İlk senkronizasyona kadar boş kalmasın diye
            //    güncel dönemin (başlangıcı bugünden önce olan en son dönem; TermCalendar ile aynı kural) ders kayıtlarından doldurulur.
            migrationBuilder.AddColumn<int>(
                name: "CurrentTermEcts",
                table: "Students",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE s SET CurrentTermEcts = x.Ects
                FROM Students s
                JOIN (
                    SELECT e.StudentId, SUM(c.Ects) AS Ects
                    FROM StudentCourseEnrollments e
                    JOIN Courses c ON c.Id = e.CourseId
                    WHERE e.TermId = (SELECT TOP 1 t.Id FROM Terms t
                                      WHERE t.StartDate <= CAST(SYSDATETIME() AS date) ORDER BY t.StartDate DESC)
                    GROUP BY e.StudentId
                ) x ON x.StudentId = s.Id;
                """);

            // 2) Bölüm ayarları: GANO eşiği eski uyarı ayarlarından, mezuniyet AKTS'si bölümün müfredatından
            //    (birden fazlaysa en son güncellenen; müfredat yoksa 240) taşınır.
            migrationBuilder.CreateTable(
                name: "DepartmentSettings",
                columns: table => new
                {
                    DepartmentId = table.Column<int>(type: "int", nullable: false),
                    GpaThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    GraduationEcts = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartmentSettings", x => x.DepartmentId);
                    table.CheckConstraint("CK_DepartmentSettings_Gpa", "[GpaThreshold] > 0 AND [GpaThreshold] <= 4.00");
                    table.CheckConstraint("CK_DepartmentSettings_GraduationEcts", "[GraduationEcts] BETWEEN 1 AND 400");
                    table.ForeignKey(
                        name: "FK_DepartmentSettings_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                WITH LatestCurriculum AS (
                    SELECT DepartmentId, GraduationEcts, UpdatedAt,
                           ROW_NUMBER() OVER (PARTITION BY DepartmentId ORDER BY UpdatedAt DESC, Id DESC) AS Rn
                    FROM Curricula
                )
                INSERT INTO DepartmentSettings (DepartmentId, GpaThreshold, GraduationEcts, UpdatedAt)
                SELECT d.Id,
                       COALESCE(a.GpaThreshold, 2.00),
                       COALESCE(c.GraduationEcts, 240),
                       CASE WHEN a.UpdatedAt IS NULL THEN c.UpdatedAt
                            WHEN c.UpdatedAt IS NULL OR a.UpdatedAt >= c.UpdatedAt THEN a.UpdatedAt
                            ELSE c.UpdatedAt END
                FROM Departments d
                LEFT JOIN DepartmentAlertSettings a ON a.DepartmentId = d.Id
                LEFT JOIN LatestCurriculum c ON c.DepartmentId = d.Id AND c.Rn = 1
                WHERE a.DepartmentId IS NOT NULL OR c.DepartmentId IS NOT NULL;
                """);

            // 3) Kaldırılan uyarı türleri (AbsenceNearLimit, CourseRepeat, MissingMandatoryCourses; metin olarak tutulur)
            //    silinir. Bağlı görüşme notları silinmez: bağ uyarı tarafındadır (Alerts.DiscussedInMeetingNoteId).
            migrationBuilder.Sql("DELETE FROM Alerts WHERE Type <> 'LowGpa';");

            migrationBuilder.DropForeignKey(
                name: "FK_Alerts_Courses_CourseId",
                table: "Alerts");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_CourseId",
                table: "Alerts");

            migrationBuilder.DropIndex(
                name: "UX_Alerts_Key",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "Alerts");

            migrationBuilder.CreateIndex(
                name: "UX_Alerts_Key",
                table: "Alerts",
                columns: new[] { "StudentId", "Type", "TermId" },
                unique: true);

            // 4) Artık kullanılmayan tablolar (bağımlılık sırasıyla)
            migrationBuilder.DropTable(
                name: "DepartmentAlertSettings");

            migrationBuilder.DropTable(
                name: "CurriculumCourses");

            migrationBuilder.DropTable(
                name: "StudentCourseEnrollments");

            migrationBuilder.DropTable(
                name: "Curricula");

            migrationBuilder.DropTable(
                name: "Courses");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Alerts_Key",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "CurrentTermEcts",
                table: "Students");

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "Alerts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Courses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Credit = table.Column<int>(type: "int", nullable: false),
                    Ects = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Courses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Curricula",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DepartmentId = table.Column<int>(type: "int", nullable: false),
                    GraduationEcts = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Curricula", x => x.Id);
                    table.CheckConstraint("CK_Curricula_GraduationEcts", "[GraduationEcts] BETWEEN 1 AND 400");
                    table.ForeignKey(
                        name: "FK_Curricula_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DepartmentAlertSettings",
                columns: table => new
                {
                    DepartmentId = table.Column<int>(type: "int", nullable: false),
                    AbsenceMarginWeeks = table.Column<int>(type: "int", nullable: false),
                    GpaThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    MissingCourseThreshold = table.Column<int>(type: "int", nullable: false),
                    RepeatAttemptThreshold = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartmentAlertSettings", x => x.DepartmentId);
                    table.CheckConstraint("CK_DepartmentAlertSettings_AbsenceMargin", "[AbsenceMarginWeeks] BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_DepartmentAlertSettings_Gpa", "[GpaThreshold] > 0 AND [GpaThreshold] <= 4.00");
                    table.CheckConstraint("CK_DepartmentAlertSettings_MissingCourses", "[MissingCourseThreshold] BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_DepartmentAlertSettings_Repeat", "[RepeatAttemptThreshold] BETWEEN 2 AND 10");
                    table.ForeignKey(
                        name: "FK_DepartmentAlertSettings_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentCourseEnrollments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    TermId = table.Column<int>(type: "int", nullable: false),
                    AbsenceCount = table.Column<int>(type: "int", nullable: true),
                    AbsenceLimit = table.Column<int>(type: "int", nullable: true),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    LetterGrade = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentCourseEnrollments", x => x.Id);
                    table.CheckConstraint("CK_Enrollments_Absence", "[AbsenceCount] IS NULL OR [AbsenceCount] >= 0");
                    table.CheckConstraint("CK_Enrollments_AttemptNumber", "[AttemptNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_StudentCourseEnrollments_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentCourseEnrollments_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentCourseEnrollments_Terms_TermId",
                        column: x => x.TermId,
                        principalTable: "Terms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumCourses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    CurriculumId = table.Column<int>(type: "int", nullable: false),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    Semester = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumCourses", x => x.Id);
                    table.CheckConstraint("CK_CurriculumCourses_Semester", "[Semester] BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_CurriculumCourses_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumCourses_Curricula_CurriculumId",
                        column: x => x.CurriculumId,
                        principalTable: "Curricula",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_CourseId",
                table: "Alerts",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "UX_Alerts_Key",
                table: "Alerts",
                columns: new[] { "StudentId", "Type", "TermId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Code",
                table: "Courses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Curricula_DepartmentId",
                table: "Curricula",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumCourses_CourseId",
                table: "CurriculumCourses",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumCourses_CurriculumId_CourseId",
                table: "CurriculumCourses",
                columns: new[] { "CurriculumId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseEnrollments_CourseId",
                table: "StudentCourseEnrollments",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseEnrollments_StudentId_CourseId_TermId",
                table: "StudentCourseEnrollments",
                columns: new[] { "StudentId", "CourseId", "TermId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseEnrollments_TermId",
                table: "StudentCourseEnrollments",
                column: "TermId");

            migrationBuilder.AddForeignKey(
                name: "FK_Alerts_Courses_CourseId",
                table: "Alerts",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Geri alma şemayı kurar; ders, not ve müfredat verisi geri gelmez (bir sonraki senkronizasyonda
            // dersler eski uçlar olmadığı için de dolmaz). GANO eşiği eski ayar tablosuna geri kopyalanır.
            migrationBuilder.Sql("""
                INSERT INTO DepartmentAlertSettings
                    (DepartmentId, GpaThreshold, AbsenceMarginWeeks, RepeatAttemptThreshold, MissingCourseThreshold, UpdatedAt)
                SELECT DepartmentId, GpaThreshold, 1, 3, 1, UpdatedAt FROM DepartmentSettings;
                """);

            migrationBuilder.DropTable(
                name: "DepartmentSettings");
        }
    }
}

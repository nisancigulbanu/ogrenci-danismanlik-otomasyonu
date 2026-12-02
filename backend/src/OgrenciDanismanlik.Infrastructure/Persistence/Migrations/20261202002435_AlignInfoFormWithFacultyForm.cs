using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// 6.1: Bilgi formu fakültenin basılı formuyla (TF-ÖİŞL-13) aynı hâle getirilir (kullanıcı onaylı).
    /// EF'in otomatik tahmini yanlış sütunları birbirine bağladığı için elle yazıldı:
    /// - Eklenen: TC kimlik no, uyruk, "Diğer" barınma açıklaması, aile telefonu, anne/baba sosyal güvence ve iş yeri,
    ///   ailede engelli birey (anne/baba/kardeş), ailenin sahip oldukları (yazlık, dükkân, kira getiren ev, araba),
    ///   üniversitede kent içi kardeş.
    /// - Taşınan: üniversitedeki kardeş sayısı → kent dışı; "ailede engelli/bakıma muhtaç birey" → "ailede engelli birey"
    ///   (kardeş işaretlenir, açıklaması korunur); "Diğer" barınmada açık adres → "Diğer" açıklaması.
    /// - Silinen (verisiyle): cinsiyet, medeni hâl, açık adres, yabancı dil, hobiler, anne/baba çalışma durumu, diğer notlar.
    /// Down eski sütunları geri açar ama silinen veriyi geri getiremez.
    /// </summary>
    public partial class AlignInfoFormWithFacultyForm : Migration
    {
        private const string Table = "StudentInfoForms";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---- Yeniden adlandırma (veri korunur) ----
            migrationBuilder.RenameColumn(name: "SiblingsInUniversity", table: Table, newName: "SiblingsInUniversityOutOfCity");
            migrationBuilder.RenameColumn(name: "HasDisabledOrDependentFamilyMember", table: Table, newName: "HasDisabledFamilyMember");
            migrationBuilder.RenameColumn(name: "DisabledOrDependentFamilyMemberDescription", table: Table, newName: "DisabledSiblingDescription");

            // ---- Yeni sütunlar ----
            migrationBuilder.AddColumn<string>(name: "NationalId", table: Table, type: "nchar(11)", fixedLength: true, maxLength: 11, nullable: true);
            migrationBuilder.AddColumn<string>(name: "Nationality", table: Table, type: "nvarchar(50)", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<string>(name: "HousingOtherDescription", table: Table, type: "nvarchar(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "FamilyPhone", table: Table, type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "MotherHasSocialSecurity", table: Table, type: "bit", nullable: true);
            migrationBuilder.AddColumn<string>(name: "MotherWorkplace", table: Table, type: "nvarchar(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "FatherHasSocialSecurity", table: Table, type: "bit", nullable: true);
            migrationBuilder.AddColumn<string>(name: "FatherWorkplace", table: Table, type: "nvarchar(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "DisabledFamilyMemberIsMother", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "DisabledFamilyMemberIsFather", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "DisabledFamilyMemberIsSibling", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "OwnsSummerHouse", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "OwnsShop", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "OwnsRentalHouse", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "OwnsCar", table: Table, type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<int>(name: "SiblingsInUniversityInCity", table: Table, type: "int", nullable: false, defaultValue: 0);

            // ---- Veri taşıma ----
            // Eski soru anne/baba/kardeş ayrımı yapmıyordu; açıklaması olan tek satır "KARDEŞ:" olduğu için kardeş işaretlenir
            migrationBuilder.Sql("UPDATE [StudentInfoForms] SET [DisabledFamilyMemberIsSibling] = 1 WHERE [HasDisabledFamilyMember] = 1;");
            migrationBuilder.Sql(
                "UPDATE [StudentInfoForms] SET [HousingOtherDescription] = LEFT(LTRIM(RTRIM([CurrentAddress])), 200) " +
                "WHERE [Housing] = 'Other' AND [CurrentAddress] IS NOT NULL;");

            // ---- Silinen sütunlar (fakülte formunda ve burs puanlamasında yok) ----
            migrationBuilder.DropColumn(name: "Gender", table: Table);
            migrationBuilder.DropColumn(name: "MaritalStatus", table: Table);
            migrationBuilder.DropColumn(name: "CurrentAddress", table: Table);
            migrationBuilder.DropColumn(name: "ForeignLanguages", table: Table);
            migrationBuilder.DropColumn(name: "Hobbies", table: Table);
            migrationBuilder.DropColumn(name: "MotherEmployment", table: Table);
            migrationBuilder.DropColumn(name: "FatherEmployment", table: Table);
            migrationBuilder.DropColumn(name: "OtherNotes", table: Table);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "Gender", table: Table, type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "MaritalStatus", table: Table, type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CurrentAddress", table: Table, type: "nvarchar(500)", maxLength: 500, nullable: true);
            migrationBuilder.AddColumn<string>(name: "ForeignLanguages", table: Table, type: "nvarchar(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "Hobbies", table: Table, type: "nvarchar(500)", maxLength: 500, nullable: true);
            migrationBuilder.AddColumn<string>(name: "MotherEmployment", table: Table, type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "FatherEmployment", table: Table, type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "OtherNotes", table: Table, type: "nvarchar(1000)", maxLength: 1000, nullable: true);

            migrationBuilder.Sql("UPDATE [StudentInfoForms] SET [CurrentAddress] = [HousingOtherDescription] WHERE [HousingOtherDescription] IS NOT NULL;");
            // Eski toplam kardeş sütununa kent içi + kent dışı yazılır
            migrationBuilder.Sql("UPDATE [StudentInfoForms] SET [SiblingsInUniversityOutOfCity] = [SiblingsInUniversityOutOfCity] + [SiblingsInUniversityInCity];");

            migrationBuilder.DropColumn(name: "NationalId", table: Table);
            migrationBuilder.DropColumn(name: "Nationality", table: Table);
            migrationBuilder.DropColumn(name: "HousingOtherDescription", table: Table);
            migrationBuilder.DropColumn(name: "FamilyPhone", table: Table);
            migrationBuilder.DropColumn(name: "MotherHasSocialSecurity", table: Table);
            migrationBuilder.DropColumn(name: "MotherWorkplace", table: Table);
            migrationBuilder.DropColumn(name: "FatherHasSocialSecurity", table: Table);
            migrationBuilder.DropColumn(name: "FatherWorkplace", table: Table);
            migrationBuilder.DropColumn(name: "DisabledFamilyMemberIsMother", table: Table);
            migrationBuilder.DropColumn(name: "DisabledFamilyMemberIsFather", table: Table);
            migrationBuilder.DropColumn(name: "DisabledFamilyMemberIsSibling", table: Table);
            migrationBuilder.DropColumn(name: "OwnsSummerHouse", table: Table);
            migrationBuilder.DropColumn(name: "OwnsShop", table: Table);
            migrationBuilder.DropColumn(name: "OwnsRentalHouse", table: Table);
            migrationBuilder.DropColumn(name: "OwnsCar", table: Table);
            migrationBuilder.DropColumn(name: "SiblingsInUniversityInCity", table: Table);

            migrationBuilder.RenameColumn(name: "SiblingsInUniversityOutOfCity", table: Table, newName: "SiblingsInUniversity");
            migrationBuilder.RenameColumn(name: "HasDisabledFamilyMember", table: Table, newName: "HasDisabledOrDependentFamilyMember");
            migrationBuilder.RenameColumn(name: "DisabledSiblingDescription", table: Table, newName: "DisabledOrDependentFamilyMemberDescription");
        }
    }
}

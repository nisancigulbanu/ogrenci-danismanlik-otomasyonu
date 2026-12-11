using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailAddressSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 8.8: "kişisel mi" (evet/hayır) yerine adresin kaynağı (okul / kişisel / elle). Önce yeni sütun eklenir,
            // mevcut kayıtlar dönüştürülür, sonra eski sütun silinir (veri kaybı olmaz).
            migrationBuilder.AddColumn<string>(
                name: "AddressSource",
                table: "EmailMessages",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "School");

            migrationBuilder.Sql("UPDATE EmailMessages SET AddressSource = 'Personal' WHERE IsPersonalAddress = 1");

            migrationBuilder.DropColumn(
                name: "IsPersonalAddress",
                table: "EmailMessages");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPersonalAddress",
                table: "EmailMessages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Elle girilen adres geri dönüşte "okul" sayılır (eski şemada karşılığı yok)
            migrationBuilder.Sql("UPDATE EmailMessages SET IsPersonalAddress = 1 WHERE AddressSource = 'Personal'");

            migrationBuilder.DropColumn(
                name: "AddressSource",
                table: "EmailMessages");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OgrenciDanismanlik.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveStoredPasswords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<string>(
                name: "ActiveRole",
                table: "RefreshTokens",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            // Uygulama artık şifre saklamaz (doğrulama OBİS'te): eski şifre özetleri silinir. Hesap satırları kalır
            // (KVKK onayı ve işlem kaydı bağlantıları korunur). Eski oturumlar kapatılır; herkes kurumsal e-postayla yeniden girer.
            migrationBuilder.Sql("UPDATE AspNetUsers SET PasswordHash = NULL, SecurityStamp = NEWID(), AccessFailedCount = 0, LockoutEnd = NULL;");
            migrationBuilder.Sql("UPDATE RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE RevokedAt IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActiveRole",
                table: "RefreshTokens");

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class ObisConnectionSettingsConfiguration : IEntityTypeConfiguration<ObisConnectionSettings>
{
    public void Configure(EntityTypeBuilder<ObisConnectionSettings> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.BaseUrl).HasMaxLength(ObisConnectionRules.MaxBaseUrlLength).IsRequired();
        builder.Property(s => s.ApiKeyProtected).HasMaxLength(2000);
        builder.Property(s => s.DepartmentCodes).HasMaxLength(200).IsRequired();
        builder.Property(s => s.UpdatedByName).HasMaxLength(200).IsRequired();

        // Tek satır: uygulama atlansa bile ikinci bir bağlantı ayarı eklenemesin
        builder.ToTable(t => t.HasCheckConstraint("CK_ObisConnectionSettings_Single", FormattableString.Invariant($"[Id] = {ObisConnectionSettings.SingletonId}")));
    }
}

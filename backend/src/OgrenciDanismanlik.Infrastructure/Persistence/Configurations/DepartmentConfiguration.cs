using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.Property(d => d.Code).HasMaxLength(20);
        builder.Property(d => d.Name).HasMaxLength(150);
        builder.Property(d => d.FacultyName).HasMaxLength(150);

        builder.HasIndex(d => d.Code).IsUnique();

        // Bölüm başkanı (senkronizasyon yazar). Danışmanlar silinmez, pasife alınır; bu yüzden silmede bir şey yapılmaz.
        builder.HasOne(d => d.HeadAdvisor)
            .WithMany()
            .HasForeignKey(d => d.HeadAdvisorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

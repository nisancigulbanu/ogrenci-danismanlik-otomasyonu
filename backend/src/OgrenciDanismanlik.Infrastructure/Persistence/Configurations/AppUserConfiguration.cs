using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.DisplayName).HasMaxLength(200);
        builder.Property(u => u.KvkkConsentVersion).HasMaxLength(20);

        // Bir öğrenci / danışman kaydına en fazla bir hesap bağlanır
        builder.HasIndex(u => u.StudentId).IsUnique().HasFilter("[StudentId] IS NOT NULL");
        builder.HasIndex(u => u.AdvisorId).IsUnique().HasFilter("[AdvisorId] IS NOT NULL");

        builder.HasOne(u => u.Student).WithMany().HasForeignKey(u => u.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Advisor).WithMany().HasForeignKey(u => u.AdvisorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Department).WithMany().HasForeignKey(u => u.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}

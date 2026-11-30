using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentPhotoConfiguration : IEntityTypeConfiguration<StudentPhoto>
{
    public void Configure(EntityTypeBuilder<StudentPhoto> builder)
    {
        builder.HasKey(p => p.StudentId);
        builder.HasOne(p => p.Student)
            .WithOne()
            .HasForeignKey<StudentPhoto>(p => p.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.StoredName).HasMaxLength(100);
        builder.Property(p => p.ContentType).HasMaxLength(50);
        builder.HasIndex(p => p.StoredName).IsUnique();
    }
}

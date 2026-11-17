using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AdvisorAssignmentConfiguration : IEntityTypeConfiguration<AdvisorAssignment>
{
    public void Configure(EntityTypeBuilder<AdvisorAssignment> builder)
    {
        builder.Property(a => a.Note).HasMaxLength(500);
        builder.Ignore(a => a.IsActive);

        // Bir öğrencinin aynı anda yalnızca bir aktif (EndDate boş) ataması olabilir.
        // Uygulamadaki kontrol atlansa bile veritabanı bu kuralı korur.
        builder.HasIndex(a => a.StudentId)
            .IsUnique()
            .HasFilter("[EndDate] IS NULL")
            .HasDatabaseName("UX_AdvisorAssignments_ActivePerStudent");

        // Danışmanın aktif öğrencilerini hızlı listelemek için
        builder.HasIndex(a => new { a.AdvisorId, a.EndDate });

        builder.HasOne(a => a.Student)
            .WithMany(s => s.AdvisorAssignments)
            .HasForeignKey(a => a.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Advisor)
            .WithMany(adv => adv.Assignments)
            .HasForeignKey(a => a.AdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_AdvisorAssignments_Dates", "[EndDate] IS NULL OR [EndDate] >= [StartDate]"));
    }
}

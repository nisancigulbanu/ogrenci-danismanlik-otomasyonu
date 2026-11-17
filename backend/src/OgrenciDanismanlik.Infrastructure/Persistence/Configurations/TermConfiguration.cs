using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class TermConfiguration : IEntityTypeConfiguration<Term>
{
    public void Configure(EntityTypeBuilder<Term> builder)
    {
        builder.Property(t => t.AcademicYear).HasMaxLength(9);

        builder.HasIndex(t => new { t.AcademicYear, t.Season }).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint("CK_Terms_Dates", "[EndDate] > [StartDate]"));
    }
}

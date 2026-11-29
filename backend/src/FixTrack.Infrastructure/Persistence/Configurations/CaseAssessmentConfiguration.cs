using FixTrack.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FixTrack.Infrastructure.Persistence.Configurations;

public sealed class CaseAssessmentConfiguration : IEntityTypeConfiguration<CaseAssessment>
{
    public void Configure(EntityTypeBuilder<CaseAssessment> builder)
    {
        builder.ToTable("case_assessments");
        builder.HasKey(a => a.CaseId);
        builder.Property(a => a.Diagnosis).HasMaxLength(1000);
        builder.Property(a => a.RepairNotes).HasMaxLength(2000);
        builder.Property(a => a.Explanation).HasMaxLength(1000);
        builder.Property(a => a.EstimatedCost).HasPrecision(10, 2);
        builder.HasOne(a => a.AssessedBy).WithMany()
            .HasForeignKey(a => a.AssessedById).OnDelete(DeleteBehavior.Restrict);
    }
}

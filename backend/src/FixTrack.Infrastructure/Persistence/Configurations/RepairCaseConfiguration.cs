using FixTrack.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FixTrack.Infrastructure.Persistence.Configurations;

public sealed class RepairCaseConfiguration : IEntityTypeConfiguration<RepairCase>
{
    public void Configure(EntityTypeBuilder<RepairCase> builder)
    {
        builder.ToTable("cases");
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.NeedsReview);

        builder.Property(c => c.TrackingCode).HasMaxLength(7);
        builder.Property(c => c.CustomerName).HasMaxLength(100);
        builder.Property(c => c.CustomerPhone).HasMaxLength(32);
        builder.Property(c => c.CustomerEmail).HasMaxLength(254);
        builder.Property(c => c.Device).HasMaxLength(100);
        builder.Property(c => c.IssueDescription).HasMaxLength(1000);

        builder.HasIndex(c => c.TrackingCode).IsUnique();
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.CreatedAt);

        builder.HasOne(c => c.AssignedTechnician).WithMany()
            .HasForeignKey(c => c.AssignedTechnicianId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(c => c.CreatedBy).WithMany()
            .HasForeignKey(c => c.CreatedById).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.StatusHistory).WithOne()
            .HasForeignKey(s => s.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Assessment).WithOne()
            .HasForeignKey<CaseAssessment>(a => a.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.AiPrediction).WithOne()
            .HasForeignKey<AiPrediction>(p => p.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Review).WithOne()
            .HasForeignKey<ManagerReview>(r => r.CaseId).OnDelete(DeleteBehavior.Cascade);
    }
}

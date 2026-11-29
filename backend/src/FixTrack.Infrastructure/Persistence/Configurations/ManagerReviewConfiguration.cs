using FixTrack.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FixTrack.Infrastructure.Persistence.Configurations;

public sealed class ManagerReviewConfiguration : IEntityTypeConfiguration<ManagerReview>
{
    public void Configure(EntityTypeBuilder<ManagerReview> builder)
    {
        builder.ToTable("manager_reviews");
        builder.HasKey(r => r.CaseId);
        builder.Property(r => r.Note).HasMaxLength(1000);
        builder.HasOne(r => r.ReviewedBy).WithMany()
            .HasForeignKey(r => r.ReviewedById).OnDelete(DeleteBehavior.Restrict);
    }
}

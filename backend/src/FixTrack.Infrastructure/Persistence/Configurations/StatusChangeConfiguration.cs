using FixTrack.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FixTrack.Infrastructure.Persistence.Configurations;

public sealed class StatusChangeConfiguration : IEntityTypeConfiguration<StatusChange>
{
    public void Configure(EntityTypeBuilder<StatusChange> builder)
    {
        builder.ToTable("status_changes");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Note).HasMaxLength(500);
        builder.HasIndex(s => new { s.CaseId, s.ChangedAt });
        builder.HasOne(s => s.ChangedBy).WithMany()
            .HasForeignKey(s => s.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}

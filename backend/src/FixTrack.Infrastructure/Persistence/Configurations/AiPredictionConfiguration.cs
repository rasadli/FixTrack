using FixTrack.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FixTrack.Infrastructure.Persistence.Configurations;

public sealed class AiPredictionConfiguration : IEntityTypeConfiguration<AiPrediction>
{
    public void Configure(EntityTypeBuilder<AiPrediction> builder)
    {
        builder.ToTable("ai_predictions");
        builder.HasKey(p => p.CaseId);
        builder.Property(p => p.CostLow).HasPrecision(10, 2);
        builder.Property(p => p.CostHigh).HasPrecision(10, 2);
        builder.Property(p => p.DaysLow).HasPrecision(6, 1);
        builder.Property(p => p.DaysHigh).HasPrecision(6, 1);
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Property(p => p.ModelVersion).HasMaxLength(50);
    }
}

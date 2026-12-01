using FixTrack.Domain.Cases;
using FixTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Persistence;

public sealed class FixTrackDbContext(DbContextOptions<FixTrackDbContext> options) : DbContext(options)
{
    public const string ConnectionStringName = "FixTrack";

    public DbSet<User> Users => Set<User>();

    public DbSet<RepairCase> Cases => Set<RepairCase>();

    public DbSet<StatusChange> StatusChanges => Set<StatusChange>();

    // Enums are stored as readable strings ("InRepair"), the same values the API sends.
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<CaseType>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<CaseStatus>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<CaseOutcome>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<DeviceCategory>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<ReviewDecision>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FixTrackDbContext).Assembly);
}

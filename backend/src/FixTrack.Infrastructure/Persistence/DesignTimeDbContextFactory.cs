using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FixTrack.Infrastructure.Persistence;

// Used only by "dotnet ef" to create migrations; the running app reads its connection string from configuration.
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<FixTrackDbContext>
{
    private const string LocalConnectionString =
        "Host=localhost;Port=55432;Database=fixtrack;Username=fixtrack;Password=fixtrack_dev";

    public FixTrackDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__FixTrack") ?? LocalConnectionString;
        var options = new DbContextOptionsBuilder<FixTrackDbContext>();
        options.UseFixTrackPostgres(connectionString);
        return new FixTrackDbContext(options.Options);
    }
}

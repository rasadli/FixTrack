using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FixTrack.Tests.Infrastructure;

// Without settings the app starts with no reachable database, which is enough for endpoints that never touch it.
public sealed class FixTrackApiFactory : WebApplicationFactory<Program>
{
    public const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2";

    public string ConnectionString { get; init; } = UnreachableConnectionString;

    public bool MigrateOnStartup { get; init; }

    public bool SeedDemoData { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:FixTrack"] = ConnectionString,
            ["Database:MigrateOnStartup"] = MigrateOnStartup.ToString(),
            ["Database:SeedDemoData"] = SeedDemoData.ToString()
        }));
    }
}

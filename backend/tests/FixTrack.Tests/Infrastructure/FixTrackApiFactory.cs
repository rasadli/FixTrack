using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FixTrack.Tests.Infrastructure;

// Without settings the app starts with no reachable database, which is enough for endpoints that never touch it.
public sealed class FixTrackApiFactory : WebApplicationFactory<Program>
{
    public const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2";

    public const string TestSigningKey = "fixtrack-test-signing-key-0123456789abcdef";

    public string ConnectionString { get; init; } = UnreachableConnectionString;

    public bool MigrateOnStartup { get; init; }

    public bool SeedDemoData { get; init; }

    public string JwtSigningKey { get; init; } = TestSigningKey;

    public string EnvironmentName { get; init; } = "Development";

    public Dictionary<string, string?> Settings { get; init; } = [];

    public Action<IServiceCollection>? ConfigureServices { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:FixTrack"] = ConnectionString,
            ["Database:MigrateOnStartup"] = MigrateOnStartup.ToString(),
            ["Database:SeedDemoData"] = SeedDemoData.ToString(),
            ["Jwt:SigningKey"] = JwtSigningKey,
            // Nothing listens here, so the real AI client fails fast unless a test replaces it.
            ["AiService:BaseUrl"] = "http://127.0.0.1:1"
        };
        foreach (var (key, value) in Settings)
        {
            settings[key] = value;
        }

        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings));

        if (ConfigureServices is not null)
        {
            builder.ConfigureTestServices(ConfigureServices);
        }
    }
}

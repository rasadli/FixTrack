using Npgsql;
using Testcontainers.PostgreSql;

namespace FixTrack.Tests.Infrastructure;

// One PostgreSQL container for the whole test run (needs Docker); every test gets its own empty database in it.
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string NewDatabaseConnectionString() =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"fixtrack_test_{Guid.NewGuid():N}",
            // Every test has its own database; pooled idle connections would add up past PostgreSQL's 100-connection limit.
            Pooling = false
        }.ConnectionString;

    public FixTrackApiFactory CreateFactory(bool seedDemoData = true) => new()
    {
        ConnectionString = NewDatabaseConnectionString(),
        MigrateOnStartup = true,
        SeedDemoData = seedDemoData
    };

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}

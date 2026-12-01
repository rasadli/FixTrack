using FixTrack.Application.Cases;
using FixTrack.Application.Dashboard;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Cases;
using FixTrack.Infrastructure.Persistence;
using FixTrack.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FixTrack.Api.Extensions;

public static class PersistenceExtensions
{
    public static IServiceCollection AddFixTrackPersistence(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<ICaseService, CaseService>();
        services.AddScoped<IAssessmentService, AssessmentService>();
        services.AddScoped<IDashboardService, DashboardService>();

        // The connection string is read when the context is created, so tests and Docker can override it.
        services.AddDbContext<FixTrackDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>()
                .GetConnectionString(FixTrackDbContext.ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"Connection string '{FixTrackDbContext.ConnectionStringName}' is not configured (ConnectionStrings__FixTrack).");
            }

            options.UseFixTrackPostgres(connectionString);
        });

        return services;
    }

    // Database:MigrateOnStartup applies pending migrations; Database:SeedDemoData adds demo users and cases to an empty database.
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        var settings = app.Configuration.GetSection("Database");
        if (!settings.GetValue<bool>("MigrateOnStartup"))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FixTrackDbContext>().Database.MigrateAsync();

        if (settings.GetValue<bool>("SeedDemoData") &&
            await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync())
        {
            app.Logger.LogInformation("Seeded demo users and cases.");
        }
    }
}

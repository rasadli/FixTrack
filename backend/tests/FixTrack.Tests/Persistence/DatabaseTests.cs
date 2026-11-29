using FixTrack.Domain.Cases;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Persistence;
using FixTrack.Infrastructure.Persistence.Seeding;
using FixTrack.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FixTrack.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class DatabaseTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Startup_MigratesAndSeedsTheFourStaffAccounts()
    {
        await using var factory = postgres.CreateFactory();
        using var scope = factory.Services.CreateScope();
        var db = Db(scope);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var users = await db.Users.OrderBy(u => u.Email).ToListAsync();

        Assert.Equal(
            ["frontdesk@fixtrack.local", "manager@fixtrack.local", "tech1@fixtrack.local", "tech2@fixtrack.local"],
            users.Select(u => u.Email));
        Assert.Equal(
            [UserRole.FrontDesk, UserRole.Manager, UserRole.Technician, UserRole.Technician],
            users.Select(u => u.Role));
        Assert.All(users, user =>
        {
            Assert.NotEqual(DatabaseSeeder.DevelopmentPassword, user.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                hasher.VerifyHashedPassword(user, user.PasswordHash, DatabaseSeeder.DevelopmentPassword));
        });
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task Seed_CoversEveryDashboardState()
    {
        await using var factory = postgres.CreateFactory();
        using var scope = factory.Services.CreateScope();
        var cases = await LoadCases(Db(scope));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.Equal(7, cases.Count);
        Assert.Equal(["FT-2H6P"], cases.Where(c => c.IsOverdue(today)).Select(c => c.TrackingCode));
        Assert.Equal(["FT-9W4C"], cases.Where(c => c.NeedsReview).Select(c => c.TrackingCode));
        Assert.Equal([FlagReasons.CostAboveRange], cases.Single(c => c.TrackingCode == "FT-9W4C").Assessment!.FlagReasons);
        Assert.Equal(ReviewDecision.Approved, cases.Single(c => c.TrackingCode == "FT-6R3N").Review!.Decision);
        Assert.Null(cases.Single(c => c.TrackingCode == "FT-7Q2M").AssignedTechnicianId);

        var closed = cases.Single(c => c.Status == CaseStatus.Closed);
        Assert.Equal(CaseOutcome.Repaired, closed.Outcome);
        Assert.NotNull(closed.ClosedAt);

        Assert.All(cases, c =>
        {
            var history = c.StatusHistory.OrderBy(s => s.ChangedAt).ToList();
            Assert.Equal(CaseStatus.Received, history[0].Status);
            Assert.Equal(c.Status, history[^1].Status);
        });
    }

    [Fact]
    public async Task Seed_RunsOnlyOnAnEmptyDatabase()
    {
        await using var factory = postgres.CreateFactory();
        using var scope = factory.Services.CreateScope();

        var seededAgain = await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();

        Assert.False(seededAgain);
        Assert.Equal(4, await Db(scope).Users.CountAsync());
        Assert.Equal(7, await Db(scope).Cases.CountAsync());
    }

    [Fact]
    public async Task Seed_IsSkippedWhenDisabled()
    {
        await using var factory = postgres.CreateFactory(seedDemoData: false);
        using var scope = factory.Services.CreateScope();

        Assert.Equal(0, await Db(scope).Users.CountAsync());
    }

    [Fact]
    public async Task Enums_AreStoredAsText()
    {
        await using var factory = postgres.CreateFactory();
        using var scope = factory.Services.CreateScope();

        var status = await Db(scope).Database
            .SqlQuery<string>($"SELECT status AS \"Value\" FROM cases WHERE tracking_code = 'FT-2H6P'")
            .SingleAsync();

        Assert.Equal("InRepair", status);
    }

    [Fact]
    public async Task EmailAndTrackingCode_AreUnique()
    {
        await using var factory = postgres.CreateFactory();

        using (var scope = factory.Services.CreateScope())
        {
            var db = Db(scope);
            db.Users.Add(new User { Id = Guid.NewGuid(), Name = "Copy", Email = "tech1@fixtrack.local", Role = UserRole.Technician });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = Db(scope);
            var creator = await db.Users.FirstAsync();
            db.Cases.Add(new RepairCase
            {
                Id = Guid.NewGuid(),
                TrackingCode = "FT-84A2",
                CaseType = CaseType.Repair,
                Status = CaseStatus.Received,
                CustomerName = "Duplicate Code",
                CustomerPhone = "+994500000000",
                DeviceCategory = DeviceCategory.Other,
                Device = "Device",
                IssueDescription = "Duplicate tracking code.",
                CreatedById = creator.Id
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task DeletingACase_RemovesItsHistoryAssessmentPredictionAndReview()
    {
        await using var factory = postgres.CreateFactory();

        using (var scope = factory.Services.CreateScope())
        {
            var db = Db(scope);
            await db.Cases.Where(c => c.TrackingCode == "FT-6R3N").ExecuteDeleteAsync();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = Db(scope);
            Assert.Equal(6, await db.Cases.CountAsync());
            Assert.Equal(1, await db.Set<CaseAssessment>().CountAsync(a => a.Flagged));
            Assert.Equal(0, await db.Set<ManagerReview>().CountAsync());
            Assert.Equal(await db.Cases.CountAsync(c => c.AiPrediction != null), await db.Set<AiPrediction>().CountAsync());
            Assert.Equal(0, await db.StatusChanges.CountAsync(s => !db.Cases.Any(c => c.Id == s.CaseId)));
        }
    }

    private static FixTrackDbContext Db(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<FixTrackDbContext>();

    private static Task<List<RepairCase>> LoadCases(FixTrackDbContext db) => db.Cases
        .Include(c => c.StatusHistory)
        .Include(c => c.Assessment)
        .Include(c => c.AiPrediction)
        .Include(c => c.Review)
        .AsSplitQuery()
        .ToListAsync();
}

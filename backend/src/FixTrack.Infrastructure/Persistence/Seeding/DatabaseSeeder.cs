using FixTrack.Domain.Cases;
using FixTrack.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Persistence.Seeding;

// Development and demo data: four staff accounts and seven cases that cover every dashboard state
// (new, in progress, overdue, flagged and waiting for review, flagged and approved, closed).
public sealed class DatabaseSeeder(FixTrackDbContext db, IPasswordHasher<User> passwordHasher, TimeProvider timeProvider)
{
    public const string DevelopmentPassword = "FixTrack123!";
    public const string ModelVersion = "gbr-q-1";

    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        var frontDesk = CreateUser("Nigar Hasanova", "frontdesk@fixtrack.local", UserRole.FrontDesk, now);
        var tech1 = CreateUser("Tural Mammadli", "tech1@fixtrack.local", UserRole.Technician, now);
        var tech2 = CreateUser("Elvin Guliyev", "tech2@fixtrack.local", UserRole.Technician, now);
        var manager = CreateUser("Sevinj Karimova", "manager@fixtrack.local", UserRole.Manager, now);

        db.Users.AddRange(frontDesk, tech1, tech2, manager);
        db.Cases.AddRange(DemoCases(now, frontDesk, tech1, tech2, manager));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private User CreateUser(string name, string email, UserRole role, DateTimeOffset now)
    {
        var user = new User { Id = Guid.CreateVersion7(now), Name = name, Email = email, Role = role, CreatedAt = now };
        user.PasswordHash = passwordHasher.HashPassword(user, DevelopmentPassword);
        return user;
    }

    private static IEnumerable<RepairCase> DemoCases(DateTimeOffset now, User frontDesk, User tech1, User tech2, User manager)
    {
        var laptop = NewCase("FT-84A2", CaseType.Repair, DeviceCategory.Laptop, "Lenovo ThinkPad T14",
            "Aylin Mammadova", "+994501234567", "aylin@example.com",
            "Does not power on after a liquid spill on the keyboard.", frontDesk, now.AddDays(-1), tech1);
        MoveTo(laptop, CaseStatus.Diagnosing, tech1, now.AddHours(-20));
        yield return laptop;

        var warranty = NewCase("FT-3K9D", CaseType.Warranty, DeviceCategory.Smartphone, "Samsung Galaxy S24",
            "Murad Huseynov", "+994552345678", null,
            "Touchscreen stops responding intermittently; device is under warranty.", frontDesk, now.AddDays(-3), tech1);
        MoveTo(warranty, CaseStatus.Diagnosing, tech1, now.AddDays(-3).AddHours(2));
        Assess(warranty, tech1, now.AddDays(-2), "Faulty digitizer connector.", "Replace the digitizer under warranty.",
            ["digitizer"], partsAvailable: true, cost: 20, days: 3, ai: (10, 45, 2, 5));
        MoveTo(warranty, CaseStatus.InRepair, tech1, now.AddDays(-2).AddHours(1));
        yield return warranty;

        yield return NewCase("FT-7Q2M", CaseType.Return, DeviceCategory.Headphones, "Sony WH-1000XM5",
            "Leyla Aliyeva", "+994703456789", "leyla@example.com",
            "Left earcup has no sound; customer requests a return.", frontDesk, now.AddHours(-2), technician: null);

        var closed = NewCase("FT-5T8X", CaseType.Repair, DeviceCategory.Tablet, "iPad Air (5th gen)",
            "Tural Ismayilov", "+994504567890", null,
            "Cracked screen and the charging port is loose.", frontDesk, now.AddDays(-10), tech2);
        MoveTo(closed, CaseStatus.Diagnosing, tech2, now.AddDays(-10).AddHours(3));
        Assess(closed, tech2, now.AddDays(-9), "Broken display glass and a worn charging port.", "Replace screen and port.",
            ["screen", "charging-port"], partsAvailable: true, cost: 260, days: 4, ai: (200, 320, 3, 6));
        MoveTo(closed, CaseStatus.InRepair, tech2, now.AddDays(-9).AddHours(1));
        MoveTo(closed, CaseStatus.ReadyForPickup, tech2, now.AddDays(-5));
        MoveTo(closed, CaseStatus.Closed, frontDesk, now.AddDays(-4), "Picked up by the customer.");
        closed.Outcome = CaseOutcome.Repaired;
        closed.CompletedAt = now.AddDays(-5);
        closed.ClosedAt = now.AddDays(-4);
        yield return closed;

        var flagged = NewCase("FT-9W4C", CaseType.Repair, DeviceCategory.Laptop, "HP Pavilion 15",
            "Kamran Rzayev", "+994515678901", "kamran@example.com",
            "Laptop shuts down randomly and will not boot past the logo.", frontDesk, now.AddDays(-2), tech2);
        MoveTo(flagged, CaseStatus.Diagnosing, tech2, now.AddDays(-2).AddHours(1));
        Assess(flagged, tech2, now.AddDays(-1), "Motherboard power circuit failure.", "Back up data, then replace the motherboard.",
            ["motherboard"], partsAvailable: false, cost: 450, days: 6, ai: (180, 320, 3, 8),
            explanation: "Only an original motherboard is available for this model, and it costs more than a board repair.");
        MoveTo(flagged, CaseStatus.AwaitingParts, tech2, now.AddDays(-1).AddHours(1));
        yield return flagged;

        var overdue = NewCase("FT-2H6P", CaseType.Repair, DeviceCategory.Smartphone, "iPhone 13",
            "Sabina Nasirova", "+994556789012", null,
            "Battery drains within two hours of a full charge.", frontDesk, now.AddDays(-8), tech1);
        MoveTo(overdue, CaseStatus.Diagnosing, tech1, now.AddDays(-8).AddHours(2));
        Assess(overdue, tech1, now.AddDays(-7), "Battery health is at 61%.", "Replace the battery.",
            ["battery"], partsAvailable: true, cost: 90, days: 2, ai: (70, 120, 1, 3));
        MoveTo(overdue, CaseStatus.InRepair, tech1, now.AddDays(-7).AddHours(1));
        yield return overdue;

        var reviewed = NewCase("FT-6R3N", CaseType.Repair, DeviceCategory.Smartwatch, "Apple Watch Series 8",
            "Orkhan Babayev", "+994707890123", "orkhan@example.com",
            "Watch does not charge on the magnetic charger.", frontDesk, now.AddDays(-4), tech1);
        MoveTo(reviewed, CaseStatus.Diagnosing, tech1, now.AddDays(-4).AddHours(1));
        Assess(reviewed, tech1, now.AddDays(-3), "Damaged charging coil.", "Replace the charging coil.",
            ["charging-coil"], partsAvailable: false, cost: 110, days: 9, ai: (80, 140, 2, 6),
            explanation: "The charging coil has to be ordered from abroad; delivery takes about a week.");
        MoveTo(reviewed, CaseStatus.AwaitingParts, tech1, now.AddDays(-3).AddHours(1));
        reviewed.Review = new ManagerReview
        {
            Decision = ReviewDecision.Approved,
            Note = "Delivery time confirmed with the supplier.",
            ReviewedById = manager.Id,
            ReviewedBy = manager,
            ReviewedAt = now.AddDays(-2)
        };
        yield return reviewed;
    }

    private static RepairCase NewCase(string trackingCode, CaseType caseType, DeviceCategory category, string device,
        string customerName, string customerPhone, string? customerEmail, string issue,
        User createdBy, DateTimeOffset createdAt, User? technician)
    {
        var repairCase = new RepairCase
        {
            Id = Guid.CreateVersion7(createdAt),
            TrackingCode = trackingCode,
            CaseType = caseType,
            Status = CaseStatus.Received,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            CustomerEmail = customerEmail,
            DeviceCategory = category,
            Device = device,
            IssueDescription = issue,
            AssignedTechnicianId = technician?.Id,
            AssignedTechnician = technician,
            CreatedById = createdBy.Id,
            CreatedBy = createdBy,
            CreatedAt = createdAt
        };
        repairCase.StatusHistory.Add(Change(CaseStatus.Received, createdBy, createdAt, note: null));
        return repairCase;
    }

    private static void MoveTo(RepairCase repairCase, CaseStatus status, User changedBy, DateTimeOffset at, string? note = null)
    {
        repairCase.Status = status;
        repairCase.UpdatedAt = at;
        repairCase.StatusHistory.Add(Change(status, changedBy, at, note));
    }

    private static StatusChange Change(CaseStatus status, User changedBy, DateTimeOffset at, string? note) =>
        new() { Status = status, Note = note, ChangedById = changedBy.Id, ChangedBy = changedBy, ChangedAt = at };

    private static void Assess(RepairCase repairCase, User technician, DateTimeOffset at, string diagnosis, string repairNotes,
        List<string> parts, bool partsAvailable, decimal cost, int days,
        (decimal CostLow, decimal CostHigh, decimal DaysLow, decimal DaysHigh) ai, string? explanation = null)
    {
        var prediction = new AiPrediction
        {
            CostLow = ai.CostLow,
            CostHigh = ai.CostHigh,
            DaysLow = ai.DaysLow,
            DaysHigh = ai.DaysHigh,
            ModelVersion = ModelVersion,
            PredictedAt = at
        };
        var reasons = prediction.FlagReasonsFor(cost, days);

        repairCase.AiPrediction = prediction;
        repairCase.Assessment = new CaseAssessment
        {
            Diagnosis = diagnosis,
            RepairNotes = repairNotes,
            PartsNeeded = parts,
            PartsAvailable = partsAvailable,
            EstimatedCost = cost,
            EstimatedDays = days,
            Explanation = explanation,
            Flagged = reasons.Count > 0,
            FlagReasons = reasons,
            AssessedById = technician.Id,
            AssessedBy = technician,
            AssessedAt = at
        };
        repairCase.EstimatedCompletionDate = DateOnly.FromDateTime(at.UtcDateTime).AddDays(days);
        repairCase.UpdatedAt = at;
    }
}

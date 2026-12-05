namespace FixTrack.Api.Greeting;

internal static class TeamMembers
{
    internal sealed record Member(string Name, string StudentId, string Responsibility);

    internal static IReadOnlyList<Member> All { get; } =
    [
        new("Rashad Asadli", "17960", "Backend: PostgreSQL, JWT sign-in and roles, cases, AI estimate checks, dashboard and Telegram alerts."),
        new("Khavar Jabbarli", "18167", "Frontend: React app for staff and the public tracking page."),
        new("Faig Almuradli", "23168", "AI estimate service, Docker Compose, and monitoring with Uptime Kuma and Telegram.")
    ];
}

using FixTrack.Domain.Users;

namespace FixTrack.Api.Auth;

// Role strings for [Authorize(Roles = ...)], kept in step with the UserRole enum.
public static class RoleNames
{
    public const string FrontDesk = nameof(UserRole.FrontDesk);
    public const string Technician = nameof(UserRole.Technician);
    public const string Manager = nameof(UserRole.Manager);

    public const string FrontDeskOrManager = FrontDesk + "," + Manager;
    public const string TechnicianOrManager = Technician + "," + Manager;
}

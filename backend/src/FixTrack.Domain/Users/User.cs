namespace FixTrack.Domain.Users;

public sealed class User
{
    public Guid Id { get; init; }

    public required string Name { get; set; }

    public required string Email { get; set; }

    public string PasswordHash { get; set; } = "";

    public required UserRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; init; }
}

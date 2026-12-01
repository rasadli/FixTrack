using FixTrack.Domain.Users;

namespace FixTrack.Application.Users;

public sealed record UserResponse(Guid Id, string Name, string Email, UserRole Role)
{
    public static UserResponse From(User user) => new(user.Id, user.Name, user.Email, user.Role);
}

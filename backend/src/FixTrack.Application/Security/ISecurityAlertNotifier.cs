namespace FixTrack.Application.Security;

public interface ISecurityAlertNotifier
{
    Task NotifyAsync(SecurityAlert alert, CancellationToken cancellationToken);
}

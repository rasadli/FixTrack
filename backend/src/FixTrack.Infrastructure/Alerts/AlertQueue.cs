using System.Threading.Channels;
using FixTrack.Application.Alerts;
using Microsoft.Extensions.Logging;

namespace FixTrack.Infrastructure.Alerts;

public sealed class AlertQueue(ILogger<AlertQueue> logger) : IAlertNotifier
{
    // Bounded so a flood of alerts cannot use unlimited memory; the oldest waiting alert is dropped first.
    private readonly Channel<Alert> _channel = Channel.CreateBounded<Alert>(new BoundedChannelOptions(100)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true
    });

    public ChannelReader<Alert> Reader => _channel.Reader;

    public void Notify(Alert alert)
    {
        logger.LogWarning("{AlertText}", alert.Text);
        _channel.Writer.TryWrite(alert);
    }
}

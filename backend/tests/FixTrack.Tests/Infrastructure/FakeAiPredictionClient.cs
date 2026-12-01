using FixTrack.Application.Ai;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FixTrack.Tests.Infrastructure;

// Stands in for the Python AI service. Estimate = null behaves like the service being down.
public sealed class FakeAiPredictionClient : IAiPredictionClient
{
    private readonly List<AiPredictionRequest> _requests = [];

    public AiEstimate? Estimate { get; set; } = Range(80, 170, 2, 6);

    public IReadOnlyList<AiPredictionRequest> Requests
    {
        get { lock (_requests) return [.. _requests]; }
    }

    public static AiEstimate Range(decimal costLow, decimal costHigh, decimal daysLow, decimal daysHigh) =>
        new(costLow, costHigh, daysLow, daysHigh, "AZN", "gbr-q-1");

    public Task<AiEstimate?> PredictAsync(AiPredictionRequest request, CancellationToken cancellationToken)
    {
        lock (_requests) _requests.Add(request);
        return Task.FromResult(Estimate);
    }

    public void Register(IServiceCollection services) => services.Replace(ServiceDescriptor.Singleton<IAiPredictionClient>(this));
}

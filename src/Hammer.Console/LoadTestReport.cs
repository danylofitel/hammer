namespace Hammer;

public sealed record MetricSummary(
    double Average,
    double P50,
    double P95,
    double P99,
    double Min,
    double Max)
{
    public static MetricSummary Empty { get; } = new(0, 0, 0, 0, 0, 0);
}

public sealed record LoadTestReport(
    TimeSpan RequestedDuration,
    TimeSpan ElapsedDuration,
    double TargetRps,
    double StartedRps,
    double CompletedRps,
    double SuccessRatePercent,
    long ScheduledRequests,
    long EnqueuedRequests,
    long DroppedRequests,
    long StartedRequests,
    long CompletedRequests,
    long Successes,
    long Failures,
    int MaxBacklogDepth,
    MetricSummary LatencyMs,
    MetricSummary QueueDelayMs,
    IReadOnlyDictionary<string, long> StatusCodes);

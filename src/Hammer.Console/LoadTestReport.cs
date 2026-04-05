// Copyright (c) 2026 Danylo Fitel

namespace Hammer;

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

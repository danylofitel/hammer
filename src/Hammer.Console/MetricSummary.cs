// Copyright (c) 2026 Danylo Fitel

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

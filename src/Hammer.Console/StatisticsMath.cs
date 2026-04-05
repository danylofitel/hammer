// Copyright (c) 2026 Danylo Fitel

namespace Hammer;

public static class StatisticsMath
{
    public static MetricSummary CreateSummary(IEnumerable<double> values)
    {
        var sortedValues = values.OrderBy(static value => value).ToArray();
        if (sortedValues.Length == 0)
        {
            return MetricSummary.Empty;
        }

        return new MetricSummary(
            Average: Math.Round(sortedValues.Average(), 2),
            P50: GetPercentile(sortedValues, 0.50),
            P95: GetPercentile(sortedValues, 0.95),
            P99: GetPercentile(sortedValues, 0.99),
            Min: Math.Round(sortedValues[0], 2),
            Max: Math.Round(sortedValues[^1], 2));
    }

    public static double GetPercentile(IReadOnlyList<double> sortedValues, double percentile)
    {
        if (sortedValues.Count == 0)
        {
            return 0;
        }

        percentile = Math.Clamp(percentile, 0, 1);
        var index = (int)Math.Ceiling(percentile * sortedValues.Count) - 1;
        index = Math.Clamp(index, 0, sortedValues.Count - 1);

        return Math.Round(sortedValues[index], 2);
    }
}

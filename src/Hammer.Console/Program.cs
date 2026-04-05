// Copyright (c) 2026 Danylo Fitel

using Hammer;

using var shutdown = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
};

if (args.Length == 0 || Array.Exists(args, static arg => arg is "--help" or "-h" or "/?"))
{
    Console.WriteLine(LoadTestOptions.Usage);
    return;
}

try
{
    var options = LoadTestOptions.Parse(args);
    WriteConfiguration(options);

    var report = await LoadTestRunner.RunAsync(options, shutdown.Token);
    WriteReport(report);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine();
    Console.Error.WriteLine(LoadTestOptions.Usage);
    Environment.ExitCode = 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Load test cancelled.");
    Environment.ExitCode = 2;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    Environment.ExitCode = 3;
}

static void WriteConfiguration(LoadTestOptions options)
{
    Console.WriteLine("Arrival-rate load test");
    Console.WriteLine($"URL:             {options.Url}");
    Console.WriteLine($"Method:          {options.Method.Method}");
    Console.WriteLine($"Target RPS:      {options.TargetRps:F2}");
    Console.WriteLine($"Duration:        {options.Duration}");
    Console.WriteLine($"Consumers:       {options.ConsumerCount}");
    Console.WriteLine($"Max backlog:     {options.MaxBacklog}");
    Console.WriteLine($"Request timeout: {options.RequestTimeout}");

    if (options.Headers.Count > 0)
    {
        Console.WriteLine($"Custom headers:  {options.Headers.Count}");
    }

    Console.WriteLine();
}

static void WriteReport(LoadTestReport report)
{
    Console.WriteLine("Results");
    Console.WriteLine($"Scheduled:       {report.ScheduledRequests}");
    Console.WriteLine($"Enqueued:        {report.EnqueuedRequests}");
    Console.WriteLine($"Dropped:         {report.DroppedRequests}");
    Console.WriteLine($"Started:         {report.StartedRequests}");
    Console.WriteLine($"Completed:       {report.CompletedRequests}");
    Console.WriteLine($"Success:         {report.Successes}");
    Console.WriteLine($"Failures:        {report.Failures}");
    Console.WriteLine($"Success rate %:  {report.SuccessRatePercent:F2}");
    Console.WriteLine($"Target RPS:      {report.TargetRps:F2}");
    Console.WriteLine($"Start RPS:       {report.StartedRps:F2}");
    Console.WriteLine($"Completion RPS:  {report.CompletedRps:F2}");
    Console.WriteLine($"Elapsed:         {report.ElapsedDuration}");
    Console.WriteLine($"Max backlog:     {report.MaxBacklogDepth}");
    Console.WriteLine();

    WriteMetric("Latency ms", report.LatencyMs);
    Console.WriteLine();
    WriteMetric("Queue delay ms", report.QueueDelayMs);

    if (report.StatusCodes.Count > 0)
    {
        Console.WriteLine();
        Console.WriteLine("Status distribution");

        foreach (var pair in report.StatusCodes)
        {
            Console.WriteLine($"  {pair.Key}: {pair.Value}");
        }
    }

    if (report.DroppedRequests > 0)
    {
        Console.WriteLine();
        Console.WriteLine("Backlog filled during the run. The configured consumer count could not sustain the target arrival rate.");
    }
}

static void WriteMetric(string label, MetricSummary summary)
{
    Console.WriteLine(label);
    Console.WriteLine($"  avg: {summary.Average:F2}");
    Console.WriteLine($"  p50: {summary.P50:F2}");
    Console.WriteLine($"  p95: {summary.P95:F2}");
    Console.WriteLine($"  p99: {summary.P99:F2}");
    Console.WriteLine($"  min: {summary.Min:F2}");
    Console.WriteLine($"  max: {summary.Max:F2}");
}

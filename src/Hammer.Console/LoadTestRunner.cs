// Copyright (c) Hammer. All rights reserved

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Channels;

namespace Hammer;

public static class LoadTestRunner
{
    public static async Task<LoadTestReport> RunAsync(LoadTestOptions options, CancellationToken cancellationToken)
    {
        var statistics = new RunStatistics();
        var channel = Channel.CreateBounded<RequestTicket>(new BoundedChannelOptions(options.MaxBacklog)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
            SingleReader = false
        });

        using var handler = new SocketsHttpHandler
        {
            MaxConnectionsPerServer = options.ConsumerCount,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        using var httpClient = new HttpClient(handler)
        {
            Timeout = options.RequestTimeout
        };

        var stopwatch = Stopwatch.StartNew();
        var consumers = Enumerable.Range(0, options.ConsumerCount)
            .Select(_ => ConsumeAsync(httpClient, channel.Reader, options, statistics, stopwatch, cancellationToken))
            .ToArray();

        Exception? producerError = null;

        try
        {
            await ProduceAsync(channel.Writer, options, statistics, stopwatch, cancellationToken);
        }
        catch (Exception exception)
        {
            producerError = exception;
        }
        finally
        {
            channel.Writer.TryComplete();
        }

        await Task.WhenAll(consumers);
        stopwatch.Stop();

        if (producerError is not null)
        {
            ExceptionDispatchInfo.Capture(producerError).Throw();
        }

        var elapsedSeconds = Math.Max(stopwatch.Elapsed.TotalSeconds, 0.001);
        var statusCodes = statistics.StatusCodes
            .OrderBy(static pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase);

        var successRate = statistics.Completed == 0
            ? 0
            : Math.Round(statistics.Successes * 100d / statistics.Completed, 2);

        return new LoadTestReport(
            RequestedDuration: options.Duration,
            ElapsedDuration: stopwatch.Elapsed,
            TargetRps: options.TargetRps,
            StartedRps: Math.Round(statistics.Started / elapsedSeconds, 2),
            CompletedRps: Math.Round(statistics.Completed / elapsedSeconds, 2),
            SuccessRatePercent: successRate,
            ScheduledRequests: statistics.Scheduled,
            EnqueuedRequests: statistics.Enqueued,
            DroppedRequests: statistics.Dropped,
            StartedRequests: statistics.Started,
            CompletedRequests: statistics.Completed,
            Successes: statistics.Successes,
            Failures: statistics.Failures,
            MaxBacklogDepth: statistics.MaxBacklog,
            LatencyMs: StatisticsMath.CreateSummary(statistics.LatenciesMs),
            QueueDelayMs: StatisticsMath.CreateSummary(statistics.QueueDelayMs),
            StatusCodes: statusCodes);
    }

    private static async Task ProduceAsync(
        ChannelWriter<RequestTicket> writer,
        LoadTestOptions options,
        RunStatistics statistics,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        var plannedRequests = RequestScheduler.GetPlannedRequestCount(options.TargetRps, options.Duration);

        for (long sequenceNumber = 0; sequenceNumber < plannedRequests; sequenceNumber++)
        {
            var scheduledOffset = RequestScheduler.GetScheduledOffset(sequenceNumber, options.TargetRps);
            if (scheduledOffset > options.Duration)
            {
                break;
            }

            await DelayUntilAsync(stopwatch, scheduledOffset, cancellationToken);
            statistics.RecordScheduled();

            if (writer.TryWrite(new RequestTicket(sequenceNumber, scheduledOffset)))
            {
                statistics.RecordEnqueued();
            }
            else
            {
                statistics.RecordDropped();
            }
        }
    }

    private static async Task ConsumeAsync(
        HttpClient httpClient,
        ChannelReader<RequestTicket> reader,
        LoadTestOptions options,
        RunStatistics statistics,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        await foreach (var ticket in reader.ReadAllAsync(cancellationToken))
        {
            var startedAt = stopwatch.Elapsed;
            var queueDelay = startedAt - ticket.ScheduledOffset;
            if (queueDelay < TimeSpan.Zero)
            {
                queueDelay = TimeSpan.Zero;
            }

            statistics.RecordStarted(queueDelay);

            using var request = CreateRequest(options);
            var requestStopwatch = Stopwatch.StartNew();

            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                requestStopwatch.Stop();

                var statusCode = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
                statistics.RecordCompleted(response.IsSuccessStatusCode, statusCode, requestStopwatch.Elapsed);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                requestStopwatch.Stop();
                statistics.RecordCompleted(false, "timeout", requestStopwatch.Elapsed);
            }
            catch (HttpRequestException exception) when (exception.StatusCode is not null)
            {
                requestStopwatch.Stop();
                statistics.RecordCompleted(
                    false,
                    ((int)exception.StatusCode.Value).ToString(CultureInfo.InvariantCulture),
                    requestStopwatch.Elapsed);
            }
            catch (HttpRequestException)
            {
                requestStopwatch.Stop();
                statistics.RecordCompleted(false, "transport-error", requestStopwatch.Elapsed);
            }
        }
    }

    internal static HttpRequestMessage CreateRequest(LoadTestOptions options)
    {
        var request = new HttpRequestMessage(options.Method, options.Url);
        StringContent? content = null;

        if (!string.IsNullOrWhiteSpace(options.BearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.BearerToken);
        }

        if (!string.IsNullOrEmpty(options.Body))
        {
            content = new StringContent(options.Body, Encoding.UTF8, options.ContentType);
        }

        foreach (var header in options.Headers)
        {
            if (request.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                continue;
            }

            content ??= new StringContent(options.Body ?? string.Empty, Encoding.UTF8, options.ContentType);
            content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        request.Content = content;
        return request;
    }

    private static async Task DelayUntilAsync(Stopwatch stopwatch, TimeSpan scheduledOffset, CancellationToken cancellationToken)
    {
        while (true)
        {
            var remaining = scheduledOffset - stopwatch.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                return;
            }

            if (remaining > TimeSpan.FromMilliseconds(15))
            {
                await Task.Delay(remaining - TimeSpan.FromMilliseconds(5), cancellationToken);
                continue;
            }

            if (remaining > TimeSpan.FromMilliseconds(2))
            {
                await Task.Delay(remaining, cancellationToken);
                continue;
            }

            Thread.SpinWait(128);
        }
    }

    private readonly record struct RequestTicket(long SequenceNumber, TimeSpan ScheduledOffset);

    private sealed class RunStatistics
    {
        private readonly ConcurrentBag<double> _latenciesMs = new();
        private readonly ConcurrentBag<double> _queueDelayMs = new();
        private readonly ConcurrentDictionary<string, long> _statusCodes = new(StringComparer.OrdinalIgnoreCase);
        private long _scheduled;
        private long _enqueued;
        private long _dropped;
        private long _started;
        private long _completed;
        private long _successes;
        private long _failures;
        private int _currentBacklog;
        private int _maxBacklog;

        public long Scheduled => Interlocked.Read(ref _scheduled);
        public long Enqueued => Interlocked.Read(ref _enqueued);
        public long Dropped => Interlocked.Read(ref _dropped);
        public long Started => Interlocked.Read(ref _started);
        public long Completed => Interlocked.Read(ref _completed);
        public long Successes => Interlocked.Read(ref _successes);
        public long Failures => Interlocked.Read(ref _failures);
        public int MaxBacklog => Volatile.Read(ref _maxBacklog);
        public IReadOnlyCollection<double> LatenciesMs => _latenciesMs;
        public IReadOnlyCollection<double> QueueDelayMs => _queueDelayMs;
        public IReadOnlyDictionary<string, long> StatusCodes => _statusCodes;

        public void RecordScheduled()
        {
            Interlocked.Increment(ref _scheduled);
        }

        public void RecordEnqueued()
        {
            Interlocked.Increment(ref _enqueued);
            var backlog = Interlocked.Increment(ref _currentBacklog);
            UpdateMaxBacklog(backlog);
        }

        public void RecordDropped()
        {
            Interlocked.Increment(ref _dropped);
        }

        public void RecordStarted(TimeSpan queueDelay)
        {
            Interlocked.Increment(ref _started);
            _queueDelayMs.Add(Math.Round(queueDelay.TotalMilliseconds, 2));
            var backlog = Interlocked.Decrement(ref _currentBacklog);
            if (backlog < 0)
            {
                Interlocked.Exchange(ref _currentBacklog, 0);
            }
        }

        public void RecordCompleted(bool success, string statusCode, TimeSpan latency)
        {
            Interlocked.Increment(ref _completed);
            _latenciesMs.Add(Math.Round(latency.TotalMilliseconds, 2));
            _statusCodes.AddOrUpdate(statusCode, 1, static (_, current) => current + 1);

            if (success)
            {
                Interlocked.Increment(ref _successes);
            }
            else
            {
                Interlocked.Increment(ref _failures);
            }
        }

        private void UpdateMaxBacklog(int backlog)
        {
            while (true)
            {
                var observedMax = Volatile.Read(ref _maxBacklog);
                if (backlog <= observedMax)
                {
                    return;
                }

                if (Interlocked.CompareExchange(ref _maxBacklog, backlog, observedMax) == observedMax)
                {
                    return;
                }
            }
        }
    }
}

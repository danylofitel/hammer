// Copyright (c) 2026 Danylo Fitel

namespace Hammer;

public static class RequestScheduler
{
    public static long GetPlannedRequestCount(double targetRps, TimeSpan duration)
    {
        if (targetRps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetRps), "Target RPS must be greater than 0.");
        }

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be greater than 0.");
        }

        return Math.Max(1L, (long)Math.Ceiling(targetRps * duration.TotalSeconds));
    }

    public static TimeSpan GetScheduledOffset(long sequenceNumber, double targetRps)
    {
        if (sequenceNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Sequence number must be non-negative.");
        }

        if (targetRps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetRps), "Target RPS must be greater than 0.");
        }

        return TimeSpan.FromSeconds(sequenceNumber / targetRps);
    }
}

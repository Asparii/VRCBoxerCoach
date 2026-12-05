namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// Counts durations in 1-microsecond steps, so the capture thread can time every frame without allocating memory.
/// Durations past the last step are counted in the last step, and <see cref="Max"/> keeps the real longest one.
/// </summary>
public sealed class TimingHistogram(int maxMicroseconds)
{
    private readonly long[] _counts = new long[maxMicroseconds + 1];

    public long Count { get; private set; }
    public long Max { get; private set; }

    public void Add(long microseconds)
    {
        if (microseconds < 0) microseconds = 0;
        _counts[Math.Min(microseconds, _counts.Length - 1)]++;
        Count++;
        if (microseconds > Max) Max = microseconds;
    }

    /// <summary>The duration that <paramref name="fraction"/> of all durations were at or below, e.g. 0.99.</summary>
    public long Percentile(double fraction)
    {
        if (Count == 0) return 0;

        long target = (long)Math.Ceiling(fraction * Count);
        long seen = 0;
        for (int microseconds = 0; microseconds < _counts.Length; microseconds++)
        {
            seen += _counts[microseconds];
            if (seen >= target) return microseconds == _counts.Length - 1 ? Max : microseconds;
        }
        return Max;
    }

    public void Clear()
    {
        Array.Clear(_counts);
        Count = 0;
        Max = 0;
    }

    public TimingSummary Summarise() => new(Percentile(0.5), Percentile(0.99), Max);
}

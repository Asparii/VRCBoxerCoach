using VRCBoxerCoach.Core.Recording;

namespace VRCBoxerCoach.Core.Tests;

public class TimingHistogramTests
{
    [Fact]
    public void Median_and_99th_percentile_come_from_the_counted_durations()
    {
        var histogram = new TimingHistogram(maxMicroseconds: 1000);
        for (int i = 1; i <= 100; i++) histogram.Add(i);

        Assert.Equal(new TimingSummary(Median: 50, P99: 99, Max: 100), histogram.Summarise());
    }

    [Fact]
    public void A_duration_past_the_last_step_still_gives_the_real_maximum()
    {
        var histogram = new TimingHistogram(maxMicroseconds: 100);
        histogram.Add(10);
        histogram.Add(5000);

        Assert.Equal(5000, histogram.Max);
        Assert.Equal(5000, histogram.Percentile(1.0));
    }

    [Fact]
    public void An_empty_histogram_gives_zeros_and_clear_empties_it()
    {
        var histogram = new TimingHistogram(maxMicroseconds: 100);
        Assert.Equal(new TimingSummary(0, 0, 0), histogram.Summarise());

        histogram.Add(42);
        histogram.Clear();

        Assert.Equal(0, histogram.Count);
        Assert.Equal(new TimingSummary(0, 0, 0), histogram.Summarise());
    }

    [Fact]
    public void Adding_allocates_no_memory()
    {
        var histogram = new TimingHistogram(maxMicroseconds: 10_000);
        histogram.Add(1); // the first call of a method can allocate while .NET prepares it

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) histogram.Add(i * 37);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

using VRCBoxerCoach.Core.Sessions;

namespace VRCBoxerCoach.Core.Tests;

public sealed class BoxingActivityTests
{
    private const float Slow = 0.5f;
    private const float Fast = 5f;

    /// <summary>Feeds samples 10 times a second from <paramref name="from"/> to <paramref name="to"/>, fast at each punch time.</summary>
    private static void Feed(BoxingActivity activity, double from, double to, params double[] punches)
    {
        for (int tenth = (int)Math.Round(from * 10); tenth <= (int)Math.Round(to * 10); tenth++)
        {
            double seconds = tenth / 10.0;
            bool fast = punches.Any(p => Math.Abs(p - seconds) < 0.05);
            activity.Add(seconds, fast ? Fast : Slow);
        }
    }

    private static double[] Punches(double first, double every, int count) =>
        Enumerable.Range(0, count).Select(i => first + i * every).ToArray();

    [Fact]
    public void Ten_fast_moves_within_20_seconds_is_boxing()
    {
        var activity = new BoxingActivity();

        Feed(activity, 0, 18, Punches(1, 2, 9));
        Assert.False(activity.IsBoxing);
        Assert.Null(activity.LastBoxingSeconds);

        Feed(activity, 18.1, 19, 19);
        Assert.True(activity.IsBoxing);
        Assert.Equal(19, activity.LastBoxingSeconds);
    }

    [Fact]
    public void Ten_fast_moves_spread_over_more_than_20_seconds_is_not_boxing()
    {
        var activity = new BoxingActivity();

        Feed(activity, 0, 30, Punches(0, 2.5, 10));

        Assert.False(activity.IsBoxing);
        Assert.Null(activity.LastBoxingSeconds);
    }

    [Fact]
    public void One_long_fast_swing_counts_once()
    {
        var activity = new BoxingActivity();

        // Fast for 2 seconds without a break, then 9 short punches.
        for (int tenth = 0; tenth <= 20; tenth++) activity.Add(tenth / 10.0, Fast);
        Feed(activity, 2.1, 12, Punches(3, 1, 8));

        Assert.False(activity.IsBoxing);

        Feed(activity, 12.1, 13, 13);
        Assert.True(activity.IsBoxing);
    }

    [Fact]
    public void Exactly_the_fast_speed_counts_as_fast()
    {
        var activity = new BoxingActivity();

        for (int i = 0; i < BoxingActivity.FastMovesNeeded; i++)
        {
            activity.Add(i, BoxingActivity.FastHandSpeed);
            activity.Add(i + 0.5, Slow);
        }

        Assert.True(activity.IsBoxing);
    }

    [Fact]
    public void Boxing_ends_once_the_last_ten_moves_no_longer_fit_in_20_seconds()
    {
        var activity = new BoxingActivity();
        Feed(activity, 0, 10, Punches(1, 1, 10)); // punches at 1..10 s

        // The oldest of the last ten was at 1 s, so the rule holds until 21 s.
        Feed(activity, 10.1, 21);
        Assert.True(activity.IsBoxing);
        Assert.Equal(21, activity.LastBoxingSeconds);

        Feed(activity, 21.1, 60);
        Assert.False(activity.IsBoxing);
        Assert.Equal(21, activity.LastBoxingSeconds);
    }

    [Fact]
    public void Clear_forgets_everything()
    {
        var activity = new BoxingActivity();
        Feed(activity, 0, 10, Punches(1, 1, 10));
        Assert.True(activity.IsBoxing);

        activity.Clear();
        Assert.False(activity.IsBoxing);
        Assert.Null(activity.LastBoxingSeconds);

        // Nine more punches aren't enough after a clear.
        Feed(activity, 11, 20, Punches(11, 1, 9));
        Assert.False(activity.IsBoxing);
    }
}

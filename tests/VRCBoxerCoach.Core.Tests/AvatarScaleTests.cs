using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Sessions;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

public sealed class AvatarScaleTests
{
    private const long Second = 1_000_000;

    private static SessionEvent EyeHeight(double seconds, string value) => new((long)(seconds * Second), VRChatOscState.EyeHeight, value);

    [Theory]
    [InlineData(160, 1.503)]
    [InlineData(180, 1.694)]
    [InlineData(200, 1.884)]
    public void The_players_eye_height_matches_the_parity_session(double playerHeightCm, double measured)
    {
        // docs/parity-report.md, U4: measured to 1 mm.
        Assert.Equal(measured, AvatarScale.PlayerEyeHeight(playerHeightCm), 0.001);
    }

    [Theory]
    // The parity check's measured scale in the owner's parity recordings (Player Height mode).
    [InlineData(1.7000, 160, 1.1313)]
    [InlineData(1.7000, 180, 1.0038)]
    [InlineData(1.7000, 200, 0.9022)]
    [InlineData(1.7000, 190, 0.9503)] // the owner's usual setting, about 190 cm
    [InlineData(0.9019, 190, 0.5041)] // another avatar
    [InlineData(1.5970, 190, 0.8927)] // and another
    public void The_scale_matches_the_parity_check(double avatarEyeHeight, double playerHeightCm, double measured)
    {
        Assert.Equal(measured, AvatarScale.Scale(avatarEyeHeight, playerHeightCm), 0.0005);
    }

    [Theory]
    [InlineData(99.9, false)]
    [InlineData(100, true)]
    [InlineData(185.5, true)]
    [InlineData(250, true)]
    [InlineData(1.85, false)] // metres by mistake
    [InlineData(double.NaN, false)]
    public void Only_sensible_player_heights_are_accepted(double centimetres, bool valid)
    {
        Assert.Equal(valid, AvatarScale.IsValidPlayerHeight(centimetres));
    }

    [Fact]
    public void Each_avatar_eye_height_is_a_stretch()
    {
        SessionEvent[] events =
        [
            EyeHeight(0, "1.6999999"),
            EyeHeight(100, "1.6999999"), // sent again: same stretch
            EyeHeight(387, "1.6372839"), // while the next avatar loads
            EyeHeight(391, "0.9018978"),
            EyeHeight(459, "1.6999999"),
        ];

        List<ScaleStretch> stretches = AvatarScale.Stretches(events, 190, 480 * Second);

        Assert.Equal([0, 387 * Second, 391 * Second, 459 * Second], stretches.Select(s => s.StartMicroseconds));
        Assert.Equal([387 * Second, 391 * Second, 459 * Second, 480 * Second], stretches.Select(s => s.EndMicroseconds));
        Assert.Equal(0.9504, stretches[0].Scale, 0.0005);
        Assert.Equal(0.5042, stretches[2].Scale, 0.0005);
        Assert.Equal("Avatar scale 0.95, then 0.50, then 0.95.", AvatarScale.Describe(stretches));
    }

    [Fact]
    public void Values_that_are_not_eye_heights_are_skipped()
    {
        SessionEvent[] events =
        [
            EyeHeight(0, "abc"),
            EyeHeight(1, "0"),
            EyeHeight(2, "-1.5"),
            EyeHeight(3, "NaN"),
            new(4 * Second, VRChatOscState.TrackingType, "6"),
            EyeHeight(5, "1.7"),
        ];

        ScaleStretch stretch = Assert.Single(AvatarScale.Stretches(events, 190, 60 * Second));

        Assert.Equal(5 * Second, stretch.StartMicroseconds);
        Assert.Equal(1.7, stretch.AvatarEyeHeight);
    }

    [Fact]
    public void Without_an_eye_height_there_is_no_scale()
    {
        Assert.Empty(AvatarScale.Stretches([], 190, 60 * Second));
        Assert.Null(AvatarScale.Describe([]));
    }

    [Fact]
    public void Describe_leaves_out_stretches_under_10_seconds()
    {
        ScaleStretch[] stretches = [new(0, 5 * Second, 0.9, 0.5), new(5 * Second, 60 * Second, 1.7, 0.95)];

        Assert.Equal("Avatar scale 0.95.", AvatarScale.Describe(stretches));
        Assert.Null(AvatarScale.Describe([new ScaleStretch(0, 5 * Second, 1.7, 0.95)]));
    }
}

using VRCBoxerCoach.Core.Updates;

namespace VRCBoxerCoach.Core.Tests;

public class UpdateChannelTests
{
    [Theory]
    [InlineData("beta", "beta")]
    [InlineData("Beta", "beta")]
    [InlineData("stable", "stable")]
    [InlineData("win", "stable")]
    [InlineData("", "stable")]
    [InlineData(null, "stable")]
    public void Normalize_returns_beta_or_stable(string? channel, string expected)
    {
        Assert.Equal(expected, UpdateChannel.Normalize(channel));
    }

    [Theory]
    [InlineData("stable", "Main")]
    [InlineData("beta", "Beta")]
    [InlineData("win", "Main")]
    public void DisplayName_calls_stable_Main(string channel, string expected)
    {
        Assert.Equal(expected, UpdateChannel.DisplayName(channel));
    }
}

using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

public class VRChatOscStateTests
{
    [Fact]
    public void A_new_value_is_stored_and_returned_as_text()
    {
        var state = new VRChatOscState();

        Assert.Equal("6", state.Set(VRChatOscState.TrackingType, 6));
        Assert.Equal("6", state.Values[VRChatOscState.TrackingType]);
    }

    [Fact]
    public void The_same_value_again_is_not_a_change()
    {
        var state = new VRChatOscState();
        state.Set(VRChatOscState.Afk, false);

        Assert.Null(state.Set(VRChatOscState.Afk, false));
        Assert.Equal("true", state.Set(VRChatOscState.Afk, true));
    }

    [Fact]
    public void Values_read_through_OSCQuery_match_the_same_values_sent_over_OSC()
    {
        var state = new VRChatOscState();
        state.Set(VRChatOscState.TrackingType, 6L);        // OSCQuery gives long
        state.Set(VRChatOscState.EyeHeight, 1.62);         // and double

        Assert.Null(state.Set(VRChatOscState.TrackingType, 6));    // OSC gives int
        Assert.Null(state.Set(VRChatOscState.EyeHeight, 1.62f));   // and float
        Assert.Equal("1.62", state.Values[VRChatOscState.EyeHeight]);
    }

    [Fact]
    public void Other_addresses_and_unknown_types_are_ignored()
    {
        var state = new VRChatOscState();

        Assert.Null(state.Set("/avatar/parameters/VelocityX", 1.5f));
        Assert.Null(state.Set(VRChatOscState.TrackingType, new byte[] { 1 }));
        Assert.Empty(state.Values);
    }

    [Theory]
    [InlineData(6, 1, "Full body tracking")]
    [InlineData(5, 1, "Head, hands and feet tracking")]
    [InlineData(4, 1, "Head, hands and hip tracking")]
    [InlineData(3, 1, "Head and hands tracking")]
    [InlineData(0, 1, "Avatar loading")]
    [InlineData(3, 0, "Desktop mode")]
    public void Tracking_is_described_in_plain_English(int trackingType, int vrMode, string expected)
    {
        var state = new VRChatOscState();
        state.Set(VRChatOscState.TrackingType, trackingType);
        state.Set(VRChatOscState.VRMode, vrMode);

        Assert.Equal(expected, state.TrackingDescription);
    }

    [Fact]
    public void Tracking_is_unknown_until_VRChat_says()
    {
        Assert.Null(new VRChatOscState().TrackingDescription);
    }
}

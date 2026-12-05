using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Core.Tests;

public class TrackedDeviceTests
{
    [Theory]
    [InlineData(DeviceKind.Headset, Hand.None, "Headset")]
    [InlineData(DeviceKind.Controller, Hand.Left, "Left controller")]
    [InlineData(DeviceKind.Controller, Hand.Right, "Right controller")]
    [InlineData(DeviceKind.Controller, Hand.None, "Controller")]
    [InlineData(DeviceKind.Tracker, Hand.None, "Tracker")]
    public void Name_says_what_the_device_is(DeviceKind kind, Hand hand, string expected)
    {
        Assert.Equal(expected, new TrackedDevice(1, kind, hand, "", "").Name);
    }

    [Theory]
    [InlineData("Knuckles", "lighthouse", "Left controller: Knuckles (lighthouse)")]
    [InlineData("Knuckles", "", "Left controller: Knuckles")]
    [InlineData("", "lighthouse", "Left controller (lighthouse)")]
    [InlineData("", "", "Left controller")]
    public void Description_leaves_out_missing_parts(string model, string system, string expected)
    {
        var device = new TrackedDevice(1, DeviceKind.Controller, Hand.Left, model, system);

        Assert.Equal(expected, device.Description);
    }

    [Fact]
    public void InDisplayOrder_puts_headset_then_left_and_right_hands_then_trackers()
    {
        var devices = new[]
        {
            new TrackedDevice(5, DeviceKind.Tracker, Hand.None, "", ""),
            new TrackedDevice(2, DeviceKind.Controller, Hand.Right, "", ""),
            new TrackedDevice(4, DeviceKind.Tracker, Hand.None, "", ""),
            new TrackedDevice(3, DeviceKind.Controller, Hand.Left, "", ""),
            new TrackedDevice(0, DeviceKind.Headset, Hand.None, "", ""),
        };

        var ordered = TrackedDevice.InDisplayOrder(devices);

        Assert.Equal([0, 3, 2, 4, 5], ordered.Select(d => d.Index));
    }
}

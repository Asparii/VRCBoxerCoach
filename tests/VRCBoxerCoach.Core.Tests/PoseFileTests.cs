using System.Numerics;
using VRCBoxerCoach.Core.Recording;

namespace VRCBoxerCoach.Core.Tests;

public class PoseFileTests
{
    private const ulong HeadsetAndHands = 0b111;            // devices 0, 1, 2
    private const ulong HeadsetAndTracker = 0b1 | (1UL << 63); // devices 0 and 63

    [Fact]
    public void Written_frames_read_back_exactly()
    {
        var stream = new MemoryStream();
        var writer = new PoseFileWriter(stream);
        writer.AddFrame(new FrameInfo(0, 100, 0.0005f, HeadsetAndHands), Poses(1));
        writer.AddFrame(new FrameInfo(8333, 101, 0.0006f, HeadsetAndHands), Poses(2));
        writer.WriteBlock();
        writer.AddFrame(new FrameInfo(16667, 103, 0.0004f, HeadsetAndTracker), Poses(3));
        writer.WriteBlock();

        stream.Position = 0;
        List<RecordedFrame> frames = PoseFile.Read(stream).ToList();

        Assert.Equal(3, frames.Count);
        Assert.Equal(new FrameInfo(8333, 101, 0.0006f, HeadsetAndHands), frames[1].Info);
        Assert.Equal([0, 1, 2], frames[1].Poses.Select(p => p.DeviceIndex));
        Assert.Equal(Poses(2)[1], frames[1].Poses[1].Pose);
        Assert.Equal([0, 63], frames[2].Poses.Select(p => p.DeviceIndex));
        Assert.Equal(Poses(3)[63], frames[2].Poses[1].Pose);
        Assert.Equal(stream.Length, writer.BytesWritten);
    }

    [Fact]
    public void A_block_cut_short_by_a_crash_is_skipped()
    {
        var stream = new MemoryStream();
        var writer = new PoseFileWriter(stream);
        writer.AddFrame(new FrameInfo(0, 1, 0, HeadsetAndHands), Poses(1));
        writer.WriteBlock();
        writer.AddFrame(new FrameInfo(1, 2, 0, HeadsetAndHands), Poses(2));
        writer.WriteBlock();

        var cut = new MemoryStream(stream.ToArray()[..^5]);

        Assert.Single(PoseFile.Read(cut));
    }

    [Fact]
    public void A_file_with_only_a_header_has_no_frames()
    {
        var stream = new MemoryStream();
        var writer = new PoseFileWriter(stream);
        writer.WriteBlock(); // nothing buffered, so nothing written

        stream.Position = 0;
        Assert.Empty(PoseFile.Read(stream));
    }

    [Fact]
    public void Another_kind_of_file_is_refused()
    {
        var stream = new MemoryStream("not a pose file"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => PoseFile.Read(stream).ToList());
    }

    [Fact]
    public void A_file_from_a_newer_app_is_refused()
    {
        var stream = new MemoryStream();
        new PoseFileWriter(stream);
        byte[] bytes = stream.ToArray();
        bytes[8] = PoseFile.Version + 1;

        Assert.Throws<NotSupportedException>(() => PoseFile.Read(new MemoryStream(bytes)).ToList());
    }

    // Different values in every field, so a mix-up shows.
    private static DevicePose[] Poses(int seed)
    {
        var poses = new DevicePose[FrameRing.MaxDevices];
        for (int i = 0; i < poses.Length; i++)
        {
            float f = seed * 100 + i;
            poses[i] = new DevicePose(
                new Vector3(f, f + 0.1f, f + 0.2f),
                Quaternion.Normalize(new Quaternion(1, f, 2, 3)),
                new Vector3(-f, 1, 2),
                new Vector3(3, -f, 4),
                (short)(200 + i),
                IsValid: i % 2 == 0,
                IsConnected: i % 3 != 0);
        }
        return poses;
    }
}

using System.Numerics;
using VRCBoxerCoach.Core.Recording;

namespace VRCBoxerCoach.Core.Tests;

public class FrameRingTests
{
    [Fact]
    public void Frames_come_out_in_the_order_they_went_in_including_after_wrapping_round()
    {
        var ring = new FrameRing(capacity: 3);

        for (int i = 0; i < 10; i++)
        {
            Write(ring, i);
            Assert.True(ring.TryRead(out FrameInfo info, out ReadOnlySpan<DevicePose> poses));
            Assert.Equal(i, info.TimeMicroseconds);
            Assert.Equal(new Vector3(i, 0, 0), poses[3].Position);
            ring.FinishRead();
        }
    }

    [Fact]
    public void A_full_ring_refuses_new_frames_until_one_is_read()
    {
        var ring = new FrameRing(capacity: 2);
        Write(ring, 1);
        Write(ring, 2);

        Assert.False(ring.TryStartWrite(out _));

        Assert.True(ring.TryRead(out _, out _));
        ring.FinishRead();
        Assert.True(ring.TryStartWrite(out _));
    }

    [Fact]
    public void Capture_work_allocates_no_memory()
    {
        var ring = new FrameRing(capacity: 4);
        var matrix = new Matrix4x4(0, 0, 1, 1, 0, 1, 0, 2, -1, 0, 0, 3, 0, 0, 0, 1);
        Write(ring, 0); // the first call of a method can allocate while .NET prepares it
        ring.TryRead(out _, out _);
        ring.FinishRead();
        PoseMath.FromOpenVR(matrix);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            ring.TryStartWrite(out Span<DevicePose> poses);
            var (position, rotation) = PoseMath.FromOpenVR(matrix);
            poses[0] = new DevicePose(position, rotation, default, default, 200, true, true);
            ring.FinishWrite(new FrameInfo(i, (ulong)i, 0, 1));
            ring.TryRead(out _, out _);
            ring.FinishRead();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void An_empty_ring_has_nothing_to_read()
    {
        Assert.False(new FrameRing(capacity: 4).TryRead(out _, out _));
    }

    private static void Write(FrameRing ring, int number)
    {
        Assert.True(ring.TryStartWrite(out Span<DevicePose> poses));
        poses[3] = new DevicePose(new Vector3(number, 0, 0), Quaternion.Identity, default, default, 200, true, true);
        ring.FinishWrite(new FrameInfo(number, (ulong)number, 0, 1UL << 3));
    }
}

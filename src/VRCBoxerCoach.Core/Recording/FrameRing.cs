namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// Passes frames from the capture thread to the writer thread without allocating memory.
/// Exactly one thread writes and one thread reads. When the ring is full, new frames are dropped.
/// </summary>
public sealed class FrameRing
{
    /// <summary>SteamVR's device limit. Each frame has a slot for every device number.</summary>
    public const int MaxDevices = 64;

    private readonly FrameInfo[] _frames;
    private readonly DevicePose[] _poses;
    private long _writeCount; // changed only by the writing thread
    private long _readCount;  // changed only by the reading thread

    public FrameRing(int capacity)
    {
        _frames = new FrameInfo[capacity];
        _poses = new DevicePose[capacity * MaxDevices];
    }

    public int Capacity => _frames.Length;

    /// <summary>
    /// Gets the next free frame's poses, indexed by device number.
    /// Returns false if the reader has fallen behind and the ring is full.
    /// </summary>
    public bool TryStartWrite(out Span<DevicePose> poses)
    {
        if (_writeCount - Volatile.Read(ref _readCount) >= Capacity)
        {
            poses = default;
            return false;
        }

        poses = _poses.AsSpan(Slot(_writeCount) * MaxDevices, MaxDevices);
        return true;
    }

    /// <summary>Hands the frame from <see cref="TryStartWrite"/> to the reader.</summary>
    public void FinishWrite(FrameInfo info)
    {
        _frames[Slot(_writeCount)] = info;
        Volatile.Write(ref _writeCount, _writeCount + 1);
    }

    /// <summary>Gets the oldest unread frame, or returns false if there's nothing to read.</summary>
    public bool TryRead(out FrameInfo info, out ReadOnlySpan<DevicePose> poses)
    {
        if (_readCount >= Volatile.Read(ref _writeCount))
        {
            info = default;
            poses = default;
            return false;
        }

        int slot = Slot(_readCount);
        info = _frames[slot];
        poses = _poses.AsSpan(slot * MaxDevices, MaxDevices);
        return true;
    }

    /// <summary>Call when done with the frame from <see cref="TryRead"/>, so its slot can be reused.</summary>
    public void FinishRead() => Volatile.Write(ref _readCount, _readCount + 1);

    private int Slot(long count) => (int)(count % Capacity);
}

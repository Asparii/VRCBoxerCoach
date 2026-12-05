using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;

namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// The poses.bin format (DESIGN.md §9.4), and reading it back.
/// </summary>
public static class PoseFile
{
    public const string FileName = "poses.bin";

    /// <summary>The newest format this app can read and the one it writes.</summary>
    public const int Version = 1;

    public static ReadOnlySpan<byte> Magic => "VRCBPOSE"u8;

    internal const int HeaderSize = 12;          // magic (8) + version (4)
    internal const int BlockHeaderSize = 12;     // frame count, raw length, compressed length
    internal const int FrameHeaderSize = 28;     // time (8), vsync frame (8), seconds since vsync (4), device mask (8)
    internal const int DeviceSize = 13 * 4 + 3;  // 13 floats, tracking result (2), flags (1)
    internal const byte ValidFlag = 1;
    internal const byte ConnectedFlag = 2;
    internal const int BrotliQuality = 4;        // fast, still a good size
    internal const int BrotliWindow = 22;

    /// <summary>
    /// Reads every frame. Reading stops at the first block that is incomplete or damaged,
    /// for example the last block of a recording cut short by a crash.
    /// </summary>
    public static IEnumerable<RecordedFrame> Read(Stream stream)
    {
        var header = new byte[HeaderSize];
        if (stream.ReadAtLeast(header, HeaderSize, throwOnEndOfStream: false) < HeaderSize ||
            !header.AsSpan(0, 8).SequenceEqual(Magic))
        {
            throw new InvalidDataException("This isn't a VRCBoxerCoach pose file.");
        }

        int version = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
        if (version > Version)
            throw new NotSupportedException($"This recording was made by a newer version of the app (pose format {version}).");

        var blockHeader = new byte[BlockHeaderSize];
        while (stream.ReadAtLeast(blockHeader, BlockHeaderSize, throwOnEndOfStream: false) == BlockHeaderSize)
        {
            List<RecordedFrame>? frames = ReadBlock(stream, blockHeader);
            if (frames is null) yield break;

            foreach (RecordedFrame frame in frames) yield return frame;
        }
    }

    private static List<RecordedFrame>? ReadBlock(Stream stream, byte[] blockHeader)
    {
        int frameCount = BinaryPrimitives.ReadInt32LittleEndian(blockHeader);
        int rawLength = BinaryPrimitives.ReadInt32LittleEndian(blockHeader.AsSpan(4));
        int compressedLength = BinaryPrimitives.ReadInt32LittleEndian(blockHeader.AsSpan(8));
        if (frameCount <= 0 || rawLength <= 0 || compressedLength <= 0) return null;

        var compressed = new byte[compressedLength];
        if (stream.ReadAtLeast(compressed, compressedLength, throwOnEndOfStream: false) < compressedLength) return null;

        var raw = new byte[rawLength];
        if (!BrotliDecoder.TryDecompress(compressed, raw, out int rawWritten) || rawWritten != rawLength) return null;

        try
        {
            return ReadFrames(raw, frameCount);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // the block is shorter than its frame count says
        }
    }

    private static List<RecordedFrame> ReadFrames(ReadOnlySpan<byte> span, int frameCount)
    {
        var frames = new List<RecordedFrame>(frameCount);
        int at = 0;
        for (int i = 0; i < frameCount; i++)
        {
            var info = new FrameInfo(
                TimeMicroseconds: ReadInt64(span, ref at),
                VsyncFrame: (ulong)ReadInt64(span, ref at),
                SecondsSinceVsync: ReadSingle(span, ref at),
                DeviceMask: (ulong)ReadInt64(span, ref at));

            var poses = new List<RecordedPose>(BitOperations.PopCount(info.DeviceMask));
            for (int device = 0; device < FrameRing.MaxDevices; device++)
            {
                if ((info.DeviceMask & (1UL << device)) == 0) continue;

                Vector3 position = ReadVector(span, ref at);
                var rotation = new Quaternion(ReadSingle(span, ref at), ReadSingle(span, ref at), ReadSingle(span, ref at), ReadSingle(span, ref at));
                Vector3 velocity = ReadVector(span, ref at);
                Vector3 angularVelocity = ReadVector(span, ref at);
                short trackingResult = BinaryPrimitives.ReadInt16LittleEndian(span[at..]);
                at += 2;
                byte flags = span[at++];

                poses.Add(new RecordedPose(device, new DevicePose(position, rotation, velocity, angularVelocity,
                    trackingResult, (flags & ValidFlag) != 0, (flags & ConnectedFlag) != 0)));
            }
            frames.Add(new RecordedFrame(info, poses));
        }
        return frames;
    }

    private static long ReadInt64(ReadOnlySpan<byte> span, ref int at)
    {
        long value = BinaryPrimitives.ReadInt64LittleEndian(span[at..]);
        at += 8;
        return value;
    }

    private static float ReadSingle(ReadOnlySpan<byte> span, ref int at)
    {
        float value = BinaryPrimitives.ReadSingleLittleEndian(span[at..]);
        at += 4;
        return value;
    }

    private static Vector3 ReadVector(ReadOnlySpan<byte> span, ref int at) =>
        new(ReadSingle(span, ref at), ReadSingle(span, ref at), ReadSingle(span, ref at));
}

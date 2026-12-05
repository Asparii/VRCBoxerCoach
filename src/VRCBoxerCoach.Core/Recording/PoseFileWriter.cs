using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;

namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// Writes poses.bin. Frames are collected in memory and written in compressed blocks,
/// so a crash loses at most the block that wasn't written yet. The layout is in DESIGN.md §9.4.
/// </summary>
public sealed class PoseFileWriter
{
    private readonly Stream _stream;
    private readonly ArrayBufferWriter<byte> _block = new(256 * 1024);
    private byte[] _compressed = [];

    /// <summary>Writes the file header.</summary>
    public PoseFileWriter(Stream stream)
    {
        _stream = stream;
        Span<byte> header = stackalloc byte[PoseFile.HeaderSize];
        PoseFile.Magic.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], PoseFile.Version);
        _stream.Write(header);
        BytesWritten = header.Length;
    }

    public int BufferedFrames { get; private set; }
    public long BytesWritten { get; private set; }

    /// <summary>
    /// Adds a frame to the current block. <paramref name="posesByDevice"/> is indexed by device number;
    /// only the devices in the frame's mask are saved.
    /// </summary>
    public void AddFrame(FrameInfo info, ReadOnlySpan<DevicePose> posesByDevice)
    {
        int deviceCount = BitOperations.PopCount(info.DeviceMask);
        Span<byte> span = _block.GetSpan(PoseFile.FrameHeaderSize + deviceCount * PoseFile.DeviceSize);
        int at = 0;

        Put(span, ref at, info.TimeMicroseconds);
        Put(span, ref at, (long)info.VsyncFrame);
        Put(span, ref at, info.SecondsSinceVsync);
        Put(span, ref at, (long)info.DeviceMask);

        for (int device = 0; device < FrameRing.MaxDevices; device++)
        {
            if ((info.DeviceMask & (1UL << device)) == 0) continue;

            DevicePose pose = posesByDevice[device];
            Put(span, ref at, pose.Position);
            Put(span, ref at, pose.Rotation.X);
            Put(span, ref at, pose.Rotation.Y);
            Put(span, ref at, pose.Rotation.Z);
            Put(span, ref at, pose.Rotation.W);
            Put(span, ref at, pose.Velocity);
            Put(span, ref at, pose.AngularVelocity);
            BinaryPrimitives.WriteInt16LittleEndian(span[at..], pose.TrackingResult);
            at += 2;
            span[at++] = (byte)((pose.IsValid ? PoseFile.ValidFlag : 0) | (pose.IsConnected ? PoseFile.ConnectedFlag : 0));
        }

        _block.Advance(at);
        BufferedFrames++;
    }

    /// <summary>Compresses the frames added so far and writes them as one block.</summary>
    public void WriteBlock()
    {
        if (BufferedFrames == 0) return;

        ReadOnlySpan<byte> raw = _block.WrittenSpan;
        int maxLength = BrotliEncoder.GetMaxCompressedLength(raw.Length);
        if (_compressed.Length < maxLength) _compressed = new byte[maxLength];
        if (!BrotliEncoder.TryCompress(raw, _compressed, out int compressedLength, PoseFile.BrotliQuality, PoseFile.BrotliWindow))
            throw new InvalidOperationException("Couldn't compress the poses.");

        Span<byte> blockHeader = stackalloc byte[PoseFile.BlockHeaderSize];
        BinaryPrimitives.WriteInt32LittleEndian(blockHeader, BufferedFrames);
        BinaryPrimitives.WriteInt32LittleEndian(blockHeader[4..], raw.Length);
        BinaryPrimitives.WriteInt32LittleEndian(blockHeader[8..], compressedLength);
        _stream.Write(blockHeader);
        _stream.Write(_compressed, 0, compressedLength);
        _stream.Flush();

        BytesWritten += blockHeader.Length + compressedLength;
        _block.ResetWrittenCount();
        BufferedFrames = 0;
    }

    private static void Put(Span<byte> span, ref int at, long value)
    {
        BinaryPrimitives.WriteInt64LittleEndian(span[at..], value);
        at += 8;
    }

    private static void Put(Span<byte> span, ref int at, float value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(span[at..], value);
        at += 4;
    }

    private static void Put(Span<byte> span, ref int at, Vector3 value)
    {
        Put(span, ref at, value.X);
        Put(span, ref at, value.Y);
        Put(span, ref at, value.Z);
    }
}

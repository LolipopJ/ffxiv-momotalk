using System.Buffers.Binary;
using System.Text;

namespace FFXIVMomoTalk.Windows;

internal sealed record AnimatedWebpFrame(
    int OffsetX,
    int OffsetY,
    int Width,
    int Height,
    int DurationMs,
    byte[] StandaloneWebpBytes
);

internal sealed record AnimatedWebpData(
    int CanvasWidth,
    int CanvasHeight,
    IReadOnlyList<AnimatedWebpFrame> Frames,
    int TotalDurationMs
);

internal static class AnimatedWebpParser
{
    public static bool TryParse(byte[] data, out AnimatedWebpData? result) => TryParse(data.AsSpan(), out result);

    public static bool TryParse(ReadOnlySpan<byte> data, out AnimatedWebpData? result)
    {
        result = null;
        if (data.Length < 12 || !data[..4].SequenceEqual("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return false;
        }

        var canvasW = 0;
        var canvasH = 0;
        var frames = new List<AnimatedWebpFrame>();
        var pos = 12;

        while (pos + 8 <= data.Length)
        {
            var fourcc = data.Slice(pos, 4);
            var chunkLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(pos + 4, 4));
            var payloadStart = pos + 8;
            if (chunkLen < 0 || payloadStart + chunkLen > data.Length)
                break;

            var payload = data.Slice(payloadStart, chunkLen);
            if (fourcc.SequenceEqual("VP8X"u8) && payload.Length >= 10)
            {
                canvasW = ReadUInt24(payload.Slice(4, 3)) + 1;
                canvasH = ReadUInt24(payload.Slice(7, 3)) + 1;
            }
            else if (fourcc.SequenceEqual("ANMF"u8) && payload.Length > 16)
            {
                var offsetX = ReadUInt24(payload.Slice(0, 3)) * 2;
                var offsetY = ReadUInt24(payload.Slice(3, 3)) * 2;
                var frameW = ReadUInt24(payload.Slice(6, 3)) + 1;
                var frameH = ReadUInt24(payload.Slice(9, 3)) + 1;
                var durationMs = Math.Max(20, ReadUInt24(payload.Slice(12, 3)));
                var subPayload = payload[16..];
                var standalone = BuildStandaloneWebp(frameW, frameH, subPayload);
                frames.Add(new AnimatedWebpFrame(offsetX, offsetY, frameW, frameH, durationMs, standalone));
            }

            pos = payloadStart + chunkLen + (chunkLen & 1);
        }

        if (frames.Count <= 1 || canvasW <= 0 || canvasH <= 0)
            return false;

        var totalMs = 0;
        foreach (var frame in frames)
            totalMs += frame.DurationMs;

        result = new AnimatedWebpData(canvasW, canvasH, frames, Math.Max(1, totalMs));
        return true;
    }

    public static int GetFrameIndexAt(AnimatedWebpData data, double elapsedSeconds)
    {
        if (data.Frames.Count <= 1)
            return 0;

        var elapsedMs = (long)(elapsedSeconds * 1000.0) % data.TotalDurationMs;
        if (elapsedMs < 0)
            elapsedMs += data.TotalDurationMs;

        var acc = 0L;
        for (var i = 0; i < data.Frames.Count; i++)
        {
            acc += data.Frames[i].DurationMs;
            if (elapsedMs < acc)
                return i;
        }

        return data.Frames.Count - 1;
    }

    private static byte[] BuildStandaloneWebp(int width, int height, ReadOnlySpan<byte> subPayload)
    {
        var needsVp8X = subPayload.Length >= 4 && subPayload[..4].SequenceEqual("ALPH"u8);
        var vp8xChunkSize = needsVp8X ? 18 : 0;
        var paddedSubLen = subPayload.Length + (subPayload.Length & 1);
        var riffPayloadSize = 4 + vp8xChunkSize + paddedSubLen;
        var output = new byte[8 + riffPayloadSize];

        "RIFF"u8.CopyTo(output.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(4, 4), (uint)riffPayloadSize);
        "WEBP"u8.CopyTo(output.AsSpan(8, 4));

        var writePos = 12;
        if (needsVp8X)
        {
            "VP8X"u8.CopyTo(output.AsSpan(writePos, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(writePos + 4, 4), 10);
            output[writePos + 8] = 0x10; // Alpha flag
            WriteUInt24(output.AsSpan(writePos + 12, 3), width - 1);
            WriteUInt24(output.AsSpan(writePos + 15, 3), height - 1);
            writePos += 18;
        }

        subPayload.CopyTo(output.AsSpan(writePos));
        return output;
    }

    private static int ReadUInt24(ReadOnlySpan<byte> span) => span[0] | (span[1] << 8) | (span[2] << 16);

    private static void WriteUInt24(Span<byte> span, int value)
    {
        span[0] = (byte)(value & 0xFF);
        span[1] = (byte)((value >> 8) & 0xFF);
        span[2] = (byte)((value >> 16) & 0xFF);
    }
}

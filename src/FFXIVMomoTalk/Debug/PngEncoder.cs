#if DEBUG
using System.Buffers.Binary;
using System.IO.Compression;

namespace FFXIVMomoTalk.Debug;

internal static class PngEncoder
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void ApplyRoundedCornersAlpha(byte[] rgba, int width, int height, float cornerRadiusPx)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length != checked(width * height * 4))
            throw new ArgumentException("RGBA buffer length does not match image dimensions.", nameof(rgba));

        var radius = Math.Clamp(cornerRadiusPx, 0f, MathF.Min(width, height) * 0.5f);
        if (radius <= 0f)
            return;

        var span = Math.Min((int)MathF.Ceiling(radius) + 1, Math.Min(width, height));
        var rowStride = width * 4;

        ApplyCornerBox(rgba, rowStride, width, height, radius, 0, span, 0, span);
        ApplyCornerBox(rgba, rowStride, width, height, radius, width - span, width, 0, span);
        ApplyCornerBox(rgba, rowStride, width, height, radius, 0, span, height - span, height);
        ApplyCornerBox(rgba, rowStride, width, height, radius, width - span, width, height - span, height);
    }

    public static byte[] EncodeRgba(ReadOnlySpan<byte> rgba, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length != checked(width * height * 4))
            throw new ArgumentException("RGBA buffer length does not match image dimensions.", nameof(rgba));

        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(0, 4), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4, 4), (uint)height);
        ihdr[8] = 8; // Bit depth
        ihdr[9] = 6; // Color type: RGBA
        ihdr[10] = 0; // Compression: deflate
        ihdr[11] = 0; // Filter: adaptive
        ihdr[12] = 0; // Interlace: none

        byte[] idat;
        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                var rowStride = width * 4;
                Span<byte> filterByte = [0];
                for (var y = 0; y < height; y++)
                {
                    zlib.Write(filterByte);
                    zlib.Write(rgba.Slice(y * rowStride, rowStride));
                }
            }

            idat = compressed.ToArray();
        }

        using var output = new MemoryStream(PngSignature.Length + 25 + idat.Length + 12 + 12);
        output.Write(PngSignature);
        WriteChunk(output, "IHDR"u8, ihdr);
        WriteChunk(output, "IDAT"u8, idat);
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static void ApplyCornerBox(
        byte[] rgba,
        int rowStride,
        int width,
        int height,
        float radius,
        int xStart,
        int xEnd,
        int yStart,
        int yEnd
    )
    {
        for (var y = yStart; y < yEnd; y++)
        {
            var py = y + 0.5f;
            float dy;
            if (py < radius)
                dy = radius - py;
            else if (py > height - radius)
                dy = py - (height - radius);
            else
                continue;

            var rowOffset = y * rowStride;
            for (var x = xStart; x < xEnd; x++)
            {
                var px = x + 0.5f;
                float dx;
                if (px < radius)
                    dx = radius - px;
                else if (px > width - radius)
                    dx = px - (width - radius);
                else
                    continue;

                var distance = MathF.Sqrt(dx * dx + dy * dy) - radius;
                var coverage = Math.Clamp(0.5f - distance, 0f, 1f);
                var offset = rowOffset + x * 4;
                var alpha = (byte)MathF.Round(rgba[offset + 3] * coverage);
                rgba[offset + 3] = alpha;
                if (alpha == 0)
                {
                    rgba[offset] = 0;
                    rgba[offset + 1] = 0;
                    rgba[offset + 2] = 0;
                }
            }
        }
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> header = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)data.Length);
        output.Write(header);
        output.Write(type);
        output.Write(data);

        var crc = UpdateCrc(0xFFFFFFFFu, type);
        crc = UpdateCrc(crc, data);
        BinaryPrimitives.WriteUInt32BigEndian(header, crc ^ 0xFFFFFFFFu);
        output.Write(header);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }
}
#endif

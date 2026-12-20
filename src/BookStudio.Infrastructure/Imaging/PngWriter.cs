using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Writes 8-bit greyscale PNG files (the format of every cleaned colouring page) and RGB ones,
/// including the pHYs chunk so PDF tools and KDP see the 300 DPI resolution.</summary>
public static class PngWriter
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static byte[] WriteGrey(int width, int height, byte[] pixels, int dpi) => Write(width, height, pixels, 1, dpi);

    /// <summary>Writes an RGB picture: three bytes (red, green, blue) per pixel, row by row.</summary>
    public static byte[] WriteRgb(int width, int height, byte[] rgb, int dpi) => Write(width, height, rgb, 3, dpi);

    /// <summary>Writes an RGBA picture: four bytes (red, green, blue, alpha) per pixel, row by row.</summary>
    public static byte[] WriteRgba(int width, int height, byte[] rgba, int dpi) => Write(width, height, rgba, 4, dpi);

    private static byte[] Write(int width, int height, byte[] pixels, int channels, int dpi)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bit depth
        header[9] = (byte)(channels switch { 4 => 6, 3 => 2, _ => 0 }); // RGBA, RGB or greyscale
        WriteChunk(output, "IHDR", header);

        var pixelsPerMetre = (int)Math.Round(dpi / 0.0254);
        var phys = new byte[9];
        BinaryPrimitives.WriteInt32BigEndian(phys, pixelsPerMetre);
        BinaryPrimitives.WriteInt32BigEndian(phys.AsSpan(4), pixelsPerMetre);
        phys[8] = 1; // metres
        WriteChunk(output, "pHYs", phys);

        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                // Each row starts with filter type 1 (Sub), which compresses line art well.
                var stride = width * channels;
                var row = new byte[stride + 1];
                for (var y = 0; y < height; y++)
                {
                    row[0] = 1;
                    var start = y * stride;
                    for (var x = 0; x < stride; x++)
                    {
                        var left = x < channels ? 0 : pixels[start + x - channels];
                        row[x + 1] = (byte)(pixels[start + x] - left);
                    }

                    zlib.Write(row);
                }
            }

            WriteChunk(output, "IDAT", compressed.ToArray());
        }

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        var crc = Crc(typeBytes, data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        output.Write(crcBytes);
    }

    private static uint Crc(byte[] type, byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in type)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        foreach (var b in data)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}

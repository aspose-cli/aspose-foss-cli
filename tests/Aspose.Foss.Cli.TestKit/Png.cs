using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>Pictures written by hand, so that no fixture file lives in the repository.</summary>
public static class Png
{
    /// <summary>A red picture of this size: an 8-bit RGB image in one IDAT chunk.</summary>
    public static byte[] Red(int width, int height)
    {
        byte[] row = [0, .. Enumerable.Repeat<byte[]>([200, 30, 30], width).SelectMany(pixel => pixel)];
        using var pixels = new MemoryStream();
        using (var zlib = new ZLibStream(pixels, CompressionLevel.Optimal, leaveOpen: true))
        {
            Enumerable.Range(0, height).ToList().ForEach(_ => zlib.Write(row));
        }

        return
        [
            137, 80, 78, 71, 13, 10, 26, 10,
            .. Chunk("IHDR", [.. BigEndian((uint)width), .. BigEndian((uint)height), 8, 2, 0, 0, 0]),
            .. Chunk("IDAT", pixels.ToArray()),
            .. Chunk("IEND", []),
        ];
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        byte[] typed = [.. Encoding.ASCII.GetBytes(type), .. data];
        return [.. BigEndian((uint)data.Length), .. typed, .. BigEndian(Crc32(typed))];
    }

    private static byte[] BigEndian(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    private static uint Crc32(byte[] bytes)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }
}

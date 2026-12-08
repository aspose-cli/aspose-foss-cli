using System.IO.Compression;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>Small images written byte by byte, so no fixture file lives in the repository.</summary>
internal static class Images
{
    private static readonly Lazy<string> Shared = new(() =>
    {
        string path = Path.Combine(Path.GetTempPath(), "aspose-foss-tests", "cells-picture.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Png(2, 3));
        return path;
    });

    /// <summary>A PNG at a fixed path that lives as long as the test run, for ops written as data.</summary>
    public static string SharedPng => Shared.Value;

    /// <summary>A red RGB PNG of the given size.</summary>
    public static byte[] Png(int width, int height)
    {
        byte[] row = [0, .. Enumerable.Range(0, width).SelectMany(_ => new byte[] { 255, 0, 0 })];
        byte[] pixels = [.. Enumerable.Range(0, height).SelectMany(_ => row)];
        using var stream = new MemoryStream();
        stream.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(stream, "IHDR", [.. BigEndian(width), .. BigEndian(height), 8, 2, 0, 0, 0]);
        Chunk(stream, "IDAT", Zlib(pixels));
        Chunk(stream, "IEND", []);
        return stream.ToArray();
    }

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        byte[] typed = [.. type.Select(c => (byte)c), .. data];
        stream.Write(BigEndian(data.Length));
        stream.Write(typed);
        stream.Write(BigEndian((int)Crc32(typed)));
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }

    private static byte[] Zlib(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    private static byte[] BigEndian(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}

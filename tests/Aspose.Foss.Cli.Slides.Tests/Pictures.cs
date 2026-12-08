namespace Aspose.Foss.Cli.Slides.Tests;

/// <summary>Small, valid pictures of each format the contract names, made in the test so that no sample file is needed.</summary>
internal static class Pictures
{
    /// <summary>A grey baseline JPEG of this size: every block holds only a zero DC coefficient, so one one-bit code each suffices.</summary>
    public static byte[] Jpeg(int width, int height)
    {
        int blocks = (width + 7) / 8 * ((height + 7) / 8);
        var bits = new List<bool>();
        for (int i = 0; i < blocks; i++)
        {
            bits.AddRange([false, false]);
        }

        while (bits.Count % 8 != 0)
        {
            bits.Add(true);
        }

        byte[] scan = [.. bits.Chunk(8).Select(octet => (byte)octet.Aggregate(0, (value, bit) => value << 1 | (bit ? 1 : 0)))];
        byte[] oneCode = [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        return [
            0xFF, 0xD8,
            0xFF, 0xDB, 0x00, 0x43, 0x00, .. Enumerable.Repeat((byte)1, 64),
            0xFF, 0xC0, 0x00, 0x0B, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x01, 0x01, 0x11, 0x00,
            0xFF, 0xC4, 0x00, 0x14, 0x00, .. oneCode,
            0xFF, 0xC4, 0x00, 0x14, 0x10, .. oneCode,
            0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
            .. scan,
            0xFF, 0xD9,
        ];
    }

    /// <summary>A one-pixel GIF.</summary>
    public static byte[] Gif() =>
    [
        .. "GIF89a"u8, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00,
        0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44, 0x01, 0x00, 0x3B,
    ];

    /// <summary>A 24-bit BMP of this size.</summary>
    public static byte[] Bmp(int width, int height)
    {
        int stride = (width * 3 + 3) / 4 * 4;
        int size = 54 + stride * height;
        var bmp = new byte[size];
        "BM"u8.CopyTo(bmp);
        BitConverter.GetBytes(size).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(width).CopyTo(bmp, 18);
        BitConverter.GetBytes(height).CopyTo(bmp, 22);
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)24).CopyTo(bmp, 28);
        Array.Fill(bmp, (byte)0x7F, 54, size - 54);
        return bmp;
    }
}

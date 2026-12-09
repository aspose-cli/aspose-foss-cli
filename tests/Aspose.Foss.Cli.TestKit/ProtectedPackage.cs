using System.Buffers.Binary;
using System.Text;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// What Office writes for a password-protected package: not a zip but an OLE compound file holding
/// the streams EncryptionInfo and EncryptedPackage. The encryption itself is left out; no reader
/// gets past the container.
/// </summary>
public static class ProtectedPackage
{
    private const int Sector = 512, StreamSectors = 8;
    private const uint Free = 0xFFFFFFFF, EndOfChain = 0xFFFFFFFE, FatSector = 0xFFFFFFFD, NoStream = 0xFFFFFFFF;

    public static string Write(string path)
    {
        // Sector 0 is the FAT, 1 the directory, then each stream in 8 sectors: 4096 bytes is the
        // mini stream cutoff, so the streams live in ordinary sectors and no mini stream is needed.
        var file = new byte[Sector * (3 + (2 * StreamSectors))];
        Span<byte> header = file.AsSpan(0, Sector);
        new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }.CopyTo(header);
        U16(header, 0x18, 0x3E);
        U16(header, 0x1A, 3);
        U16(header, 0x1C, 0xFFFE);
        U16(header, 0x1E, 9);
        U16(header, 0x20, 6);
        U32(header, 0x2C, 1);
        U32(header, 0x30, 1);
        U32(header, 0x38, 4096);
        U32(header, 0x3C, EndOfChain);
        U32(header, 0x44, EndOfChain);
        for (int index = 1; index < 109; index++)
        {
            U32(header, 0x4C + (4 * index), Free);
        }

        Span<byte> fat = SectorAt(file, 0);
        fat.Fill(0xFF);
        U32(fat, 0, FatSector);
        U32(fat, 4, EndOfChain);
        for (int sector = 2; sector < 2 + (2 * StreamSectors); sector++)
        {
            U32(fat, 4 * sector, (sector - 1) % StreamSectors == 0 ? EndOfChain : (uint)sector + 1);
        }

        Span<byte> directory = SectorAt(file, 1);
        Entry(directory, 0, "Root Entry", type: 5, child: 1, right: NoStream, start: EndOfChain, size: 0);
        Entry(directory, 1, "EncryptionInfo", type: 2, child: NoStream, right: 2, start: 2, size: StreamSectors * Sector);
        Entry(directory, 2, "EncryptedPackage", type: 2, child: NoStream, right: NoStream, start: 2 + StreamSectors, size: StreamSectors * Sector);
        Entry(directory, 3, "", type: 0, child: NoStream, right: NoStream, start: 0, size: 0);

        // Agile encryption, version 4.4, as Office 2010 and later write it.
        Span<byte> info = SectorAt(file, 2);
        new byte[] { 4, 0, 4, 0, 0x40, 0, 0, 0 }.CopyTo(info);
        Encoding.UTF8.GetBytes("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><encryption xmlns="http://schemas.microsoft.com/office/2006/encryption"/>""").CopyTo(info[8..]);
        Span<byte> package = SectorAt(file, 2 + StreamSectors);
        BinaryPrimitives.WriteUInt64LittleEndian(package, 1000);
        new Random(4711).NextBytes(package.Slice(8, (StreamSectors * Sector) - 8));

        File.WriteAllBytes(path, file);
        return path;
    }

    private static Span<byte> SectorAt(byte[] file, int sector) => file.AsSpan(Sector * (sector + 1), sector < 2 ? Sector : StreamSectors * Sector);

    private static void Entry(Span<byte> directory, int index, string name, byte type, uint child, uint right, uint start, uint size)
    {
        Span<byte> entry = directory.Slice(128 * index, 128);
        Encoding.Unicode.GetBytes(name).CopyTo(entry);
        U16(entry, 0x40, (ushort)(name.Length == 0 ? 0 : (name.Length + 1) * 2));
        entry[0x42] = type;
        entry[0x43] = type == 0 ? (byte)0 : (byte)1;
        U32(entry, 0x44, NoStream);
        U32(entry, 0x48, right);
        U32(entry, 0x4C, child);
        U32(entry, 0x74, start);
        U32(entry, 0x78, size);
    }

    private static void U16(Span<byte> bytes, int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes[offset..], value);

    private static void U32(Span<byte> bytes, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes[offset..], value);
}

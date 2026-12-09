using System.IO.Compression;
using System.Text;

namespace Aspose.Foss.Cli.Pdf.Tests;

/// <summary>
/// Writes a PDF from objects given in PDF syntax, for what the engine's API does not build: references
/// to files and addresses outside the document, and content whose exact bytes a test must know.
/// Object 1 is the catalog; the cross-reference table is computed.
/// </summary>
internal sealed class RawPdf
{
    private readonly SortedDictionary<int, byte[]> objects = [];

    public RawPdf Object(int number, string body) => Object(number, Encoding.Latin1.GetBytes(body));

    public RawPdf Stream(int number, string dictionary, byte[] data) =>
        Object(number, [.. Encoding.Latin1.GetBytes($"<< {dictionary} /Length {data.Length} >>\nstream\n"), .. data, .. Encoding.Latin1.GetBytes("\nendstream")]);

    public RawPdf Stream(int number, string dictionary, string content) => Stream(number, dictionary, Encoding.Latin1.GetBytes(content));

    private RawPdf Object(int number, byte[] body)
    {
        objects[number] = body;
        return this;
    }

    /// <param name="path">The file to write.</param>
    /// <param name="trailer">Entries of the trailer besides the catalog and the size.</param>
    public string Save(string path, string trailer = "")
    {
        using var file = new MemoryStream();
        Write(file, "%PDF-1.7\n%âãÏÓ\n");
        int size = objects.Keys.Max() + 1;
        var offsets = new long[size];
        foreach ((int number, byte[] body) in objects)
        {
            offsets[number] = file.Position;
            Write(file, $"{number} 0 obj\n");
            file.Write(body);
            Write(file, "\nendobj\n");
        }

        long xref = file.Position;
        Write(file, $"xref\n0 {size}\n0000000000 65535 f \n");
        for (int number = 1; number < size; number++)
        {
            Write(file, objects.ContainsKey(number) ? $"{offsets[number]:D10} 00000 n \n" : "0000000000 65535 f \n");
        }

        Write(file, $"trailer\n<< /Size {size} /Root 1 0 R {trailer} >>\nstartxref\n{xref}\n%%EOF\n");
        File.WriteAllBytes(path, file.ToArray());
        return path;
    }

    /// <summary>A PDF literal string holding the text, with backslashes and parentheses escaped.</summary>
    public static string Literal(string text) => "(" + text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + ")";

    /// <summary>Every stream of a PDF file as stored and, where it inflates, inflated, so that a test can look for bytes in any of them.</summary>
    public static IEnumerable<byte[]> Streams(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        int position = 0;
        while ((position = IndexOf(bytes, "stream"u8, position)) >= 0)
        {
            int start = position + "stream".Length;
            start += bytes[start] == '\r' ? 2 : 1;
            int end = IndexOf(bytes, "endstream"u8, start);
            if (end < 0)
            {
                yield break;
            }

            byte[] stored = bytes[start..end];
            yield return stored;
            if (Inflate(stored) is byte[] inflated)
            {
                yield return inflated;
            }

            position = end + "endstream".Length;
        }
    }

    /// <summary>
    /// Whether the file holds the text, as written or as hexadecimal codes, one or two bytes a letter: in any object,
    /// whether anything refers to it or not, and in any stream, stored or inflated.
    /// </summary>
    public static bool Holds(string path, string text)
    {
        byte[][] plain = [Encoding.ASCII.GetBytes(text), Encoding.BigEndianUnicode.GetBytes(text)];
        byte[][] codes = [.. plain, .. plain.Select(bytes => Encoding.ASCII.GetBytes(Convert.ToHexString(bytes))), .. plain.Select(bytes => Encoding.ASCII.GetBytes(Convert.ToHexStringLower(bytes)))];
        return Streams(path).Prepend(File.ReadAllBytes(path)).Any(place => codes.Any(code => IndexOf(place, code) >= 0));
    }

    public static int IndexOf(byte[] haystack, ReadOnlySpan<byte> needle, int from = 0)
    {
        int found = haystack.AsSpan(from).IndexOf(needle);
        return found < 0 ? -1 : from + found;
    }

    private static byte[]? Inflate(byte[] data)
    {
        try
        {
            using var inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
            using var inflated = new MemoryStream();
            inflater.CopyTo(inflated);
            return inflated.ToArray();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static void Write(Stream file, string text) => file.Write(Encoding.Latin1.GetBytes(text));
}

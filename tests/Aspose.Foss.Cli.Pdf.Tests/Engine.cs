using System.Buffers.Binary;
using Aspose.Pdf;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf.Tests;

/// <summary>One page of a fixture: a line of text near its top left corner, on a page of this size.</summary>
internal sealed record PageSpec(string Text, double Width = 612, double Height = 792);

/// <summary>Makes fixtures and reads saved files with the engine's own API, so that the CLI is not the only witness.</summary>
internal static class Engine
{
    public const double TextX = 72;
    public const double TextFromTop = 100;

    /// <summary>A PDF with one page per text, each of the default size.</summary>
    public static string Make(string path, params string[] pageTexts) => Make(path, [.. pageTexts.Select(text => new PageSpec(text))]);

    public static string Make(string path, IReadOnlyList<PageSpec> pages, string? password = null, Action<Document>? also = null)
    {
        using var document = new Document();
        foreach (PageSpec spec in pages)
        {
            Page page = document.Pages.Add(spec.Width, spec.Height);
            var fragment = new TextFragment(spec.Text) { Position = new Position(TextX, spec.Height - TextFromTop) };
            new TextBuilder(page).AppendText(fragment);
        }

        also?.Invoke(document);
        if (password is not null)
        {
            document.Encrypt(password, password + "-owner");
        }

        document.Save(path);
        return path;
    }

    public static Document Open(string path, string? password = null) => password is null ? new Document(path) : new Document(path, password);

    /// <summary>The text of each page, in page order, trimmed.</summary>
    public static string[] PageTexts(string path, string? password = null)
    {
        using Document document = Open(path, password);
        return [.. Enumerable.Range(1, document.Pages.Count).Select(number =>
        {
            var absorber = new TextAbsorber();
            document.Pages[number].Accept(absorber);
            return absorber.Text.Trim();
        })];
    }

    /// <summary>Every place the engine's own search finds the phrase: the page number and the rectangle.</summary>
    public static (int Page, Rectangle Rect)[] Find(string path, string phrase, string? password = null)
    {
        using Document document = Open(path, password);
        var absorber = new TextFragmentAbsorber(phrase);
        document.Pages.Accept(absorber);
        return [.. absorber.TextFragments.Select(fragment => (fragment.Page!.Number, fragment.Rectangle!))];
    }

    /// <summary>Whether the file opens with no password, which an encrypted file with an open password does not.</summary>
    public static bool OpensWithoutPassword(string path)
    {
        try
        {
            using var document = new Document(path);
            _ = document.Pages.Count;
            return true;
        }
        catch (InvalidPasswordException)
        {
            return false;
        }
    }

    /// <summary>The pixel size of a PNG file, from its header; throws when the file is not a PNG.</summary>
    public static (int Width, int Height) PngSize(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), $"{path} is not a PNG");
        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }

    /// <summary>The pixel size of a JPEG file, from its first start-of-frame segment; throws when the file is not a JPEG.</summary>
    public static (int Width, int Height) JpegSize(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes is [0xFF, 0xD8, 0xFF, ..], $"{path} is not a JPEG");
        int position = 2;
        while (position + 9 < bytes.Length)
        {
            byte marker = bytes[position + 1];
            int length = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(position + 2));
            bool startOfFrame = marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC;
            if (startOfFrame)
            {
                return (BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(position + 7)), BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(position + 5)));
            }

            position += 2 + length;
        }

        throw new InvalidDataException($"{path} has no start-of-frame segment");
    }
}

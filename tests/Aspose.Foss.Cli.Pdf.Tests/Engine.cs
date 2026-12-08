using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;
using Aspose.Pdf.Forms;
using Aspose.Pdf.Operators;
using Aspose.Pdf.Security;
using Aspose.Pdf.Text;
using SkiaSharp;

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

    /// <summary>
    /// Two pages and one of every kind the table lists, with known values: document information, a note
    /// and a link on page 1, a highlight on page 2, a text box, a check box and a drop-down, a bookmark
    /// with a child and a second one, and an attachment.
    /// </summary>
    public static string Rich(string path) => Make(path, [new PageSpec("Alpha page"), new PageSpec("Beta page")], also: document =>
    {
        document.Info.Title = "Rich title";
        document.Info.Author = "Ann Lee";
        document.Info.Subject = "Rich subject";
        document.Info.Keywords = "one, two";
        document.Info.Creator = "Test maker";

        Page first = document.Pages[1];
        first.Annotations.AddTextAnnotation(new Rectangle(400, 700, 420, 720), "Note one", title: "Reviewer");
        first.Annotations.AddLinkAnnotation(new Rectangle(72, 600, 200, 620), "https://example.invalid/page");
        document.Pages[2].Annotations.AddHighlightAnnotation(new Rectangle(72, 680, 200, 700), [1, 1, 0]);

        document.Form.Add(new TextBoxField(first, new Rectangle(72, 500, 272, 520)) { PartialName = "name", Value = "Ann" }, 1);
        document.Form.Add(new CheckboxField(first, new Rectangle(72, 460, 92, 480)) { PartialName = "agree" }, 1);
        var color = new ComboBoxField(first, new Rectangle(72, 420, 272, 440)) { PartialName = "color" };
        color.AddOption("Red");
        color.AddOption("Green");
        color.AddOption("Blue");
        document.Form.Add(color, 1);
        color.Value = "Green";

        OutlineItemCollection chapter = Bookmark(document, "Chapter 1", 1);
        chapter.Add(Bookmark(document, "Section 1.1", 2));
        document.Outlines.Add(chapter);
        document.Outlines.Add(Bookmark(document, "Chapter 2", 2));

        document.EmbeddedFiles.Add(new FileSpecification(new MemoryStream(AttachmentBytes), "notes.txt", "Meeting notes"));
    });

    public static readonly byte[] AttachmentBytes = "attached bytes\n"u8.ToArray();

    private static OutlineItemCollection Bookmark(Document document, string title, int page) =>
        new(document.Outlines) { Title = title, Destination = new FitExplicitDestination(document.Pages[page]) };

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

    /// <summary>How many times pictures are drawn on each page, in page order.</summary>
    public static int[] PicturesPerPage(string path, string? password = null)
    {
        using Document document = Open(path, password);
        return [.. Enumerable.Range(1, document.Pages.Count).Select(number =>
        {
            var absorber = new ImagePlacementAbsorber();
            absorber.Visit(document.Pages[number]);
            return absorber.ImagePlacements.Count;
        })];
    }

    /// <summary>The pixels of the one picture drawn on page 1, row by row from its top.</summary>
    public static SKColor[] PicturePixels(string path)
    {
        using Document document = Open(path);
        var absorber = new ImagePlacementAbsorber();
        absorber.Visit(document.Pages[1]);
        using SKBitmap picture = SKBitmap.Decode(Assert.Single(absorber.ImagePlacements).Image!.ToPng());
        return picture.Pixels;
    }

    /// <summary>The points of the paths page 1 draws: two opposite corners of a rectangle, and every point a line starts or ends at.</summary>
    public static (double X, double Y)[] PathPoints(string path)
    {
        using Document document = Open(path);
        return [.. document.Pages[1].Contents.SelectMany<Aspose.Pdf.Operator, (double, double)>(item => item switch
        {
            Re box => [(box.X, box.Y), (box.X + box.Width, box.Y + box.Height)],
            MoveTo start => [(start.X, start.Y)],
            LineTo end => [(end.X, end.Y)],
            _ => [],
        })];
    }

    public static string[] FieldNames(string path)
    {
        using Document document = Open(path);
        return [.. document.Form.Fields.Select(field => field.FullName!)];
    }

    /// <summary>A self-signed certificate with its RSA key as a PKCS #12 file, protected by the password when one is given.</summary>
    public static string Certificate(string path, string? password, string subject = "CN=Test Signer")
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        File.WriteAllBytes(path, password is null ? certificate.Export(X509ContentType.Pkcs12) : certificate.Export(X509ContentType.Pkcs12, password));
        return path;
    }

    /// <summary>Signs with the engine itself, so that a read of the signature is not checked against the CLI's own sign.</summary>
    public static string SignWithEngine(string input, string output, string certificate, string password, SignatureOptions options)
    {
        File.WriteAllBytes(output, PdfSigner.Sign(File.ReadAllBytes(input), PdfCertificate.FromPfx(certificate, password), options));
        return output;
    }

    /// <summary>Whether the engine verifies the named signature of the file.</summary>
    public static bool Verifies(string path, string name, string? password = null) => PdfSigner.Verify(File.ReadAllBytes(path), name, password);

    /// <summary>A PNG of one colour, written by hand: an 8-bit RGB image in one IDAT chunk.</summary>
    public static string Png(string path, int width, int height)
    {
        byte[] row = [0, .. Enumerable.Repeat<byte[]>([200, 30, 30], width).SelectMany(pixel => pixel)];
        using var data = new MemoryStream();
        using (var deflater = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true))
        {
            Enumerable.Range(0, height).ToList().ForEach(_ => deflater.Write(row));
        }

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 2;
        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", data.ToArray());
        Chunk(png, "IEND", []);
        File.WriteAllBytes(path, png.ToArray());
        return path;
    }

    private static void Chunk(Stream png, string type, byte[] data)
    {
        byte[] typed = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
        var number = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        png.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typed));
        png.Write(number);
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

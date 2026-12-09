using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using SkiaSharp;

namespace Aspose.Foss.Cli.Pdf.Tests;

// The promise of SECURITY.md on erasing: redact_area takes content off a page, and the file can still hold it;
// a new PDF made from pictures of the redacted pages holds those pixels and nothing else of the old file.
public class ErasedFileTests
{
    [Theory]
    [InlineData("a flattened field beside an unchecked box")]
    [InlineData("a form and a picture in the resources of two pages")]
    [InlineData("a tagged link on a turned and cropped page")]
    [InlineData("a title, a bookmark and an attachment")]
    public void A_pdf_made_from_pictures_of_the_redacted_pages_looks_like_them_and_holds_nothing_of_what_the_redacted_file_still_holds(string content)
    {
        using var workspace = new Workspace();
        string input = workspace.PathOf("in.pdf"), redacted = workspace.PathOf("redacted.pdf"), erased = workspace.PathOf("erased.pdf");
        (_, string[] ops) = content switch
        {
            "a flattened field beside an unchecked box" => (Samples.FilledForm(input), new[] { """{"do": "flatten_form"}""", Redaction(1, "72 600 272 620") }),
            "a form and a picture in the resources of two pages" => (Samples.SharedDrawings(input, inherited: true), [Redaction(1, "60 390 520 780"), Redaction(2, "60 390 520 780")]),
            "a tagged link on a turned and cropped page" => (Samples.TaggedLink(input), [Redaction(1, "690 300 720 450")]),
            _ => (Samples.SecretBesideThePage(input), [Redaction(1, "60 690 300 720")]),
        };
        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", $$"""{"ops": [{{string.Join(", ", ops)}}]}""", "--out", redacted));
        Assert.DoesNotContain("TOPSECRET", string.Concat(Engine.PageTexts(redacted)));
        // Why a redacted file is not enough. When the engine stops leaving the content in it, this line goes.
        Assert.True(Holds(redacted), "the redacted file does not hold the content any more");

        string[] pictures = Render(redacted, workspace.PathOf("pages"));
        (double Width, double Height)[] sizes = [.. Rects(redacted).Select(rect => (rect[2] - rect[0], rect[3] - rect[1]))];
        Expect.Success(Cli.Run("pdf", "create", "--ops", JsonSerializer.Serialize(new
        {
            ops = sizes.Index().SelectMany(page => new object[]
            {
                new { add = "page", @in = "document", args = new { width = page.Item.Width, height = page.Item.Height } },
                new { @do = "stamp_image", args = new { page = $"page/{page.Index + 1}", image = pictures[page.Index], x = 0, y = 0, width = page.Item.Width, height = page.Item.Height } },
            }),
        }), "--out", erased));

        Assert.False(Holds(erased), "the new file holds the redacted content");
        Assert.Equal(["document", .. sizes.Select(_ => "page")], Read(erased).Select(item => (string?)item["kind"]));
        Assert.Equal(sizes.Select(size => new[] { 0, 0, size.Width, size.Height }), Rects(erased));
        Assert.All(pictures.Zip(Render(erased, workspace.PathOf("again"))), page => Assert.True(SamePixels(page.First, page.Second), $"{page.Second} differs from {page.First}"));
    }

    /// <summary>Whether a file holds the secret line anywhere, or pixels of the noise picture as it was stored.</summary>
    private static bool Holds(string file) => RawPdf.Holds(file, "TOPSECRET") || Samples.HoldsNoise(file, 150, 50);

    private static string[] Render(string file, string pictures) =>
        [.. Cli.Objects(Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--dpi", "200", "--out-dir", pictures))["outputs"]).Select(picture => (string)picture["path"]!)];

    private static JsonObject[] Read(string file) => Cli.Objects(Expect.Success(Cli.Run("pdf", "read", file))["objects"]);

    /// <summary>The <c>rect</c> of each page: left, bottom, right, top.</summary>
    private static double[][] Rects(string file) =>
        [.. Read(file).Where(item => (string?)item["kind"] == "page").Select(page => ((string)page["props"]!["rect"]!).Split(' ').Select(number => double.Parse(number, CultureInfo.InvariantCulture)).ToArray())];

    /// <summary>Whether two pictures are the same: they can be, because every page here is a whole number of pixels wide and high at 200 dpi.</summary>
    private static bool SamePixels(string first, string second)
    {
        using SKBitmap one = SKBitmap.Decode(first), other = SKBitmap.Decode(second);
        return (one.Width, one.Height) == (other.Width, other.Height) && one.GetPixelSpan().SequenceEqual(other.GetPixelSpan());
    }

    private static string Redaction(int page, string rect) => $$$"""{"do": "redact_area", "args": {"page": "page/{{{page}}}", "rect": "{{{rect}}}"}}""";
}

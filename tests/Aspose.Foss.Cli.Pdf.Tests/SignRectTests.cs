using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// A visible signature has to be seen: a box that leaves the part of the page a viewer shows is refused.
public sealed class SignRectTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string certificate;

    public SignRectTests() => certificate = workspace.Write("signer.pfx", Certificates.Pfx(null));

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("700 100 800 150")]
    [InlineData("500 100 700 150")]
    [InlineData("100 750 300 800")]
    public void A_rect_partly_or_wholly_outside_the_pages_rect_is_OPTION_INVALID_and_writes_nothing(string rect)
    {
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        Assert.Equal("0 0 612 792", PageRect(input, 1));
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Sign(input, output, "--rect", rect), "OPTION_INVALID", 2);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void The_rect_is_held_to_the_rect_of_the_page_given()
    {
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Large"), new PageSpec("Small", 300, 300)]);
        string onSmall = workspace.PathOf("small.pdf");

        Expect.Failure(Sign(input, onSmall, "--page", "2", "--rect", "100 100 400 150"), "OPTION_INVALID", 2);
        Expect.Success(Sign(input, workspace.PathOf("large.pdf"), "--page", "1", "--rect", "100 100 400 150"));

        Assert.False(File.Exists(onSmall));
    }

    // Cropped to 200 200 500 600: a box inside the media box but beside the crop is not seen.
    [Theory]
    [InlineData("250 250 400 300", true)]
    [InlineData("100 250 400 300", false)]
    [InlineData("250 150 400 300", false)]
    public void On_a_cropped_page_the_rect_is_held_to_what_is_displayed(string rect, bool inside)
    {
        string input = Samples.OnePage(workspace.PathOf("in.pdf"), "/MediaBox [0 0 612 792] /CropBox [200 200 500 600]", "BT /F1 12 Tf 250 500 Td (Cropped) Tj ET");
        Assert.Equal("200 200 500 600", PageRect(input, 1));
        string output = workspace.PathOf("signed.pdf");

        CliRun run = Sign(input, output, "--rect", rect);

        if (inside)
        {
            Expect.Success(run);
            JsonObject field = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]));
            Assert.Equal(rect, (string?)field["props"]!["rect"]);
        }
        else
        {
            Expect.Failure(run, "OPTION_INVALID", 2);
            Assert.False(File.Exists(output));
        }
    }

    // A page inherits its media box and crop box from the page tree when it does not state them (ISO 32000-1, table 30).
    [Theory]
    [InlineData("/MediaBox [0 0 612 792]", "/CropBox [200 200 500 600]")]
    [InlineData("/CropBox [200 200 500 600]", "/MediaBox [0 0 612 792]")]
    [InlineData("", "/MediaBox [0 0 612 792] /CropBox [200 200 500 600]")]
    public void On_a_page_cropped_by_boxes_it_inherits_the_rect_is_held_to_what_is_displayed(string page, string tree)
    {
        string input = Inheriting(workspace.PathOf("in.pdf"), page, tree);
        Assert.Equal("200 200 500 600", PageRect(input, 1));
        string outside = workspace.PathOf("outside.pdf");

        Expect.Failure(Sign(input, outside, "--rect", "50 50 150 150"), "OPTION_INVALID", 2);
        Expect.Success(Sign(input, workspace.PathOf("inside.pdf"), "--rect", "250 250 400 300"));

        Assert.False(File.Exists(outside));
    }

    /// <summary>One page with a line of text, the boxes given on the page and on the page tree above it.</summary>
    private static string Inheriting(string path, string page, string tree) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, $"<< /Type /Pages /Kids [3 0 R] /Count 1 {tree} >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R {page} /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> /Contents 4 0 R >>")
        .Stream(4, "", "BT /F1 12 Tf 250 500 Td (Cropped) Tj ET")
        .Save(path);

    private CliRun Sign(string file, string output, params string[] more) =>
        Cli.Run(["pdf", "sign", file, "--certificate", certificate, .. more, "--out", output]);

    private static string? PageRect(string file, int page) =>
        (string?)Expect.Success(Cli.Run("pdf", "read", file, "--at", $"page/{page}"))["objects"]![0]!["props"]!["rect"];
}

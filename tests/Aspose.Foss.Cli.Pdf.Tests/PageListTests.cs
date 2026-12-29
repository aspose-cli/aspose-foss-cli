using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class PageListTests
{
    // Opening either file fails, so only a refusal made before the open is OPTION_INVALID.
    [Theory]
    [InlineData("render", "corrupt")]
    [InlineData("render", "encrypted")]
    [InlineData("split", "corrupt")]
    [InlineData("split", "encrypted")]
    public void A_malformed_page_list_is_OPTION_INVALID_before_the_file_is_opened(string command, string file)
    {
        using var workspace = new Workspace();
        string input = file == "corrupt"
            ? workspace.Write("in.pdf", "This is plain text, not a PDF document.")
            : Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("One")], password: "secret");
        string pages = workspace.PathOf("pages");
        string[] args = command == "render"
            ? ["pdf", "render", input, "--to", "png", "--pages", "3-1", "--out-dir", pages]
            : ["pdf", "split", input, "--pages", "3-1", "--out-dir", pages];

        Expect.Failure(Cli.Run(args), "OPTION_INVALID", 2);

        Assert.False(Directory.Exists(pages));
    }

    [Theory]
    [InlineData("split")]
    [InlineData("render")]
    public void Requesting_page_1_of_a_zero_page_pdf_is_PAGE_NOT_FOUND_with_empty_available_array(string command)
    {
        using var workspace = new Workspace();
        string input = new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Save(workspace.PathOf("empty.pdf"));
        string outDir = workspace.PathOf("out");
        string[] args = command == "render"
            ? ["pdf", "render", input, "--to", "png", "--pages", "1", "--out-dir", outDir]
            : ["pdf", "split", input, "--pages", "1", "--out-dir", outDir];

        JsonObject error = Expect.Failure(Cli.Run(args), "PAGE_NOT_FOUND", 4);

        Assert.Equal("1", (string?)error["details"]!["requested"]);
        Assert.Empty(Assert.IsType<JsonArray>(error["details"]!["available"]));
        Assert.False(Directory.Exists(outDir));
    }

    [Theory]
    [InlineData("split")]
    [InlineData("render")]
    public void Requesting_a_page_past_52_pages_caps_available_at_50_entries_and_reports_availableCount(string command)
    {
        using var workspace = new Workspace();
        string input = workspace.PathOf("many.pdf");
        using (var document = new Document())
        {
            for (int page = 0; page < 52; page++)
            {
                document.Pages.Add();
            }

            document.Save(input);
        }

        string outDir = workspace.PathOf("out");
        string[] args = command == "render"
            ? ["pdf", "render", input, "--to", "png", "--pages", "53", "--out-dir", outDir]
            : ["pdf", "split", input, "--pages", "53", "--out-dir", outDir];

        JsonObject error = Expect.Failure(Cli.Run(args), "PAGE_NOT_FOUND", 4);

        Assert.Equal("53", (string?)error["details"]!["requested"]);
        Assert.Equal(
            Enumerable.Range(1, 50).Select(n => n.ToString(CultureInfo.InvariantCulture)),
            Expect.Strings(error["details"]!["available"]));
        Assert.Equal(52, (int)error["details"]!["availableCount"]!);
        Assert.False(Directory.Exists(outDir));
    }
}

using System.Text;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class RedactTests
{
    [Fact]
    [Covers("do redact_area")]
    public void Redact_area_removes_the_text_under_it_from_the_file_and_keeps_the_text_beside_it()
    {
        using var workspace = new Workspace();
        string input = Samples.Secret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        string rect = (string)Assert.Single(Cli.Objects(Cli.Success(Cli.Run("pdf", "search", input, "--pattern", Samples.SecretText))["hits"]))["rect"]!;
        Assert.True(Holds(input, Samples.SecretText), "the fixture must hold the secret where this test looks");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Success(Cli.Run(
            "pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output))["ops"]));

        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "search", output, "--pattern", "TOPSECRET"))["hits"]));
        Assert.False(Holds(output, "TOPSECRET"), "a stream of the saved file still holds the redacted text");
        Assert.Contains("Public line", Engine.PageTexts(output)[0]);
        Assert.DoesNotContain("TOPSECRET", Engine.PageTexts(output)[0]);
        Assert.Equal("page/1", (string?)report["at"]);
    }

    [Theory]
    [InlineData("100 200 300")]
    [InlineData("a b c d")]
    public void A_rect_that_is_not_four_numbers_is_OPS_INVALID_and_writes_nothing(string rect)
    {
        using var workspace = new Workspace();
        string input = Samples.Secret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output),
            "OPS_INVALID",
            4);
        Assert.False(File.Exists(output));
    }

    /// <summary>Whether any stream of the file, stored or inflated, holds the text, as written or as hexadecimal codes.</summary>
    private static bool Holds(string path, string text)
    {
        byte[] plain = Encoding.ASCII.GetBytes(text);
        byte[][] hex = [Encoding.ASCII.GetBytes(Convert.ToHexString(plain)), Encoding.ASCII.GetBytes(Convert.ToHexString(plain).ToLowerInvariant())];
        return RawPdf.Streams(path).Any(stream => RawPdf.IndexOf(stream, plain) >= 0 || hex.Any(code => RawPdf.IndexOf(stream, code) >= 0));
    }
}

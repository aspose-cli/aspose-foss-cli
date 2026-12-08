using System.Text;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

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

    [Theory]
    [InlineData("70 698 274 722", "second")]
    [InlineData("70 498 174 522", "right")]
    public void A_redaction_that_would_remove_a_field_beyond_its_area_is_FEATURE_UNSUPPORTED_naming_it(string rect, string other)
    {
        using var workspace = new Workspace();
        string input = Samples.RedactionTraps(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output),
            "FEATURE_UNSUPPORTED",
            6);

        Assert.Contains(other, (string?)error["message"]);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_redaction_over_a_field_alone_removes_only_it_and_leaves_fields_and_annotations_elsewhere()
    {
        using var workspace = new Workspace();
        string input = Samples.RedactionTraps(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Cli.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"set": "field/alone", "props": {"value": "Gone"}}, {"do": "redact_area", "args": {"page": "page/1", "rect": "70 298 274 322"}}]}
            """, "--out", output))["ops"]);

        Assert.Equal("field/alone", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
        Assert.Equal(["first", "pair.left", "pair.right", "second"], Engine.FieldNames(output).Order(StringComparer.Ordinal));
        using Document saved = Engine.Open(output);
        Assert.Contains(saved.Pages[1].Annotations, annotation => annotation is LinkAnnotation);
        Assert.Contains(saved.Pages[2].Annotations, annotation => annotation is TextAnnotation { Contents: "Note two" });
        Assert.Contains(saved.Pages[2].Annotations, annotation => annotation is LinkAnnotation);
    }

    /// <summary>Whether any stream of the file, stored or inflated, holds the text, as written or as hexadecimal codes.</summary>
    private static bool Holds(string path, string text)
    {
        byte[] plain = Encoding.ASCII.GetBytes(text);
        byte[][] hex = [Encoding.ASCII.GetBytes(Convert.ToHexString(plain)), Encoding.ASCII.GetBytes(Convert.ToHexString(plain).ToLowerInvariant())];
        return RawPdf.Streams(path).Any(stream => RawPdf.IndexOf(stream, plain) >= 0 || hex.Any(code => RawPdf.IndexOf(stream, code) >= 0));
    }
}

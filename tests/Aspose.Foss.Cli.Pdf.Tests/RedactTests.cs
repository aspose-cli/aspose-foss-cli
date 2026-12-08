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
    [InlineData("under")]
    [InlineData("other page")]
    [InlineData("nested")]
    [InlineData("unnamed")]
    [InlineData("bare")]
    [InlineData("orphan")]
    [InlineData("xfa packets")]
    [InlineData("xfa one stream")]
    [InlineData("xfa unnamed field")]
    [InlineData("xfa no field")]
    public void A_document_with_any_form_field_or_widget_is_not_redacted_and_is_told_to_flatten_first(string form)
    {
        using var workspace = new Workspace();
        string input = form.StartsWith("xfa ", StringComparison.Ordinal) ? Samples.XfaOnly(workspace.PathOf("in.pdf"), form[4..]) : Samples.OneFormConstruct(workspace.PathOf("in.pdf"), form);
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730"}}]}""", "--out", output),
            "FEATURE_UNSUPPORTED",
            6);

        Assert.Contains("flatten_form", (string?)error["message"]);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void An_xfa_only_form_is_redacted_after_flatten_form_in_the_same_batch_and_then_exports_no_form()
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        Assert.Single(Cli.Objects(Cli.Success(Cli.Run("pdf", "extract", input, "--what", "form-json", "--out-dir", workspace.PathOf("before")))["items"]));

        JsonObject[] fields = Cli.Objects(Cli.Success(Cli.Run("pdf", "read", input, "--kind", "field"))["objects"]);
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"do": "flatten_form"}, {"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730"}}]}
            """, "--out", output));

        // The table lists no XFA field while the export has its data: pinned as the product is.
        Assert.Empty(fields);
        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "extract", output, "--what", "form-json", "--out-dir", workspace.PathOf("after")))["items"]));
        Assert.DoesNotContain("XFA page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void An_xfa_form_stored_as_one_stream_is_redacted_after_flatten_form_in_the_same_batch()
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"), "one stream");
        string output = workspace.PathOf("out.pdf");

        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"do": "flatten_form"}, {"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730"}}]}
            """, "--out", output));

        Assert.DoesNotContain("XFA page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void Flattening_then_redacting_in_one_batch_removes_a_filled_value_from_the_file()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string flat = workspace.PathOf("flat.pdf");
        string output = workspace.PathOf("out.pdf");
        const string Fill = """{"set": "field/name", "props": {"value": "Zed Secret"}}, {"do": "flatten_form"}""";
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{{{Fill}}}]}""", "--out", flat));
        Assert.NotEmpty(Cli.Objects(Cli.Success(Cli.Run("pdf", "search", flat, "--pattern", "Zed Secret"))["hits"]));

        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", $$$"""
            {"ops": [{{{Fill}}}, {"do": "redact_area", "args": {"page": "page/1", "rect": "70 498 274 522"}}]}
            """, "--out", output));

        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "search", output, "--pattern", "Zed"))["hits"]));
        Assert.False(Holds(output, "Zed Secret"), "a stream of the saved file still holds the redacted value");
        Assert.Contains("Alpha page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void A_redaction_removes_the_annotations_under_it_on_its_page_only()
    {
        using var workspace = new Workspace();
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "70 298 274 322"}}]}""", "--out", output));

        using Document saved = Engine.Open(output);
        Assert.DoesNotContain(saved.Pages[1].Annotations, annotation => annotation is TextAnnotation);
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

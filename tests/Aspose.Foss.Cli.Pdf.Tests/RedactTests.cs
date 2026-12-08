using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;
using SkiaSharp;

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
        Assert.True(RawPdf.Holds(input, Samples.SecretText), "the fixture must hold the secret where this test looks");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Success(Cli.Run(
            "pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output))["ops"]));

        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "search", output, "--pattern", "TOPSECRET"))["hits"]));
        Assert.False(RawPdf.Holds(output, "TOPSECRET"), "a stream of the saved file still holds the redacted text");
        Assert.Contains("Public line", Engine.PageTexts(output)[0]);
        Assert.DoesNotContain("TOPSECRET", Engine.PageTexts(output)[0]);
        Assert.Equal("page/1", (string?)report["at"]);
    }

    [Fact]
    public void Redacting_far_past_the_edges_of_a_page_and_deleting_it_leaves_none_of_its_text_in_the_file()
    {
        using var workspace = new Workspace();
        string input = Samples.BookmarkedSecret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        string[] texts = ["TOPSECRET", "4711", "INSIDE", "BELOW", "BEYOND"];
        Assert.All(texts, text => Assert.True(RawPdf.Holds(input, text), $"the fixture must hold {text} where this test looks"));

        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "-20000 -20000 20000 20000"}}, {"delete": "page/1"}]}
            """, "--out", output));

        Assert.All(texts, text => Assert.False(RawPdf.Holds(output, text), $"a stream of the saved file still holds {text}"));
        Assert.True(RawPdf.Holds(output, "Public line"), "the saved file must hold the other page's text where this test looks");
        Assert.Equal(["Public line"], Engine.PageTexts(output));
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
        Assert.False(RawPdf.Holds(output, "Zed Secret"), "a stream of the saved file still holds the redacted value");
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

    [Fact]
    public void A_redaction_over_part_of_an_image_removes_the_pixels_there_from_the_file_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string input = Samples.Noise(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        SKColor[] before = Engine.PicturePixels(input);
        static bool HoldsTenPixels(string path, int column, int row) =>
            RawPdf.Streams(path).Any(stream => RawPdf.IndexOf(stream, Samples.NoiseData.AsSpan(3 * ((row * 300) + column), 30)) >= 0);
        Assert.True(HoldsTenPixels(input, 150, 50), "the fixture must hold the pixels where this test looks");

        // The picture is 300 pixels square with its top left corner at 72 700, one point a pixel. The area
        // cuts through column 99 and row 200, because the engine (26.12.0) can leave the last covered row
        // when an edge lies exactly on the border between two.
        Redact(input, "171.5 499.5 400 720", output);

        SKColor[] after = Engine.PicturePixels(output);
        Assert.Equal(300 * 300, after.Length);
        Assert.Single(after.Where((_, pixel) => pixel % 300 > 99 && pixel / 300 < 200).Distinct());
        Assert.DoesNotContain(Enumerable.Range(0, after.Length), pixel => (pixel % 300 < 99 || pixel / 300 > 200) && after[pixel] != before[pixel]);
        Assert.True(HoldsTenPixels(output, 150, 250), "the saved file must hold the other pixels where this test looks");
        Assert.False(HoldsTenPixels(output, 150, 50), "a stream of the saved file still holds the redacted pixels");
    }

    [Fact]
    public void A_redaction_over_part_of_a_jpeg_image_removes_the_pixels_there_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string input = Samples.OrangeJpeg(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        static bool IsOrange(SKColor color) => color is { Red: > 200, Green: > 100 and < 150, Blue: < 50 };
        Assert.All(Engine.PicturePixels(input), color => Assert.True(IsOrange(color)));

        // The picture is 160 pixels square, one point a pixel, from 100 400 to 260 560: the area is over its right half.
        Redact(input, "180 390 270 570", output);

        SKColor[] after = Engine.PicturePixels(output);
        Assert.Equal(160 * 160, after.Length);
        Assert.DoesNotContain(Enumerable.Range(0, after.Length), pixel => IsOrange(after[pixel]) != (pixel % 160 < 80));
    }

    [Fact]
    public void A_redaction_removes_the_paths_under_it_and_the_covered_part_of_one_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string input = Samples.Drawings(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        static bool Covered((double X, double Y) point) => point is { X: > 200 and < 260, Y: > 500 and < 560 };
        Assert.Equal([(210, 510), (240, 530), (230, 550)], Engine.PathPoints(input).Where(Covered));

        Redact(input, "200 500 260 560", output);

        (double X, double Y)[] points = Engine.PathPoints(output);
        Assert.DoesNotContain(points, Covered);
        Assert.Contains((150, 540), points);
        Assert.Contains((400, 100), points);
        Assert.Contains((430, 120), points);
        Assert.True(RawPdf.Holds(output, Samples.PathBeside), "the saved file must hold the other path where this test looks");
        Assert.False(RawPdf.Holds(output, Samples.PathUnder), "a stream of the saved file still holds the redacted path");
    }

    private static void Redact(string input, string rect, string output) => Cli.Success(Cli.Run(
        "pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output));
}

using System.Globalization;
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
    public void Redact_area_removes_the_text_under_it_from_the_page_and_a_simple_file_and_keeps_the_text_beside_it()
    {
        using var workspace = new Workspace();
        string input = Samples.Secret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        string rect = (string)Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", input, "--pattern", Samples.SecretText))["hits"]))["rect"]!;
        Assert.True(RawPdf.Holds(input, Samples.SecretText), "the fixture must hold the secret where this test looks");

        JsonObject report = Assert.Single(Cli.Objects(Expect.Success(Cli.Run(
            "pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output))["ops"]));

        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", output, "--pattern", "TOPSECRET"))["hits"]));
        Assert.False(RawPdf.Holds(output, "TOPSECRET"), "a stream of the saved file still holds the redacted text");
        Assert.Contains("Public line", Engine.PageTexts(output)[0]);
        Assert.DoesNotContain("TOPSECRET", Engine.PageTexts(output)[0]);
        Assert.Equal("page/1", (string?)report["at"]);
    }

    [Theory]
    [InlineData("100 200 300")]
    [InlineData("a b c d")]
    [InlineData("10\t 20\n 30 40")]
    public void A_rect_that_is_not_four_numbers_is_OPS_INVALID_and_writes_nothing(string rect)
    {
        using var workspace = new Workspace();
        string input = Samples.Secret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": {{{Cli.Json(rect)}}}}}]}""", "--out", output),
            "OPS_INVALID",
            4);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Redact_area_with_null_color_is_OPS_INVALID_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Samples.Secret(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        const string Ops = """{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730", "color": null}}]}""";

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", Ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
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

        JsonObject error = Expect.Failure(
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
        Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-json", "--out-dir", workspace.PathOf("before")))["items"]));

        JsonObject[] fields = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", input, "--kind", "field"))["objects"]);
        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"do": "flatten_form"}, {"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730"}}]}
            """, "--out", output));

        // The table lists no XFA field while the export has its data: pinned as the product is.
        Assert.Empty(fields);
        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "extract", output, "--what", "form-json", "--out-dir", workspace.PathOf("after")))["items"]));
        Assert.DoesNotContain("XFA page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void An_xfa_form_stored_as_one_stream_is_redacted_after_flatten_form_in_the_same_batch()
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"), "one stream");
        string output = workspace.PathOf("out.pdf");

        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", """
            {"ops": [{"do": "flatten_form"}, {"do": "redact_area", "args": {"page": "page/1", "rect": "60 690 300 730"}}]}
            """, "--out", output));

        Assert.DoesNotContain("XFA page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void Flattening_then_redacting_in_one_batch_removes_a_filled_value_from_the_page_and_a_simple_file()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string flat = workspace.PathOf("flat.pdf");
        string output = workspace.PathOf("out.pdf");
        const string Fill = """{"set": "field/name", "props": {"value": "Zed Secret"}}, {"do": "flatten_form"}""";
        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{{{Fill}}}]}""", "--out", flat));
        Assert.NotEmpty(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", flat, "--pattern", "Zed Secret"))["hits"]));

        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", $$$"""
            {"ops": [{{{Fill}}}, {"do": "redact_area", "args": {"page": "page/1", "rect": "70 498 274 522"}}]}
            """, "--out", output));

        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", output, "--pattern", "Zed"))["hits"]));
        Assert.False(RawPdf.Holds(output, "Zed Secret"), "a stream of the saved file still holds the redacted value");
        Assert.Contains("Alpha page", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void A_redaction_removes_the_annotations_under_it_on_its_page_only()
    {
        using var workspace = new Workspace();
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Expect.Success(Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "70 298 274 322"}}]}""", "--out", output));

        using Document saved = Engine.Open(output);
        Assert.DoesNotContain(saved.Pages[1].Annotations, annotation => annotation is TextAnnotation);
        Assert.Contains(saved.Pages[1].Annotations, annotation => annotation is LinkAnnotation);
        Assert.Contains(saved.Pages[2].Annotations, annotation => annotation is TextAnnotation { Contents: "Note two" });
        Assert.Contains(saved.Pages[2].Annotations, annotation => annotation is LinkAnnotation);
    }

    [Fact]
    public void A_redaction_over_part_of_an_image_removes_the_pixels_there_from_the_page_and_a_simple_file_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string input = Samples.Noise(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        SKColor[] before = Engine.PicturePixels(input);
        Assert.True(Samples.HoldsNoise(input, 150, 50), "the fixture must hold the pixels where this test looks");

        // The picture is 300 pixels square with its top left corner at 72 700, one point a pixel. The area
        // cuts through column 99 and row 200, because the engine (26.12.0) can leave the last covered row
        // when an edge lies exactly on the border between two.
        Redact(input, "171.5 499.5 400 720", output);

        SKColor[] after = Engine.PicturePixels(output);
        Assert.Equal(300 * 300, after.Length);
        Assert.Single(after.Where((_, pixel) => pixel % 300 > 99 && pixel / 300 < 200).Distinct());
        Assert.DoesNotContain(Enumerable.Range(0, after.Length), pixel => (pixel % 300 < 99 || pixel / 300 > 200) && after[pixel] != before[pixel]);
        Assert.True(Samples.HoldsNoise(output, 150, 250), "the saved file must hold the other pixels where this test looks");
        Assert.False(Samples.HoldsNoise(output, 150, 50), "a stream of the saved file still holds the redacted pixels");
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

    // The one area is over all of the form and the picture, the other over the upper line of the form and the upper right of the picture.
    [Theory]
    [InlineData("60 390 400 780", false)]
    [InlineData("60 390 400 780", true)]
    [InlineData("171.5 499.5 400 780", false)]
    [InlineData("171.5 499.5 400 780", true)]
    public void A_redaction_changes_nothing_outside_its_area_also_where_the_same_form_and_picture_are_shown_again(string rect, bool inherited)
    {
        using var workspace = new Workspace();
        string input = Samples.SharedDrawings(workspace.PathOf("in.pdf"), inherited);
        string output = workspace.PathOf("out.pdf");
        double[] area = [.. rect.Split(' ').Select(number => double.Parse(number, CultureInfo.InvariantCulture))];

        Redact(input, rect, output);

        SKColor[][] before = Pages(input, workspace.PathOf("before")), after = Pages(output, workspace.PathOf("after"));
        bool Changed(int page, int pixel) => before[page][pixel] != after[page][pixel];
        bool Covered(int x, int y) => x + 1 > area[0] && x < area[2] && y + 1 > area[1] && y < area[3];
        Assert.DoesNotContain(Enumerable.Range(0, 612 * 792), pixel => Changed(0, pixel) && !Covered(pixel % 612, 791 - (pixel / 612)));
        Assert.DoesNotContain(Enumerable.Range(0, 612 * 792), pixel => Changed(1, pixel));
        Assert.Equal(AllButPageText(input), AllButPageText(output));
        using Document saved = Engine.Open(output);
        Assert.Equal(2, Assert.IsAssignableFrom<ExplicitDestination>(Assert.IsType<LinkAnnotation>(saved.Pages[1].Annotations[1]).Destination).PageNumber);
    }

    /// <summary>The pixels of each page as <c>render</c> shows it, row by row from its top, one pixel a point.</summary>
    private static SKColor[][] Pages(string file, string pictures) =>
        [.. Cli.Objects(Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--dpi", "72", "--out-dir", pictures))["outputs"]).Select(picture =>
        {
            using SKBitmap page = SKBitmap.Decode((string)picture["path"]!);
            return page.Pixels;
        })];

    /// <summary>Everything <c>read</c> lists, among it the title, the bookmarks and the links, without the text of the pages.</summary>
    private static string[] AllButPageText(string file)
    {
        JsonObject[] objects = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", file))["objects"]);
        foreach (JsonObject page in objects.Where(item => (string?)item["kind"] == "page"))
        {
            page["props"]!.AsObject().Remove("text");
        }

        return [.. objects.Select(item => item.ToJsonString())];
    }

    private static void Redact(string input, string rect, string output) => Expect.Success(Cli.Run(
        "pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}]}""", "--out", output));
}

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;
using SkiaSharp;

namespace Aspose.Foss.Cli.Pdf.Tests;

/// <summary>
/// Positions and rectangles are on the page as it is displayed, x from its left and y from its bottom,
/// whatever its rotation, so that a rectangle read in one place can be used in another. Where something is
/// displayed is worked out here from the numbers in the file, by ISO 32000-1, table 30: /Rotate is how many
/// degrees the page is turned clockwise when it is displayed.
/// </summary>
public sealed class DisplayedPageTests : IDisposable
{
    private const double Width = 612, Height = 792;

    private readonly Workspace workspace = new();
    private readonly string output;

    public DisplayedPageTests() => output = workspace.PathOf("out.pdf");

    public static TheoryData<int> Rotations => [0, 90, 180, 270];

    public static MatrixTheoryData<string, int> WritingActions => new(["add_text", "stamp_text"], [0, 90, 180, 270]);

    public void Dispose() => workspace.Dispose();

    [Theory]
    [MemberData(nameof(Rotations))]
    public void The_rects_of_search_hits_redact_the_text_found_and_keep_the_text_beside_it(int rotate)
    {
        string input = Samples.TurnedSecrets(workspace.PathOf("in.pdf"), rotate, $"/MediaBox [0 0 612 792] /Rotate {rotate}");

        Cli.Success(RedactSecrets(input));

        AssertOnlySecretsAreGone();
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void The_rects_of_search_hits_redact_the_text_found_on_a_cropped_page_whose_boxes_do_not_start_at_0_0(int rotate)
    {
        string input = Samples.TurnedSecrets(workspace.PathOf("in.pdf"), rotate, $"/MediaBox [100 50 712 842] /CropBox [110 60 600 780] /Rotate {rotate}");

        Cli.Success(RedactSecrets(input));

        AssertOnlySecretsAreGone();
    }

    [Theory]
    [InlineData(90, "", "/Rotate 90")]
    [InlineData(180, "", "/Rotate 180")]
    [InlineData(270, "", "/Rotate 270")]
    [InlineData(270, "/Rotate -90", "")]
    [InlineData(90, "/Rotate 450", "")]
    public void On_a_page_that_inherits_its_rotation_or_states_it_outside_0_to_270_the_rects_of_search_hits_redact_the_text_found_or_are_refused(
        int rotate, string pageEntry, string treeEntry)
    {
        string input = Samples.TurnedSecrets(workspace.PathOf("in.pdf"), rotate, $"/MediaBox [0 0 612 792] {pageEntry}", treeEntry);

        CliRun run = RedactSecrets(input);

        if (run.ExitCode == 0)
        {
            AssertOnlySecretsAreGone();
        }
        else
        {
            Cli.Failure(run, "FEATURE_UNSUPPORTED", 6);
            Assert.False(File.Exists(output));
        }
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void The_rect_of_a_field_is_where_it_is_displayed_and_redacts_its_value_once_the_form_is_flattened(int rotate)
    {
        string input = Samples.OneFormConstruct(workspace.PathOf("in.pdf"), "under", rotate);
        string rect = (string)Props(input, "field/field")["rect"]!;

        Cli.Success(Edit(input, """{"do": "flatten_form"}""", Redaction(rect)));

        Assert.Empty(Hits(output, "Value"));
        Assert.False(RawPdf.Holds(output, "Value"), "a stream of the saved file still holds the redacted value");
        Assert.Single(Hits(output, "First page"));
        Assert.Equal(Displayed([72, 700, 272, 720], rotate), Numbers(rect));
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void The_rect_of_a_note_is_where_it_is_displayed_and_redacts_the_note_alone(int rotate)
    {
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"), rotate);
        string rect = (string)Props(input, "page/1/annotation/1")["rect"]!;

        Cli.Success(Edit(input, Redaction(rect)));

        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(saved.Pages[1].Annotations));
        Assert.Equal(Displayed([72, 300, 92, 320], rotate), Numbers(rect));
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void A_link_lies_on_the_displayed_page_where_its_rect_says_and_reads_back_as_given(int rotate)
    {
        const string Rect = "100 110 250 130";

        JsonObject result = Cli.Success(Edit(
            Samples.TurnedBlank(workspace.PathOf("in.pdf"), rotate),
            $$$"""{"add": "link", "in": "page/1", "args": {"rect": "{{{Rect}}}", "uri": "https://example.invalid/"}}"""));

        Assert.Equal(Rect, (string?)Assert.Single(Cli.Objects(result["ops"]))["now"]!["rect"]);
        Assert.Equal(Rect, (string?)Props(output, "page/1/annotation/1")["rect"]);
        Assert.Equal(Numbers(Rect), DisplayedAnnotation("Link"));
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void A_visible_signature_lies_on_the_displayed_page_where_its_rect_says_and_reads_back_as_given(int rotate)
    {
        const string Rect = "100 110 300 150";
        string input = Samples.TurnedBlank(workspace.PathOf("in.pdf"), rotate);
        string certificate = workspace.Write("signer.pfx", Certificates.Pfx(null));

        Cli.Success(Cli.Run("pdf", "sign", input, "--certificate", certificate, "--rect", Rect, "--out", output));

        JsonObject field = Assert.Single(Cli.Objects(Cli.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]));
        Assert.Equal(Rect, (string?)field["props"]!["rect"]);
        Assert.Equal(Numbers(Rect), DisplayedAnnotation("Widget"));
    }

    [Theory]
    [MemberData(nameof(WritingActions))]
    public void Text_written_at_20_20_stands_upright_in_the_lower_left_corner_of_the_displayed_page(string action, int rotate)
    {
        // An L has its bar at the foot, so a line of them upside down has most of its ink at the top.
        Cli.Success(Edit(
            Samples.TurnedBlank(workspace.PathOf("in.pdf"), rotate),
            $$$"""{"do": "{{{action}}}", "args": {"page": "page/1", "text": "LLLLL", "x": 20, "y": 20}}"""));

        double[] hit = Numbers(Assert.Single(Hits(output, "LLLLL")));
        Assert.Equal(20, hit[0], 1.0);
        Assert.Equal(20, hit[1], 4.0);
        Assert.InRange(hit[2], 40, 60);
        Assert.InRange(hit[3], 25, 40);
        (double X, double Y)[] ink = Pixels(color => color.Red < 128);
        Assert.All(ink, pixel => Assert.True(pixel.X > 19 && pixel.X < hit[2] + 1 && pixel.Y > 19 && pixel.Y < hit[3] + 1, $"ink at {pixel}"));
        double middle = (ink.Min(pixel => pixel.Y) + ink.Max(pixel => pixel.Y)) / 2;
        Assert.True(ink.Count(pixel => pixel.Y < middle) > 1.5 * ink.Count(pixel => pixel.Y > middle), "the text is upside down");
    }

    [Theory]
    [MemberData(nameof(Rotations))]
    public void A_stamped_picture_stands_upright_in_its_box_on_the_displayed_page(int rotate)
    {
        using var picture = new SKBitmap(80, 40);
        picture.Erase(SKColors.Blue);
        picture.Erase(SKColors.Red, new SKRectI(0, 0, 80, 20));
        using SKData png = picture.Encode(SKEncodedImageFormat.Png, 100);
        string image = workspace.Write("flag.png", png.ToArray());

        Cli.Success(Edit(
            Samples.TurnedBlank(workspace.PathOf("in.pdf"), rotate),
            $$$"""{"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(image)}}}, "x": 20, "y": 30, "width": 80, "height": 40}}"""));

        AssertFills([20, 50, 100, 70], Pixels(color => color is { Red: > 200, Blue: < 50 }));
        AssertFills([20, 30, 100, 50], Pixels(color => color is { Blue: > 200, Red: < 50 }));
    }

    /// <summary>Where a rectangle in the page's own coordinates is displayed, on a page whose box is 0 0 612 792.</summary>
    private static double[] Displayed(double[] rect, int rotate) => rotate switch
    {
        90 => [rect[1], Width - rect[2], rect[3], Width - rect[0]],
        180 => [Width - rect[2], Height - rect[3], Width - rect[0], Height - rect[1]],
        270 => [Height - rect[3], rect[0], Height - rect[1], rect[2]],
        _ => rect,
    };

    /// <summary>Where the one annotation of this subtype in the saved file is displayed, by the /Rect and the /Rotate in its bytes.</summary>
    private double[] DisplayedAnnotation(string subtype)
    {
        string[] objects = Encoding.Latin1.GetString(File.ReadAllBytes(output)).Split("endobj");
        string annotation = Assert.Single(objects, item => Regex.IsMatch(item, $@"/Subtype\s*/{subtype}\b"));
        string page = objects.Last(item => Regex.IsMatch(item, @"/Type\s*/Page\b"));
        Match rotate = Regex.Match(page, @"/Rotate\s+(\d+)");
        return Displayed(Numbers(Regex.Match(annotation, @"/Rect\s*\[([^\]]*)\]").Groups[1].Value), rotate.Success ? int.Parse(rotate.Groups[1].Value, CultureInfo.InvariantCulture) : 0);
    }

    private static double[] Numbers(string rect) =>
        [.. rect.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(number => Math.Round(double.Parse(number, CultureInfo.InvariantCulture), 3))];

    /// <summary>The pixels of these colors on page 1 of the saved file as <c>render</c> shows it: the middle of each, in points from the left and from the bottom.</summary>
    private (double X, double Y)[] Pixels(Func<SKColor, bool> wanted)
    {
        string pages = workspace.PathOf(Guid.NewGuid().ToString("N"));
        Cli.Success(Cli.Run("pdf", "render", output, "--to", "png", "--dpi", "144", "--out-dir", pages));
        using SKBitmap page = SKBitmap.Decode(Path.Combine(pages, "page-1.png"));
        return [.. page.Pixels.Index().Where(pixel => wanted(pixel.Item)).Select(pixel =>
            (((pixel.Index % page.Width) + 0.5) / 2, (page.Height - (pixel.Index / page.Width) - 0.5) / 2))];
    }

    private static void AssertFills(double[] box, (double X, double Y)[] pixels)
    {
        Assert.Equal(box[0], pixels.Min(pixel => pixel.X), 1.0);
        Assert.Equal(box[1], pixels.Min(pixel => pixel.Y), 1.0);
        Assert.Equal(box[2], pixels.Max(pixel => pixel.X), 1.0);
        Assert.Equal(box[3], pixels.Max(pixel => pixel.Y), 1.0);
    }

    private CliRun RedactSecrets(string input)
    {
        string[] rects = Hits(input, Samples.SecretText);
        Assert.Equal(2, rects.Length);
        Assert.True(RawPdf.Holds(input, Samples.SecretText), "the fixture must hold the secret where this test looks");
        return Edit(input, [.. rects.Select(Redaction)]);
    }

    private void AssertOnlySecretsAreGone()
    {
        Assert.Empty(Hits(output, "TOPSECRET"));
        Assert.False(RawPdf.Holds(output, "TOPSECRET"), "a stream of the saved file still holds the redacted text");
        Assert.Equal(2, Hits(output, "Public line").Length);
    }

    private static string Redaction(string rect) => $$$"""{"do": "redact_area", "args": {"page": "page/1", "rect": "{{{rect}}}"}}""";

    private static string[] Hits(string file, string text) =>
        [.. Cli.Objects(Cli.Success(Cli.Run("pdf", "search", file, "--pattern", text, "--at", "page/1"))["hits"]).Select(hit => (string)hit["rect"]!)];

    private static JsonObject Props(string file, string at) =>
        Cli.Success(Cli.Run("pdf", "read", file, "--at", at))["objects"]![0]!["props"]!.AsObject();

    private CliRun Edit(string input, params string[] ops) =>
        Cli.Run("pdf", "edit", input, "--ops", $$"""{"ops": [{{string.Join(", ", ops)}}]}""", "--out", output);
}

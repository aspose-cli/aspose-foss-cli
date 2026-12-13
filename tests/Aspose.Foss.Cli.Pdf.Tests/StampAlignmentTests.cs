using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// stamp_text offers only the alignments that place a stamp in a way of their own. Left and Bottom place it at x and y,
// 0 when not given; Center and Right place it across the page and Top and Center up and down it, whatever x or y say.
public class StampAlignmentTests
{
    private const string Mark = "ALIGNED MARK";

    [Theory]
    [InlineData("horizontalAlignment", "Left", true)]
    [InlineData("horizontalAlignment", "Center", false)]
    [InlineData("horizontalAlignment", "Right", false)]
    [InlineData("verticalAlignment", "Top", false)]
    [InlineData("verticalAlignment", "Center", false)]
    [InlineData("verticalAlignment", "Bottom", true)]
    public void An_alignment_places_the_stamp_at_its_coordinate_for_Left_and_Bottom_alone(string argument, string alignment, bool atCoordinate)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three");
        string output = workspace.PathOf("out.pdf");
        string coordinate = argument == "horizontalAlignment" ? "x" : "y";
        string Stamp(int page, string given) =>
            $$$"""{"do": "stamp_text", "args": {"page": "page/{{{page}}}", "text": "{{{Mark}}}", "{{{argument}}}": "{{{alignment}}}"{{{given}}}}}""";

        // The same stamp on each page: without the coordinate, at 150, at 300.
        Cli.Edit(input, output, $$"""{"ops": [{{Stamp(1, "")}}, {{Stamp(2, $", \"{coordinate}\": 150")}}, {{Stamp(3, $", \"{coordinate}\": 300")}}]}""");

        double[] edges = [.. Engine.Find(output, Mark).OrderBy(hit => hit.Page).Select(hit => coordinate == "x" ? hit.Rect.LLX : hit.Rect.LLY)];
        Assert.Equal(3, edges.Length);
        if (atCoordinate)
        {
            Assert.Equal([0, 150, 300], edges.Select(edge => Math.Round(edge)));
        }
        else
        {
            Assert.All(edges, edge => Assert.Equal(edges[0], edge, 0.01));
            using Aspose.Pdf.Document document = Engine.Open(output);
            Aspose.Pdf.Rectangle page = document.Pages[1].MediaBox;
            Aspose.Pdf.Rectangle stamp = Engine.Find(output, Mark).Single(hit => hit.Page == 1).Rect;
            double off = (argument, alignment) switch
            {
                ("horizontalAlignment", "Center") => (stamp.LLX + stamp.URX) / 2 - page.Width / 2,
                ("horizontalAlignment", _) => stamp.URX - page.Width,
                (_, "Top") => stamp.URY - page.Height,
                _ => (stamp.LLY + stamp.URY) / 2 - page.Height / 2,
            };
            // The box of the found text can differ from the stamp's own by a few points.
            Assert.InRange(off, -5, 5);
        }
    }

    [Theory]
    [InlineData("horizontalAlignment", "None")]
    [InlineData("horizontalAlignment", "Justify")]
    [InlineData("horizontalAlignment", "FullJustify")]
    [InlineData("verticalAlignment", "None")]
    public void An_alignment_without_a_placement_of_its_own_is_refused_and_nothing_is_written(string argument, string alignment)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "One");
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""
            {"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "stamp_text", "args": {"page": "page/1", "text": "{{{Mark}}}", "{{{argument}}}": "{{{alignment}}}"}}]}
            """;

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void The_alignments_offered_are_exactly_those_with_a_placement_of_their_own()
    {
        JsonNode stamp = Expect.Success(Cli.Run("schema", "pdf/ops"))["actions"]!.AsArray().Single(action => (string?)action!["name"] == "stamp_text")!;
        string[] Offered(string argument) =>
            [.. Expect.Strings(stamp["args"]!.AsArray().Single(arg => (string?)arg!["name"] == argument)!["value"]!["enum"]).Order(StringComparer.Ordinal)];

        Assert.Equal(["Center", "Left", "Right"], Offered("horizontalAlignment"));
        Assert.Equal(["Bottom", "Center", "Top"], Offered("verticalAlignment"));
    }
}

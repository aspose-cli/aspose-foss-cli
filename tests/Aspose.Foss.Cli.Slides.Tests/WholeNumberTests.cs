using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// A length written as a whole number past 2^53 is refused as every number of an ops document is, not rounded to a
// neighbor that the engine then turns into a size it cannot hold.
public class WholeNumberTests
{
    [Theory]
    [InlineData("[9007199254740993]", "[30]")]
    [InlineData("[100]", "[9007199254740993]")]
    public void A_table_length_past_2_to_the_53_is_refused_and_nothing_is_written(string columnWidths, string rowHeights)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"add": "table", "in": "slide/1", "args": {"x": 10, "y": 20, "columnWidths": {{{columnWidths}}}, "rowHeights": {{{rowHeights}}}}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }
}

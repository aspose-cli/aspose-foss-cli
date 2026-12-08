using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// One edit harms nothing else: on the rich deck, every object but the one changed (and what lies
// below it, when its text changed) reads as before, and the package keeps every part.
public class IsolationTests
{
    [Theory]
    [InlineData(1, "Oval", "", """{"name": "Renamed"}""")]
    [InlineData(1, "Oval", "", """{"x": 99.5, "fill.color": "#ABCDEF"}""")]
    [InlineData(0, "Logo", "", """{"rotation": 45}""")]
    [InlineData(1, "Grid", "/cell/2/2", """{"text": "Changed"}""")]
    [InlineData(0, "Title", "/paragraph/2/run/1", """{"fontItalic": true}""")]
    [InlineData(0, null, "slide/1/notes", """{"text": "New note"}""")]
    [InlineData(0, null, "slide/2/comment/2", """{"text": "Changed"}""")]
    [InlineData(0, null, "section/2", """{"name": "Main"}""")]
    [InlineData(0, null, "presentation", """{"subject": "Isolation"}""")]
    public void Changing_one_object_leaves_every_other_object_as_it_was(int slide, string? shape, string suffix, string props)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string at = shape is null ? suffix : Deck.At(deck, slide, shape) + suffix;
        Dictionary<string, JsonObject> before = Slides.ReadAll(deck);

        Slides.Edit(deck, output, $$$"""{"ops": [{"set": "{{{at}}}", "props": {{{props}}}}]}""");

        Dictionary<string, JsonObject> after = Slides.ReadAll(output);
        // Only a change of text reaches the objects below: their paragraphs and runs.
        bool reachesBelow = props.Contains("\"text\"", StringComparison.Ordinal);
        bool Affected(string address) => address == at || (reachesBelow && address.StartsWith(at + "/", StringComparison.Ordinal));
        Assert.Equal(before.Keys.Where(key => !Affected(key)), after.Keys.Where(key => !Affected(key)));
        Assert.All(before.Keys.Where(key => !Affected(key)), key =>
            Assert.True(JsonNode.DeepEquals(before[key], after[key]), $"{key} read {before[key].ToJsonString()} before and {after[key].ToJsonString()} after"));
        JsonObject changed = after[at]["props"]!.AsObject();
        foreach ((string row, JsonNode? value) in before[at]["props"]!.AsObject().Where(row => !JsonNode.Parse(props)!.AsObject().ContainsKey(row.Key)))
        {
            Assert.True(JsonNode.DeepEquals(value, changed[row]), $"{at}.{row} read {value?.ToJsonString()} before and {changed[row]?.ToJsonString()} after");
        }

        Assert.Empty(Deck.PartNames(deck).Except(Deck.PartNames(output)));
    }
}

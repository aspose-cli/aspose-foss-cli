using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ReadTests
{
    [Fact]
    public void Reading_lists_the_presentation_then_each_slide_with_what_it_holds_then_sections_authors_and_images()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--limit", "500"));

        Assert.Equal(("pptx", false), ((string?)result["format"], (bool)result["encrypted"]!));
        Assert.False(result.ContainsKey("next"));
        string title = Deck.At(deck, 0, "Title");
        string grid = Deck.At(deck, 1, "Grid");
        string[] addresses = Slides.Addresses(result);
        Assert.Equal(
            ["presentation", "slide/1", title, $"{title}/paragraph/1", $"{title}/paragraph/1/run/1", $"{title}/paragraph/2", $"{title}/paragraph/2/run/1",
             Deck.At(deck, 0, "Link"), Deck.At(deck, 0, "Logo"), "slide/1/notes", "slide/1/notes/paragraph/1", "slide/1/notes/paragraph/1/run/1", "slide/1/comment/1",
             "slide/2", grid, $"{grid}/row/1", $"{grid}/row/2", $"{grid}/row/3", $"{grid}/column/1", $"{grid}/column/2", $"{grid}/column/3",
             $"{grid}/cell/1/1", $"{grid}/cell/1/1/paragraph/1", $"{grid}/cell/1/1/paragraph/1/run/1", $"{grid}/cell/1/3"],
            addresses.Take(25));
        Assert.Equal(["section/1", "section/2", "author/1", "author/2", "image/1", "image/2"], addresses[^6..]);
    }

    // The read-only rows against what the engine reads from the same file.
    [Fact]
    public void Read_only_rows_are_what_the_engine_reads()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        Dictionary<string, JsonObject> read = Slides.ReadAll(deck);
        JsonObject Row(string at) => read[at]["props"]!.AsObject();
        using Presentation presentation = Deck.Open(deck);

        Assert.Equal(presentation.Slides.Count, (int)Row("presentation")["slideCount"]!);
        Assert.Equal("Rich deck", (string?)Row("presentation")["title"]);
        for (int index = 0; index < presentation.Slides.Count; index++)
        {
            foreach (IShape shape in Deck.Shapes(presentation.Slides[index]))
            {
                JsonObject props = Row($"slide/{index + 1}/shape/{shape.UniqueId}");
                Assert.Equal(TypeOf(shape), (string?)props["type"]);
                if (shape is IGeometryShape geometry)
                {
                    Assert.Equal((geometry.ShapeType.ToString(), geometry.FillFormat.FillType.ToString()), ((string?)props["shapeType"], (string?)props["fill.fillType"]));
                }
            }
        }

        string title = Deck.At(deck, 0, "Title");
        IParagraph world = ((IAutoShape)Deck.Named(presentation.Slides[0], "Title")).TextFrame!.Paragraphs[1];
        Assert.Equal(world.Text, (string?)Row($"{title}/paragraph/2")["text"]);
        Assert.Equal(("Solid", "#FF0000", "Arial", 28.0), ((string?)Row($"{title}/paragraph/2/run/1")["fill.fillType"], (string?)Row($"{title}/paragraph/2/run/1")["fill.color"],
            (string?)Row($"{title}/paragraph/2/run/1")["latinFont"], (double)Row($"{title}/paragraph/2/run/1")["fontHeight"]!));
        Assert.True((bool)Row($"{title}/paragraph/2/run/1")["fontBold"]!);

        string grid = Deck.At(deck, 1, "Grid");
        ICell merged = ((ITable)Deck.Named(presentation.Slides[1], "Grid")).Rows[0][0];
        Assert.Equal((merged.RowSpan, merged.ColSpan), ((int)Row($"{grid}/cell/1/1")["rowSpan"]!, (int)Row($"{grid}/cell/1/1")["columnSpan"]!));
        Assert.Equal((1, 2), (merged.RowSpan, merged.ColSpan));
        Assert.Equal(("#0000FF", "#008000", 2.0), ((string?)Row(Deck.At(deck, 1, "Oval"))["fill.color"], (string?)Row(Deck.At(deck, 1, "Oval"))["line.color"], (double)Row(Deck.At(deck, 1, "Oval"))["line.width"]!));

        Assert.Equal(("Check this", "author/1", "2026-01-02T03:04:05"),
            ((string?)Row("slide/1/comment/1")["text"], (string?)Row("slide/1/comment/1")["author"], (string?)Row("slide/1/comment/1")["createdTime"]));
        Assert.Equal(presentation.CommentAuthors[0].Comments[0].CreatedTime,
            DateTime.Parse((string)Row("slide/1/comment/1")["createdTime"]!, CultureInfo.InvariantCulture));
        Assert.Equal([("Opening", "slide/1", 1), ("Body", "slide/2", 2)], new[] { "section/1", "section/2" }
            .Select(at => ((string)Row(at)["name"]!, (string)Row(at)["firstSlide"]!, (int)Row(at)["slideCount"]!)));
        Assert.Equal(presentation.Images.AsIEnumerable.Select(image => (image.ContentType, image.Width, image.Height, image.BinaryData.Length)),
            new[] { "image/1", "image/2" }.Select(at => ((string)Row(at)["contentType"]!, (int)Row(at)["width"]!, (int)Row(at)["height"]!, (int)Row(at)["sizeBytes"]!)));
        Assert.Equal(["image/1", "image/2"], new[] { Deck.At(deck, 0, "Logo"), Deck.At(deck, 1, "Photo") }.Select(at => (string?)Row(at)["image"]));
    }

    [Fact]
    public void Every_row_read_is_declared_for_its_kind_and_has_the_declared_form()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        Dictionary<string, Dictionary<string, JsonNode>> declared = Slides.Success(Slides.Run("schema", "slides/ops"))["kinds"]!.AsArray()
            .ToDictionary(kind => (string)kind!["name"]!, kind => kind!["rows"]!.AsArray().ToDictionary(row => (string)row!["name"]!, row => row!["value"]!));

        foreach (JsonObject item in Slides.ReadAll(deck).Values)
        {
            Dictionary<string, JsonNode> rows = declared[(string)item["kind"]!];
            foreach ((string name, JsonNode? value) in item["props"]!.AsObject())
            {
                Assert.True(rows.ContainsKey(name), $"{item["at"]} reads {name}, which its kind does not declare");
                Assert.Empty(ResultSchemaTests.Violations(rows[name], value, $"{item["at"]}.{name}"));
            }
        }
    }

    [Fact]
    public void Reading_at_a_shape_gives_that_shape_and_what_lies_below_it()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string oval = Deck.At(deck, 1, "Oval");

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--at", oval));

        Assert.Equal([oval, $"{oval}/paragraph/1", $"{oval}/paragraph/1/run/1"], Slides.Addresses(result));
    }

    [Fact]
    public void Kind_keeps_only_the_named_kinds()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--kind", "slide", "--kind", "notes"));

        Assert.Equal(["slide/1", "slide/1/notes", "slide/2", "slide/3"], Slides.Addresses(result));
    }

    [Fact]
    public void A_window_ends_with_next_and_reading_from_it_continues_where_it_stopped()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string[] all = Slides.Addresses(Slides.Success(Slides.Run("slides", "read", deck)));

        JsonObject first = Slides.Success(Slides.Run("slides", "read", deck, "--limit", "3"));
        JsonObject rest = Slides.Success(Slides.Run("slides", "read", deck, "--from", (string)first["next"]!));

        Assert.Equal(all[..3], Slides.Addresses(first));
        Assert.Equal(all[3], (string?)first["next"]);
        Assert.Equal(all[3..], Slides.Addresses(rest));
        Assert.False(rest.ContainsKey("next"));
    }

    private static string TypeOf(IShape shape) => shape switch
    {
        IPictureFrame => "pictureFrame",
        IConnector => "connector",
        IAutoShape => "autoShape",
        ITable => "table",
        IGroupShape => "group",
        _ => throw new ArgumentException($"no type for {shape.GetType()}"),
    };
}

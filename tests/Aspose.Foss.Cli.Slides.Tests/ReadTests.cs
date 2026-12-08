using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ReadTests
{
    [Fact]
    public void Reading_a_presentation_lists_it_then_each_slide_followed_by_its_shapes_in_document_order()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int title = Deck.IdOf(deck, 0, "Title");
        int plain = Deck.IdOf(deck, 0, "Plain");
        int body = Deck.IdOf(deck, 1, "Body");

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck));

        Assert.Equal("pptx", (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
        Assert.Equal(
            ["presentation", "slide/1", $"slide/1/shape/{title}", $"slide/1/shape/{plain}", "slide/2", $"slide/2/shape/{body}", "slide/3"],
            Slides.Addresses(result));
        Assert.Equal(
            ["presentation", "slide", "shape", "shape", "slide", "shape", "slide"],
            Slides.Objects(result).Select(item => (string?)item["kind"]));
        Assert.False(result.ContainsKey("next"));
    }

    [Fact]
    public void Slides_are_addressed_from_one_in_the_order_of_the_file()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--kind", "slide"));

        Assert.Equal(
            [("slide/1", "First"), ("slide/2", "Second"), ("slide/3", "Third")],
            Slides.Objects(result).Select(item => ((string?)item["at"], (string?)item["props"]!["name"])));
    }

    [Fact]
    public void Every_row_of_every_kind_is_read_in_its_stated_form()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int title = Deck.IdOf(deck, 0, "Title");

        JsonObject[] objects = Slides.Objects(Slides.Success(Slides.Run("slides", "read", deck)));

        JsonObject presentation = Props(objects, "presentation");
        Assert.Equal(["slideCount"], presentation.Select(row => row.Key).Order(StringComparer.Ordinal));
        Assert.Equal(JsonValueKind.Number, presentation["slideCount"]!.GetValueKind());
        Assert.Equal(3, (int)presentation["slideCount"]!);

        JsonObject slide = Props(objects, "slide/1");
        Assert.Equal(["hidden", "name"], slide.Select(row => row.Key).Order(StringComparer.Ordinal));
        Assert.Equal("First", (string?)slide["name"]);
        Assert.Equal(JsonValueKind.False, slide["hidden"]!.GetValueKind());

        JsonObject shape = Props(objects, $"slide/1/shape/{title}");
        Assert.Equal(["height", "name", "text", "width", "x", "y"], shape.Select(row => row.Key).Order(StringComparer.Ordinal));
        Assert.Equal("Title", (string?)shape["name"]);
        Assert.Equal("Hello world", (string?)shape["text"]);
        Assert.Equal([72.0, 36.0, 288.0, 54.0], new[] { "x", "y", "width", "height" }.Select(row => (double)shape[row]!));
    }

    [Fact]
    public void Only_an_auto_shape_with_a_text_frame_has_a_text_row()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeFrameless(workspace.PathOf("deck.pptx"));

        JsonObject[] shapes = Slides.Objects(Slides.Success(Slides.Run("slides", "read", deck, "--kind", "shape")));

        Assert.Equal(
            [("Label", true), ("Bare", false), ("Link", false)],
            shapes.Select(shape => ((string?)shape["props"]!["name"], shape["props"]!.AsObject().ContainsKey("text"))));
    }

    [Fact]
    public void Reading_at_a_slide_gives_that_slide_and_its_shapes_only()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int body = Deck.IdOf(deck, 1, "Body");

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--at", "slide/2"));

        Assert.Equal(["slide/2", $"slide/2/shape/{body}"], Slides.Addresses(result));
    }

    [Fact]
    public void Reading_at_a_shape_gives_that_shape_only()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int plain = Deck.IdOf(deck, 0, "Plain");

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--at", $"slide/1/shape/{plain}"));

        JsonObject only = Assert.Single(Slides.Objects(result));
        Assert.Equal("shape", (string?)only["kind"]);
        Assert.Equal("Plain", (string?)only["props"]!["name"]);
    }

    [Fact]
    public void Kind_keeps_only_the_named_kinds()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject result = Slides.Success(Slides.Run("slides", "read", deck, "--kind", "shape"));

        Assert.Equal(["shape", "shape", "shape"], Slides.Objects(result).Select(item => (string?)item["kind"]));
    }

    [Fact]
    public void A_window_ends_with_next_and_reading_from_it_continues_where_it_stopped()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int title = Deck.IdOf(deck, 0, "Title");
        int plain = Deck.IdOf(deck, 0, "Plain");
        int body = Deck.IdOf(deck, 1, "Body");

        JsonObject first = Slides.Success(Slides.Run("slides", "read", deck, "--limit", "3"));
        JsonObject rest = Slides.Success(Slides.Run("slides", "read", deck, "--from", (string)first["next"]!));

        Assert.Equal(["presentation", "slide/1", $"slide/1/shape/{title}"], Slides.Addresses(first));
        Assert.Equal($"slide/1/shape/{plain}", (string?)first["next"]);
        Assert.Equal([$"slide/1/shape/{plain}", "slide/2", $"slide/2/shape/{body}", "slide/3"], Slides.Addresses(rest));
        Assert.False(rest.ContainsKey("next"));
    }

    private static JsonObject Props(JsonObject[] objects, string at) =>
        objects.Single(item => (string?)item["at"] == at)["props"]!.AsObject();
}

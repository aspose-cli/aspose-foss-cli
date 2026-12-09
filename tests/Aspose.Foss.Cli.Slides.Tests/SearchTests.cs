using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

public class SearchTests
{
    [Fact]
    public void Search_finds_the_pattern_in_shape_text_with_its_row_and_offset()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int title = Deck.IdOf(deck, 0, "Title");
        int body = Deck.IdOf(deck, 1, "Body");

        JsonObject result = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "world"));

        Assert.Equal(
            [($"slide/1/shape/{title}", "text", "world", 6), ($"slide/2/shape/{body}", "text", "world", 0)],
            Hits(result));
        Assert.False(result.ContainsKey("next"));
    }

    [Fact]
    public void A_pattern_found_nowhere_gives_no_hits_and_no_next()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject result = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "absent"));

        Assert.Empty(result["hits"]!.AsArray());
        Assert.False(result.ContainsKey("next"));
    }

    [Fact]
    public void Search_looks_only_in_shapes_with_a_text_frame()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeFrameless(workspace.PathOf("deck.pptx"));
        int label = Deck.IdOf(deck, 0, "Label");

        JsonObject result = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "frame"));

        Assert.Equal([($"slide/1/shape/{label}", "text", "frame", 6)], Hits(result));
    }

    [Fact]
    public void A_search_window_ends_with_next_at_the_following_object_and_searching_from_it_continues()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        int title = Deck.IdOf(deck, 0, "Title");
        int body = Deck.IdOf(deck, 1, "Body");

        JsonObject first = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "world", "--limit", "1"));
        JsonObject rest = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "world", "--from", (string)first["next"]!));

        Assert.Equal([($"slide/1/shape/{title}", "text", "world", 6)], Hits(first));
        string[] order = Slides.Addresses(Expect.Success(Slides.Run("slides", "read", deck)));
        Assert.Equal(order[Array.IndexOf(order, $"slide/1/shape/{title}") + 1], (string?)first["next"]);
        Assert.Equal([($"slide/2/shape/{body}", "text", "world", 0)], Hits(rest));
        Assert.False(rest.ContainsKey("next"));
    }

    [Fact]
    public void Search_looks_in_the_text_of_cells_notes_and_comments_too()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string grid = Deck.At(deck, 1, "Grid");

        JsonObject result = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "note|Agreed|r3c3", "--regex"));

        Assert.Equal(
            [("slide/1/notes", "text", "note", 8), ($"{grid}/cell/3/3", "text", "r3c3", 0), ("slide/2/comment/1", "text", "Agreed", 0)],
            Hits(result));
    }

    private static (string?, string?, string?, int)[] Hits(JsonObject result) =>
        [.. result["hits"]!.AsArray().Select(hit => ((string?)hit!["at"], (string?)hit["row"], (string?)hit["text"], (int)hit["offset"]!))];
}

using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class SearchTests
{
    [Fact]
    public void Search_finds_text_on_its_page_with_the_engines_rectangle_and_no_offset()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        Rectangle expected = Assert.Single(Engine.Find(file, "Beta")).Rect;

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "Beta"));

        Assert.Equal("pdf", (string?)result["format"]);
        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal("page/2", (string?)hit["at"]);
        Assert.Equal("text", (string?)hit["row"]);
        Assert.Equal("Beta", (string?)hit["text"]);
        double[] rect = [.. ((string)hit["rect"]!).Split(' ').Select(part => double.Parse(part, CultureInfo.InvariantCulture))];
        Assert.Equal(4, rect.Length);
        Assert.Equal(expected.LLX, rect[0], 0.01);
        Assert.Equal(expected.LLY, rect[1], 0.01);
        Assert.Equal(expected.URX, rect[2], 0.01);
        Assert.Equal(expected.URY, rect[3], 0.01);
        Assert.False(hit.ContainsKey("offset"));
        Assert.Null(result["next"]);
    }

    [Fact]
    public void Search_ignores_case_by_default()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "bETA"));

        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal("page/2", (string?)hit["at"]);
        Assert.Equal("Beta", (string?)hit["text"]);
    }

    [Fact]
    public void Search_with_match_case_finds_only_the_same_case()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "beta");

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "beta", "--match-case"));

        Assert.Equal(["page/3"], Cli.Objects(result["hits"]).Select(hit => (string)hit["at"]!));
    }

    [Fact]
    public void Search_without_a_hit_gives_no_hits_and_no_next()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "Omega"));

        Assert.Empty(result["hits"]!.AsArray());
        Assert.Null(result["next"]);
    }

    [Fact]
    public void Search_with_regex_matches_by_pattern()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Order 1234 shipped", "No numbers here");

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "[0-9]{4}", "--regex"));

        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal("page/1", (string?)hit["at"]);
        Assert.Equal("1234", (string?)hit["text"]);
    }

    [Fact]
    public void Search_in_windows_gives_next_and_continues_from_it_to_the_end()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Item one", "Item two", "Item three");

        JsonObject first = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--limit", "2"));
        JsonObject second = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--limit", "2", "--from", (string)first["next"]!));

        Assert.Equal(["page/1", "page/2"], Cli.Objects(first["hits"]).Select(hit => (string)hit["at"]!));
        Assert.Equal("page/3", (string?)first["next"]);
        Assert.Equal(["page/3"], Cli.Objects(second["hits"]).Select(hit => (string)hit["at"]!));
        Assert.Null(second["next"]);
    }

    [Fact]
    public void Search_at_a_page_finds_only_the_hits_on_that_page()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Item one", "Item two", "Item three");

        JsonObject result = Cli.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--at", "page/2"));

        Assert.Equal(["page/2"], Cli.Objects(result["hits"]).Select(hit => (string)hit["at"]!));
    }
}

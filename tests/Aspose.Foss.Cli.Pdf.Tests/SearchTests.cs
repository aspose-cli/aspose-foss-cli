using System.Diagnostics;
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

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Beta"));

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

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "bETA"));

        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal("page/2", (string?)hit["at"]);
        Assert.Equal("Beta", (string?)hit["text"]);
    }

    [Fact]
    public void Search_with_match_case_finds_only_the_same_case()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "beta");

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "beta", "--match-case"));

        Assert.Equal(["page/3"], Cli.Objects(result["hits"]).Select(hit => (string)hit["at"]!));
    }

    [Fact]
    public void Search_without_a_hit_gives_no_hits_and_no_next()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Omega"));

        Assert.Empty(result["hits"]!.AsArray());
        Assert.Null(result["next"]);
    }

    [Fact]
    public void Search_with_regex_matches_by_pattern()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Order 1234 shipped", "No numbers here");

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "[0-9]{4}", "--regex"));

        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal("page/1", (string?)hit["at"]);
        Assert.Equal("1234", (string?)hit["text"]);
        Assert.False(string.IsNullOrEmpty((string?)hit["rect"]));
    }

    [Fact]
    public void Search_with_regex_honors_match_case_and_returns_rects()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Order ABC-123", "Order abc-456");

        JsonObject[] insensitive = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "abc-[0-9]{3}", "--regex"))["hits"]);
        JsonObject[] sensitive = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "abc-[0-9]{3}", "--regex", "--match-case"))["hits"]);

        Assert.Equal([("page/1", "ABC-123"), ("page/2", "abc-456")], insensitive.Select(hit => ((string)hit["at"]!, (string)hit["text"]!)));
        Assert.All(insensitive, hit => Assert.False(string.IsNullOrEmpty((string?)hit["rect"])));
        JsonObject only = Assert.Single(sensitive);
        Assert.Equal(("page/2", "abc-456"), ((string)only["at"]!, (string)only["text"]!));
        Assert.False(string.IsNullOrEmpty((string?)only["rect"]));
    }

    [Fact]
    public void Search_with_backtracking_regex_times_out_promptly_as_OPTION_INVALID()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), new string('a', 30) + "!");

        Stopwatch stopwatch = Stopwatch.StartNew();
        CliRun run = Cli.Run("pdf", "search", file, "--pattern", "(a+)+b", "--regex");
        stopwatch.Stop();

        Expect.Failure(run, "OPTION_INVALID", 2);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"regex timeout took {stopwatch.Elapsed}");
    }

    [Theory]
    [InlineData(0, "1 0 0 1 0 0")]
    [InlineData(90, "1 0 0 1 0 0")]
    [InlineData(90, "0 1 -1 0 612 0")]
    public void A_hit_that_runs_over_two_lines_has_its_text_and_no_rect_and_one_in_two_pieces_on_a_line_has_a_rect(int rotate, string matrix)
    {
        using var workspace = new Workspace();
        string file = Samples.OnePage(workspace.PathOf("in.pdf"), $"/MediaBox [0 0 612 792] /Rotate {rotate}", $"""
            {matrix} cm
            BT /F1 12 Tf 72 500 Td (One LAB) Tj (EL here) Tj ET
            BT /F1 12 Tf 72 400 Td (This line ends in LAB) Tj 0 -16 Td (EL starts this one) Tj ET
            """);

        JsonObject[] hits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", @"LAB\s*EL", "--regex"))["hits"]);

        Assert.Equal(2, hits.Length);
        Assert.All(hits, hit => Assert.Matches(@"^LAB\s*EL$", (string?)hit["text"]));
        Assert.Equal([true, false], hits.Select(hit => hit.ContainsKey("rect")));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-3)]
    public void A_hit_that_holds_raised_or_lowered_text_has_its_text_and_no_rect_and_the_text_beside_it_has_a_rect(int rise)
    {
        using var workspace = new Workspace();
        string file = Samples.OnePage(
            workspace.PathOf("in.pdf"),
            "/MediaBox [0 0 612 792]",
            $"BT /F1 12 Tf 72 700 Td (Total) Tj {rise} Ts (89) Tj 0 Ts ( due) Tj ET");

        (string? Text, bool HasRect)[] hits = [.. new[] { "89", "Total89", "Total", "due" }.Select(text =>
        {
            JsonObject hit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", text))["hits"]));
            return ((string?)hit["text"], hit.ContainsKey("rect"));
        })];

        Assert.Equal([("89", false), ("Total89", false), ("Total", true), ("due", true)], hits);
    }

    [Fact]
    public void Search_in_windows_gives_next_and_continues_from_it_to_the_end()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Item one", "Item two", "Item three");

        JsonObject first = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--limit", "2"));
        JsonObject second = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--limit", "2", "--from", (string)first["next"]!));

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

        JsonObject result = Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Item", "--at", "page/2"));

        Assert.Equal(["page/2"], Cli.Objects(result["hits"]).Select(hit => (string)hit["at"]!));
    }

    [Theory]
    [InlineData("", false, false)]
    [InlineData("^", true, false)]
    [InlineData(".*", true, true)]
    public void Empty_and_zero_width_patterns_never_emit_empty_text_or_degenerate_rects(string pattern, bool regex, bool expectHits)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string[] args = regex
            ? ["pdf", "search", file, "--pattern", pattern, "--regex"]
            : ["pdf", "search", file, "--pattern", pattern];

        JsonObject[] hits = Cli.Objects(Expect.Success(Cli.Run(args))["hits"]);

        Assert.Equal(expectHits, hits.Length > 0);
        Assert.All(hits, hit =>
        {
            Assert.NotEmpty((string)hit["text"]!);
            if (hit["rect"] is JsonNode node)
            {
                double[] rect = [.. ((string)node!).Split(' ').Select(part => double.Parse(part, CultureInfo.InvariantCulture))];
                Assert.Equal(4, rect.Length);
                Assert.True(rect[2] > rect[0] && rect[3] > rect[1], $"degenerate rect: {node}");
            }
        });
    }
}

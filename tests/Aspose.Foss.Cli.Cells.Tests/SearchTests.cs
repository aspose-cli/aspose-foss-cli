using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class SearchTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public SearchTests() => book = Book.Write(workspace);

    public void Dispose() => workspace.Dispose();

    private JsonArray Hits(params string[] options) => Cli.Success(["cells", "search", book, .. options])["hits"]!.AsArray();

    private JsonArray InRow(params string[] options) => Hits(["--at", Book.Row, .. options]);

    private static (string At, string Row, string Text, int Offset) Hit(JsonNode? hit) =>
        ((string)hit!["at"]!, (string)hit["row"]!, (string)hit["text"]!, (int)hit["offset"]!);

    [Fact]
    public void A_hit_names_the_cell_under_the_range_the_text_row_the_matched_text_and_its_offset()
    {
        JsonArray hits = InRow("--pattern", Book.Text);

        Assert.Equal(
            [($"{Book.Row}/cell/A1", "text", "hello", 0), ($"{Book.Row}/cell/A2", "text", "Hello", 4)],
            hits.Select(Hit));
    }

    [Fact]
    public void Match_case_tells_upper_from_lower_case()
    {
        JsonArray hits = InRow("--pattern", Book.Text, "--match-case");

        Assert.Equal([$"{Book.Row}/cell/A1"], Cli.Ats(hits));
    }

    [Fact]
    public void A_pattern_is_a_regular_expression_only_with_regex()
    {
        Assert.Equal([($"{Book.Row}/cell/A2", "text", "Say", 0)], InRow("--pattern", "S.y", "--regex").Select(Hit));
        Assert.Empty(InRow("--pattern", "S.y"));
    }

    [Fact]
    public void Chinese_text_is_found_at_its_position_in_the_cell_text()
    {
        Assert.Equal([($"{Book.Row}/cell/H1", "text", "文本", 2)], InRow("--pattern", "文本").Select(Hit));
    }

    [Fact]
    public void A_search_with_no_hit_succeeds_with_no_hits_and_no_next()
    {
        JsonObject result = Cli.Success("cells", "search", book, "--at", Book.Row, "--pattern", "absent");

        Assert.Empty(result["hits"]!.AsArray());
        Assert.Null(result["next"]);
    }

    [Fact]
    public void A_search_or_a_read_of_cells_that_names_no_range_warns_of_the_two_addresses_that_reach_them()
    {
        JsonObject everywhere = Cli.Success("cells", "search", book, "--pattern", Book.Text);
        JsonObject inRange = Cli.Success("cells", "search", book, "--pattern", Book.Text, "--at", Book.Row);
        JsonObject cells = Cli.Success("cells", "read", book, "--kind", "cell");
        JsonObject objects = Cli.Success("cells", "read", book);

        Assert.Empty(everywhere["hits"]!.AsArray());
        Assert.Empty(Cli.Objects(cells));
        Assert.All([everywhere, cells], result =>
        {
            JsonNode warning = Assert.Single(result["warnings"]!.AsArray())!;
            Assert.Equal("NOT_LISTED", (string?)warning["code"]);
            string message = (string)warning["message"]!;
            Assert.Contains("sheet/<name>/cell/<a1>, sheet/<name>/range/<a1:a1>", message);
            Assert.Equal(2, Regex.Count(message, "sheet/"));
        });
        Assert.Contains($"{Book.Row}/cell/A1", Cli.Ats(inRange["hits"]!.AsArray()));
        Assert.All([inRange, objects], result => Assert.Null(result["warnings"]));
    }

    [Fact]
    public void A_search_without_at_looks_in_names_comment_notes_and_hyperlink_addresses_and_texts()
    {
        string rich = RichBook.Write(workspace.PathOf("rich.xlsx"));
        string sheet = $"sheet/{RichBook.Sheet}";

        JsonArray hits = Cli.Success("cells", "search", rich, "--match-case", "--regex", "--pattern", "Report|total|example")["hits"]!.AsArray();

        Assert.Equal(
            [
                ($"{sheet}/name/Local", "formula", "Report", 0),
                ($"{sheet}/comment/C3", "note", "total", 10),
                ($"{sheet}/hyperlink/D2", "address", "example", 8),
                ($"{sheet}/hyperlink/D2", "textToDisplay", "Report", 0),
                ("name/Total", "formula", "Report", 0),
            ],
            hits.Select(Hit));
    }
}

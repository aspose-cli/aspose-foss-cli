using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Cells.Tests;

public class SchemaTests
{
    private static JsonObject Ops() => Cli.Success("schema", "cells/ops");

    private static IEnumerable<JsonNode> Kinds() => Ops()["kinds"]!.AsArray().Select(kind => kind!);

    private static IEnumerable<JsonNode> Rows(JsonNode kind) => kind["rows"]!.AsArray().Select(row => row!);

    private static bool True(JsonNode node, string name) => node[name] is JsonNode value && (bool)value;

    [Fact]
    public void The_ops_document_declares_the_workbook_root_first_and_exactly_the_four_kinds_with_their_rows()
    {
        JsonObject ops = Ops();

        Assert.Equal("workbook", (string?)ops["root"]);
        Assert.Equal("workbook", (string?)Kinds().First()["name"]);
        Assert.Equal(
            [
                ("cell", "formula,text,type,value"),
                ("range", "columns,rows"),
                ("sheet", "index,name"),
                ("workbook", "sheetCount"),
            ],
            Kinds()
                .Select(kind => ((string)kind["name"]!, string.Join(",", Rows(kind).Select(row => (string)row["name"]!).Order(StringComparer.Ordinal))))
                .OrderBy(kind => kind.Item1, StringComparer.Ordinal));
    }

    [Fact]
    public void Each_kind_lists_every_form_of_its_address()
    {
        Assert.Equal(
            [
                ("cell", "sheet/<name>/cell/<a1>|sheet/<name>/range/<a1:a1>/cell/<a1>"),
                ("range", "sheet/<name>/range/<a1:a1>"),
                ("sheet", "sheet/<name>"),
                ("workbook", "workbook"),
            ],
            Kinds()
                .Select(kind => ((string)kind["name"]!, string.Join("|", Cli.Strings(kind["addresses"]).Order(StringComparer.Ordinal))))
                .OrderBy(kind => kind.Item1, StringComparer.Ordinal));
    }

    [Fact]
    public void Nothing_can_be_set_added_deleted_moved_or_done()
    {
        JsonObject ops = Ops();

        Assert.Empty(ops["adds"]!.AsArray());
        Assert.Empty(ops["actions"]!.AsArray());
        Assert.All(Kinds(), kind => Assert.False(True(kind, "delete") || True(kind, "move"), kind.ToJsonString()));
        Assert.All(Kinds().SelectMany(Rows), row => Assert.False(True(row, "set"), row.ToJsonString()));
    }

    [Fact]
    public void The_workbook_its_sheets_and_the_cells_of_a_range_are_listed_and_a_range_is_not()
    {
        Assert.Equal(["cell", "sheet", "workbook"],Kinds().Where(kind => True(kind, "listed")).Select(kind => (string)kind["name"]!).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_search_looks_only_in_the_text_of_a_cell()
    {
        Assert.Equal(
            [("cell", "text")],
            Kinds().SelectMany(kind => Rows(kind).Where(row => True(row, "searched")).Select(row => ((string)kind["name"]!, (string)row["name"]!))));
    }
}

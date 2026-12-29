using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Tables and merges cannot violate Excel's grid limits or overlap each other, and a table with a
// header row must keep at least one data row.
public sealed class TableBoundaryTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public TableBoundaryTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void Show_totals_overflowing_the_last_worksheet_row_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1048575", "values": [["Item", "Amount"], ["Pen", 2]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A1048575:B1048576", "hasHeaders": true}}""",
            """{"set": "sheet/Sheet1/table/1", "props": {"showTotals": true}}""");

        Assert.Equal("sheet/Sheet1/table/1", (string?)error["details"]!["at"]);
    }

    [Fact]
    public void Show_totals_overlapping_an_adjacent_table_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [["A", "B"], [1, 2], ["C", "D"], [3, 4]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A1:B2", "hasHeaders": true}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A3:B4", "hasHeaders": true}}""",
            """{"set": "sheet/Sheet1/table/1", "props": {"showTotals": true}}""");

        Assert.Contains((string?)error["details"]!["at"], new[] { "sheet/Sheet1/table/1", "sheet/Sheet1/table/2" });
    }

    [Fact]
    public void A_one_row_header_table_with_no_data_row_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [["Region", "Total"]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A1:B1", "hasHeaders": true}}""");

        Assert.Equal("sheet/Sheet1/table/1", (string?)error["details"]!["at"]);
    }

    [Fact]
    public void A_merge_overlapping_a_table_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [["Region", "Total"], ["East", 1]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A1:B2", "hasHeaders": true}}""",
            """{"add": "merge", "in": "sheet/Sheet1", "args": {"area": "B2:C2"}}""");

        Assert.Equal("sheet/Sheet1/table/1", (string?)error["details"]!["at"]);
    }

    [Fact]
    public void A_one_cell_merge_is_OPS_INVALID_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            """{"set": "sheet/Sheet1/cell/A2", "props": {"value": "kept"}}""",
            """{"add": "merge", "in": "sheet/Sheet1", "args": {"area": "A1:A1"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }
}

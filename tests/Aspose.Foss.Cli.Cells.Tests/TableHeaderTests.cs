using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Excel takes a table's column names from its header cells. Unless they are distinct, non-empty text
// the engine writes names that do not match the cells, and Excel repairs the file on opening it.
public sealed class TableHeaderTests : IDisposable
{
    private const string AddTable = """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "B2:D4", "hasHeaders": true}}""";

    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    // In every row, C2 is the header cell at fault: a number, empty, a repeat, a repeat in another case.
    [Theory]
    [InlineData("""["Region", 2026, "Total"]""")]
    [InlineData("""["Region", null, "Total"]""")]
    [InlineData("""["Region", "Region", "Total"]""")]
    [InlineData("""["Region", "REGION", "Total"]""")]
    public void A_header_row_that_is_not_distinct_text_is_FEATURE_UNSUPPORTED_naming_the_cell_and_writes_nothing(string headers)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", workspace.PathOf("book.xlsx"), Values(headers), AddTable);

        Assert.Contains("C2", (string?)error["message"]);
    }

    [Theory]
    [InlineData("""{"set": "sheet/Sheet1/cell/C2", "props": {"value": 7}}""")]
    [InlineData("""{"set": "sheet/Sheet1/cell/C2", "props": {"value": "region"}}""")]
    [InlineData("""{"set": "sheet/Sheet1/cell/C2", "props": {"value": "Quarter", "formula": "\"Quarter\""}}""")]
    public void A_header_cell_that_a_later_operation_of_the_batch_changes_is_held_to_the_same_rule(string change)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", workspace.PathOf("book.xlsx"), Values("""["Region", "Quarter", "Total"]"""), AddTable, change);

        Assert.Contains("C2", (string?)error["message"]);
    }

    [Fact]
    public void A_header_cell_holding_a_formula_is_FEATURE_UNSUPPORTED_naming_the_cell_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", workspace.PathOf("book.xlsx"),
            Values("""["Region", "Quarter", "Total"]"""),
            """{"set": "sheet/Sheet1/cell/C2", "props": {"value": "Quarter", "formula": "\"Quarter\""}}""",
            AddTable);

        Assert.Equal("sheet/Sheet1/table/1", (string?)error["details"]!["at"]);
        Assert.Contains("C2", (string?)error["message"]);
    }

    [Fact]
    public void A_header_row_of_distinct_text_makes_a_table_whose_column_names_are_its_header_cells()
    {
        string book = workspace.PathOf("book.xlsx");

        Cli.Create(book, Values("""["Region", "Quarter", "Total"]"""), AddTable);

        (_, string[] columns, string[] headers) = Assert.Single(SavedPackage.TableHeaders(book));
        Assert.Equal(["Region", "Quarter", "Total"], headers);
        Assert.Equal(headers, columns);
    }

    [Fact]
    public void A_table_without_a_header_row_takes_any_first_row()
    {
        string book = workspace.PathOf("book.xlsx");

        Cli.Create(book, Values("""[2026, null, 2026]"""), """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "B2:D4", "hasHeaders": false}}""");

        Assert.True(File.Exists(book));
    }

    /// <summary>Writes these headers into B2:D2 and two rows of data under them.</summary>
    private static string Values(string headers) =>
        $$$"""{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [{{{headers}}}, ["East", 1, 2], ["West", 3, 4]]}}""";
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The engine names a table's columns from its header cells when the table is added, never after, and
// Excel repairs a file whose column names are not its header cells. So a header row is written before
// the table, as text that a column name holds unchanged.
public sealed class TableHeaderTextTests : IDisposable
{
    private const string AddTable = """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "B2:D4", "hasHeaders": true}}""";
    private const string Table = "sheet/Sheet1/table/1";

    private readonly Workspace workspace = new();
    private readonly string book;

    public TableHeaderTextTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Theory]
    // The whole row, after the table: every header cell is at fault, the first of them is named.
    [InlineData("""[null, null, null]""", """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [["Region", "Quarter", "Total"]]}}""", "B2")]
    // One cell after the table, the others before it.
    [InlineData("""["Region", null, "Total"]""", """{"set": "sheet/Sheet1/cell/C2", "props": {"value": "Quarter"}}""", "C2")]
    public void A_header_written_after_the_table_was_added_is_FEATURE_UNSUPPORTED_even_as_distinct_text(string headersBefore, string writtenAfter, string cell)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Values(JsonNode.Parse(headersBefore)!.AsArray()), AddTable, writtenAfter);

        Assert.Equal(Table, (string?)error["details"]!["at"]);
        Assert.Contains(cell, (string?)error["message"]);
    }

    [Theory]
    [InlineData("Quar\rter")]
    [InlineData("Quarter\r\n")]
    public void A_header_cell_holding_a_carriage_return_is_FEATURE_UNSUPPORTED(string header)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Values(new JsonArray("Region", header, "Total")), AddTable);

        Assert.Equal(Table, (string?)error["details"]!["at"]);
        Assert.Contains("C2", (string?)error["message"]);
    }

    [Fact]
    public void A_header_cell_may_break_its_line_with_a_line_feed()
    {
        Cli.Create(book, Values(new JsonArray("Region", "Quar\nter", "Total")), AddTable);

        (_, string[] columns, string[] headers) = Assert.Single(SavedPackage.TableHeaders(book));
        Assert.Equal(["Region", "Quar\nter", "Total"], headers);
        Assert.Equal(headers, columns);
    }

    // A column name holds at most 255 characters.
    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void A_header_cell_is_held_to_the_255_characters_of_a_column_name(int length, bool written)
    {
        string header = new('q', length);

        if (written)
        {
            Cli.Create(book, Values(new JsonArray("Region", header, "Total")), AddTable);

            (_, string[] columns, string[] headers) = Assert.Single(SavedPackage.TableHeaders(book));
            Assert.Equal(["Region", header, "Total"], headers);
            Assert.Equal(headers, columns);
        }
        else
        {
            JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Values(new JsonArray("Region", header, "Total")), AddTable);

            Assert.Equal(Table, (string?)error["details"]!["at"]);
            Assert.Contains("C2", (string?)error["message"]);
        }
    }

    /// <summary>Writes these headers into B2:D2 and two rows of data under them.</summary>
    private static string Values(JsonArray headers) =>
        new JsonObject
        {
            ["do"] = "write_values",
            ["args"] = new JsonObject
            {
                ["cell"] = "sheet/Sheet1/cell/B2",
                ["values"] = new JsonArray(headers, new JsonArray("East", 1, 2), new JsonArray("West", 3, 4)),
            },
        }.ToJsonString();
}

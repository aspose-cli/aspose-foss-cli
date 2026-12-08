using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The rules of one create batch that Cells adds to the table language.
public sealed class OpsTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public OpsTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("""{"delete": "sheet/Sheet1"}""", "sheet")]
    [InlineData("""{"move": "sheet/Sheet1", "to": 0}""", "sheet")]
    public void Nothing_can_be_deleted_or_moved(string op, string kind)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, op);

        Assert.Equal((0, kind), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
    }

    // The second object lies above and left of the first, so an engine that orders by position would
    // number it first; the contract numbers objects in the order they were added.
    [Theory]
    [InlineData("hyperlink", """{"area": "C3:C3", "address": "first"}""", """{"area": "A1:A1", "address": "second"}""", "area")]
    [InlineData("validation", """{"area": "C3:C4"}""", """{"area": "A1:A2"}""", "areas")]
    [InlineData("conditionalFormatting", """{"area": "C3:C4", "type": "Expression", "formula1": "1"}""", """{"area": "A1:A2", "type": "Expression", "formula1": "2"}""", "areas")]
    [InlineData("table", """{"area": "C3:D4", "hasHeaders": true}""", """{"area": "A1:B2", "hasHeaders": true}""", "area")]
    [InlineData("shape", """{"type": "Heart", "area": "C3:D4"}""", """{"type": "Moon", "area": "A1:B2"}""", "anchor")]
    public void An_ordinal_object_is_numbered_from_one_and_appended_after_those_there_are(string kind, string first, string second, string area)
    {
        JsonArray ops = Cli.Create(
            book,
            $$"""{"add": "{{kind}}", "in": "sheet/Sheet1", "args": """ + first + "}",
            $$"""{"add": "{{kind}}", "in": "sheet/Sheet1", "args": """ + second + "}");

        Assert.Equal([$"sheet/Sheet1/{kind}/1", $"sheet/Sheet1/{kind}/2"], Cli.Ats(ops));
        Assert.StartsWith("C3", (string?)ops[0]!["now"]![area]);
        JsonArray saved = Cli.Objects(Cli.Success("cells", "read", book, "--kind", kind));
        Assert.Equal(ops.Select(op => (op!["at"]!.ToJsonString(), op["now"]!.ToJsonString())), saved.Select(found => (found!["at"]!.ToJsonString(), found["props"]!.ToJsonString())));
    }

    [Fact]
    public void An_invalid_sheet_name_is_refused_and_nothing_is_written()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "fine"}}""",
            """{"set": "sheet/Sheet1", "props": {"name": "a/b"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData("""{"set": "workbook", "props": {"sheetCount": 3}}""", "sheetCount")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"text": "x"}}""", "text")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"colour": "x"}}""", "colour")]
    public void A_row_that_is_read_only_or_not_declared_is_refused_naming_it(string op, string row)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, op);

        Assert.Equal(row, (string?)error["details"]!["requested"]);
    }

    [Fact]
    public void An_add_the_parent_does_not_take_is_refused_naming_the_adds_it_takes()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, """{"add": "merge", "in": "workbook", "args": {"area": "A1:B1"}}""");

        Assert.Equal("merge", (string?)error["details"]!["requested"]);
        Assert.Equal(["name", "sheet"], Cli.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_engine_refusal_late_in_the_batch_leaves_nothing_written()
    {
        Cli.CreateFails("ENGINE_ERROR", book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "fine"}}""",
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}}""",
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}}""");
    }

    [Fact]
    public void Ops_apply_in_order_so_a_later_set_of_a_row_wins()
    {
        Cli.Create(
            book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "first"}}""",
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "second"}}""");

        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Assert.Equal("second", workbook.Worksheets[0].Cells["A1"].Value);
    }
}

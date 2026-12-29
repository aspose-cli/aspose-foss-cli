using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Input bounds enforced at the ops and file boundaries so illegal OOXML and corrupt media are refused
// before any file is written.
public sealed class InputBoundsTests : IDisposable
{
    private const string First = """{"set": "sheet/Sheet1/cell/A2", "props": {"value": "first"}}""";

    private readonly Workspace workspace = new();
    private readonly string book;

    public InputBoundsTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(500)]
    public void Font_size_out_of_bounds_is_OPS_INVALID_in_set_and_apply_style(double size)
    {
        JsonObject set = Cli.CreateFails("OPS_INVALID", book, First,
            $$$"""{"set": "sheet/Sheet1/cell/A1/style", "props": {"font.size": {{{size}}}}}""");
        JsonObject applied = Cli.CreateFails("OPS_INVALID", book, First,
            $$$$"""{"do": "apply_style", "args": {"range": "sheet/Sheet1/range/A1:A1", "style": {"font.size": {{{{size}}}}}}}""");

        Assert.Equal(1, (int)set["details"]!["index"]!);
        Assert.Equal(1, (int)applied["details"]!["index"]!);
    }

    [Fact]
    public void Empty_font_name_is_OPS_INVALID()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First,
            """{"set": "sheet/Sheet1/cell/A1/style", "props": {"font.name": ""}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Adding_a_picture_with_non_image_bytes_fails_with_FILE_CORRUPT_and_writes_nothing()
    {
        string bad = workspace.PathOf("bad.png");
        File.WriteAllText(bad, "not a png");
        string ops = Cli.OpsDocument(new JsonObject
        {
            ["add"] = "picture",
            ["in"] = "sheet/Sheet1",
            ["args"] = new JsonObject { ["image"] = bad, ["area"] = "B2:D8" },
        }.ToJsonString());

        JsonObject error = Cli.Failure("FILE_CORRUPT", 3, "cells", "create", "--ops", ops, "--out", book);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(book));
    }

    [Theory]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"formula": "=1+1"}}""")]
    [InlineData("""{"add": "name", "in": "workbook", "args": {"name": "Total", "formula": "=Sheet1!$A$1"}}""")]
    [InlineData("""{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "=B2>1"}}""")]
    public void A_leading_equals_on_formula_inputs_is_OPS_INVALID(string op)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First, op);

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void A_leading_equals_on_name_and_rule_formula_sets_is_OPS_INVALID()
    {
        JsonObject name = Cli.CreateFails("OPS_INVALID", book,
            """{"add": "name", "in": "workbook", "args": {"name": "Total", "formula": "Sheet1!$A$1"}}""",
            """{"set": "name/Total", "props": {"formula": "=Sheet1!$B$1"}}""");
        JsonObject rule = Cli.CreateFails("OPS_INVALID", book,
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "B2>1"}}""",
            """{"set": "sheet/Sheet1/conditionalFormatting/B2:B9/rule/1", "props": {"formula1": "=B2>2"}}""");

        Assert.Equal(1, (int)name["details"]!["index"]!);
        Assert.Equal(1, (int)rule["details"]!["index"]!);
    }

    [Theory]
    [InlineData("leftHeader", "Left &C Center")]
    [InlineData("centerHeader", "&L Left")]
    [InlineData("rightHeader", "Title &R Right")]
    [InlineData("leftFooter", "R&&C")]
    [InlineData("centerFooter", "&L&R")]
    [InlineData("rightFooter", "A &C B")]
    public void Page_setup_headers_and_footers_with_section_codes_are_OPS_INVALID(string row, string text)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First,
            $$$"""{"set": "sheet/Sheet1/pageSetup", "props": {"{{{row}}}": "{{{text}}}"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Page_setup_top_margin_with_fine_precision_succeeds_and_reads_back_cleanly()
    {
        JsonArray ops = Cli.Create(book,
            """{"set": "sheet/Sheet1/pageSetup", "props": {"topMargin": 54.00001}}""");

        JsonObject props = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", "sheet/Sheet1/pageSetup")))!["props"]!.AsObject();
        double readBack = (double)ops[0]!["now"]!["topMargin"]!;
        Assert.Equal(readBack, (double)props["topMargin"]!);
        Assert.InRange(readBack, 53.99, 54.01);
    }

    [Fact]
    public void An_empty_hyperlink_address_is_OPS_INVALID_at_the_exact_op_index()
    {
        JsonObject added = Cli.CreateFails("OPS_INVALID", book, First,
            """{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "B2:B2", "address": ""}}""");
        JsonObject set = Cli.CreateFails("OPS_INVALID", book,
            """{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "B2:B2", "address": "https://example.com"}}""",
            """{"set": "sheet/Sheet1/hyperlink/B2", "props": {"address": ""}}""");

        Assert.Equal(1, (int)added["details"]!["index"]!);
        Assert.Equal(1, (int)set["details"]!["index"]!);
    }

    [Theory]
    [InlineData("sheet/Sheet1/row/2", "height", "0")]
    [InlineData("sheet/Sheet1/row/2", "height", "-5")]
    [InlineData("sheet/Sheet1/row/2", "height", "500")]
    [InlineData("sheet/Sheet1/row/2", "height", "1e30")]
    [InlineData("sheet/Sheet1/column/B", "width", "0")]
    [InlineData("sheet/Sheet1/column/B", "width", "-5")]
    [InlineData("sheet/Sheet1/column/B", "width", "300")]
    [InlineData("sheet/Sheet1/column/B", "width", "1e30")]
    public void Out_of_bounds_row_height_and_column_width_are_OPS_INVALID_and_write_nothing(string target, string prop, string jsonValue)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First,
            $$$"""{"set": "{{{target}}}", "props": {"{{{prop}}}": {{{jsonValue}}}}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Setting_row_height_and_column_width_to_null_succeeds()
    {
        JsonArray ops = Cli.Create(book,
            """{"set": "sheet/Sheet1/row/2", "props": {"height": 24}}""",
            """{"set": "sheet/Sheet1/column/B", "props": {"width": 18}}""",
            """{"set": "sheet/Sheet1/row/2", "props": {"height": null}}""",
            """{"set": "sheet/Sheet1/column/B", "props": {"width": null}}""");

        Assert.Equal(4, ops.Count);
        Assert.True(File.Exists(book));
    }

    [Theory]
    [InlineData("row", "height", 409.5)]
    [InlineData("column", "width", 255.0)]
    public void Schema_declares_nullable_bounds_for_row_height_and_column_width(string kindName, string rowName, double expectedMax)
    {
        JsonObject kind = Cli.Success("schema", "cells/ops")["kinds"]!.AsArray()
            .Select(entry => entry!.AsObject())
            .Single(entry => (string?)entry["name"] == kindName);
        JsonObject value = kind["rows"]!.AsArray()
            .Select(row => row!.AsObject())
            .Single(row => (string?)row["name"] == rowName)["value"]!.AsObject();

        Assert.Equal(["number", "null"], Expect.Strings(value["type"]));
        Assert.Equal(0.0, (double)value["exclusiveMinimum"]!);
        Assert.False(value.ContainsKey("minimum"));
        Assert.Equal(expectedMax, (double)value["maximum"]!);
    }

    [Theory]
    [InlineData("sheet/Sheet1", "zoom", "9")]
    [InlineData("sheet/Sheet1", "zoom", "401")]
    [InlineData("sheet/Sheet1/pageSetup", "firstPageNumber", "0")]
    [InlineData("sheet/Sheet1/pageSetup", "firstPageNumber", "-1")]
    [InlineData("sheet/Sheet1/pageSetup", "scale", "9")]
    [InlineData("sheet/Sheet1/pageSetup", "scale", "401")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesWide", "-1")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesTall", "-1")]
    [InlineData("sheet/Sheet1/pageSetup", "topMargin", "-0.1")]
    [InlineData("sheet/Sheet1/pageSetup", "bottomMargin", "-0.1")]
    [InlineData("sheet/Sheet1/pageSetup", "leftMargin", "-0.1")]
    [InlineData("sheet/Sheet1/cell/A1/style", "indentLevel", "-1")]
    [InlineData("sheet/Sheet1/cell/A1/style", "indentLevel", "251")]
    [InlineData("sheet/Sheet1/cell/A1/style", "textRotation", "-1")]
    [InlineData("sheet/Sheet1/cell/A1/style", "textRotation", "181")]
    [InlineData("sheet/Sheet1/cell/A1/style", "textRotation", "254")]
    [InlineData("sheet/Sheet1/cell/A1/style", "textRotation", "256")]
    public void Declared_numeric_bounds_refuse_out_of_range_values_with_OPS_INVALID(string target, string prop, string jsonValue)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First,
            $$$"""{"set": "{{{target}}}", "props": {"{{{prop}}}": {{{jsonValue}}}}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData("sheet/Sheet1", "zoom", "10")]
    [InlineData("sheet/Sheet1", "zoom", "400")]
    [InlineData("sheet/Sheet1/pageSetup", "firstPageNumber", "1")]
    [InlineData("sheet/Sheet1/pageSetup", "firstPageNumber", "null")]
    [InlineData("sheet/Sheet1/pageSetup", "scale", "10")]
    [InlineData("sheet/Sheet1/pageSetup", "scale", "400")]
    [InlineData("sheet/Sheet1/pageSetup", "scale", "null")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesWide", "0")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesWide", "null")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesTall", "0")]
    [InlineData("sheet/Sheet1/pageSetup", "fitToPagesTall", "null")]
    [InlineData("sheet/Sheet1/pageSetup", "topMargin", "0")]
    [InlineData("sheet/Sheet1/pageSetup", "bottomMargin", "0")]
    [InlineData("sheet/Sheet1/cell/A1/style", "indentLevel", "0")]
    [InlineData("sheet/Sheet1/cell/A1/style", "indentLevel", "250")]
    public void Declared_numeric_bounds_accept_boundary_and_nullable_values(string target, string prop, string jsonValue)
    {
        JsonObject created = Cli.Success("cells", "create", "--ops",
            Cli.OpsDocument($$$"""{"set": "{{{target}}}", "props": {"{{{prop}}}": {{{jsonValue}}}}}"""),
            "--out", book);
        JsonObject read = Cli.Success("cells", "read", book, "--at", target);

        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", created);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", read);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    [InlineData(255)]
    public void Style_text_rotation_boundary_values_round_trip_and_satisfy_ops_schema(int rotation)
    {
        JsonObject created = Cli.Success("cells", "create", "--ops",
            Cli.OpsDocument($$$"""{"set": "sheet/Sheet1/cell/A1/style", "props": {"textRotation": {{{rotation}}}}}"""),
            "--out", book);
        JsonObject read = Cli.Success("cells", "read", book, "--at", "sheet/Sheet1/cell/A1/style");

        Assert.Equal(rotation, (int)created["ops"]![0]!["now"]!["textRotation"]!);
        Assert.Equal(rotation, (int)Assert.Single(Cli.Objects(read))!["props"]!["textRotation"]!);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", created);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", read);
    }
}

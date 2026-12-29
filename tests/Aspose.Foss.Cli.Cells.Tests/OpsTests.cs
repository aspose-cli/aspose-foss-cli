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

    /// <summary>Each op's <c>at</c>, read in the saved file, must give that op's own <c>now</c>.</summary>
    private void AssertEveryAtNamesItsOwnObject(JsonArray ops)
    {
        Assert.All(ops, op =>
        {
            JsonNode found = Cli.Objects(Cli.Success("cells", "read", book, "--at", (string)op!["at"]!))[0]!;
            Assert.True(JsonNode.DeepEquals(op["now"], found["props"]), $"{op["at"]}: the op reports {op["now"]!.ToJsonString()}, the saved file {found["props"]!.ToJsonString()}");
        });
    }

    // The engine reorders these by position on save, so the adds go in reverse and in mixed order.
    [Theory]
    [InlineData("hyperlink", """{"area": "C3:C3", "address": "a"}""", """{"area": "B5:B5", "address": "b"}""", """{"area": "A1:A1", "address": "c"}""", "C3", "B5", "A1")]
    [InlineData("validation", """{"area": "C3:C4"}""", """{"area": "A1:A2"}""", """{"area": "B5:B6"}""", "C3:C4", "A1:A2", "B5:B6")]
    [InlineData("conditionalFormatting", """{"area": "C3:C4", "type": "Expression", "formula1": "1"}""", """{"area": "B5:B6", "type": "Expression", "formula1": "2"}""", """{"area": "A1:A2", "type": "Expression", "formula1": "3"}""", "C3:C4", "B5:B6", "A1:A2")]
    public void An_object_on_a_sheet_is_named_by_its_area_and_found_there_after_the_save(string kind, string first, string second, string third, params string[] areas)
    {
        JsonArray ops = Cli.Create(book, [.. new[] { first, second, third }.Select(args => $$"""{"add": "{{kind}}", "in": "sheet/Sheet1", "args": """ + args + "}")]);

        Assert.Equal(areas.Select(area => $"sheet/Sheet1/{kind}/{area}"), Cli.Ats(ops));
        AssertEveryAtNamesItsOwnObject(ops);
    }

    [Theory]
    [InlineData("table", """{"area": "C3:D4", "hasHeaders": false}""", """{"area": "A1:B2", "hasHeaders": false}""")]
    [InlineData("shape", """{"type": "Heart", "area": "C3:D4"}""", """{"type": "Moon", "area": "A1:B2"}""")]
    [InlineData("picture", null, null)]
    [InlineData("chart", """{"type": "Pie", "data": "Sheet1!$A$1:$A$2", "area": "C3:D4"}""", """{"type": "Line", "data": "Sheet1!$A$1:$A$2", "area": "A1:B2"}""")]
    public void An_ordinal_object_is_numbered_from_one_and_appended_after_those_there_are(string kind, string? first, string? second)
    {
        string Image(string area) => new JsonObject { ["image"] = Images.SharedPng, ["area"] = area }.ToJsonString();
        string[] args = kind == "picture" ? [Image("C3:D4"), Image("A1:B2")] : [first!, second!];

        JsonArray ops = Cli.Create(book, [.. args.Select(each => $$"""{"add": "{{kind}}", "in": "sheet/Sheet1", "args": """ + each + "}")]);

        Assert.Equal([$"sheet/Sheet1/{kind}/1", $"sheet/Sheet1/{kind}/2"], Cli.Ats(ops));
        AssertEveryAtNamesItsOwnObject(ops);
    }

    [Fact]
    public void A_rule_is_numbered_within_its_conditional_format_and_appended()
    {
        JsonArray ops = Cli.Create(
            book,
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "1"}}""",
            """{"add": "rule", "in": "sheet/Sheet1/conditionalFormatting/B2:B9", "args": {"type": "DataBar"}}""",
            """{"add": "rule", "in": "sheet/Sheet1/conditionalFormatting/B2:B9", "args": {"type": "Expression", "formula1": "2"}}""");

        Assert.Equal(["", "/rule/2", "/rule/3"], Cli.Ats(ops).Select(at => at["sheet/Sheet1/conditionalFormatting/B2:B9".Length..]));
        AssertEveryAtNamesItsOwnObject(ops);
    }

    [Fact]
    public void Two_conditional_formats_with_the_same_first_area_are_ambiguous_and_nothing_is_written()
    {
        JsonObject error = Cli.CreateFails("ADDRESS_AMBIGUOUS", book,
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "1"}}""",
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "2"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Equal("sheet/Sheet1/conditionalFormatting/B2:B9", (string?)error["details"]!["at"]);
    }

    // Rows that hold only on some objects: absent elsewhere, and a set of them names the rows the object has.
    [Theory]
    [InlineData("""{"add": "table", "in": "sheet/Sheet1", "args": {"area": "D1:E5", "hasHeaders": false}}""", "sheet/Sheet1/table/1", "showTableStyleFirstColumn", "true")]
    [InlineData("""{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "DataBar"}}""", "sheet/Sheet1/conditionalFormatting/B2:B9/rule/1", "operator", "\"Equal\"")]
    [InlineData("""{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "1"}}""", "sheet/Sheet1/conditionalFormatting/B2:B9/rule/1", "barColor", "\"#000000\"")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"value": 1}}""", "sheet/Sheet1/protection", "selectLockedCells", "true")]
    public void A_row_the_object_does_not_have_is_absent_and_setting_it_is_refused_with_the_rows_it_has(string prepare, string at, string row, string value)
    {
        string prepared = workspace.PathOf("prepared.xlsx");
        Cli.Create(prepared, prepare);
        JsonObject props = Cli.Objects(Cli.Success("cells", "read", prepared, "--at", at))[0]!["props"]!.AsObject();

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, prepare, $$"""{"set": "{{at}}", "props": {"{{row}}": {{value}}""" + "}}");

        Assert.False(props.ContainsKey(row), props.ToJsonString());
        Assert.Equal((1, row), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
        string[] available = Expect.Strings(error["details"]!["available"]);
        Assert.DoesNotContain(row, available);
        Assert.Contains(available, props.ContainsKey);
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
    [InlineData("Hidden")]
    [InlineData("VeryHidden")]
    public void A_hidden_active_sheet_is_refused_even_when_another_sheet_is_visible(string visibility)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"add": "sheet", "in": "workbook", "args": {"name": "Raw data"}}""",
            """{"set": "workbook", "props": {"activeSheet": "Raw data"}}""",
            $$$"""{"set": "sheet/Raw data", "props": {"visibilityType": "{{{visibility}}}"}}""");

        Assert.Equal("sheet/Raw data", (string?)error["details"]!["at"]);
        Assert.Contains("activeSheet", (string)error["message"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void Hiding_the_only_sheet_leaves_an_existing_output_untouched()
    {
        File.WriteAllText(book, "original");
        string ops = Cli.OpsDocument("""{"set": "sheet/Sheet1", "props": {"visibilityType": "Hidden"}}""");

        Cli.Failure("FEATURE_UNSUPPORTED", 6, "cells", "create", "--ops", ops, "--out", book, "--overwrite");

        Assert.Equal("original", File.ReadAllText(book));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_later_op_can_make_a_visible_sheet_active_after_hiding_the_first_sheet()
    {
        Cli.Create(book,
            """{"set": "sheet/Sheet1", "props": {"visibilityType": "Hidden"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "Summary"}}""",
            """{"set": "workbook", "props": {"activeSheet": "Summary"}}""");

        using var saved = new Workbook(book);
        Assert.Equal("Summary", saved.Worksheets.ActiveSheetName);
        Assert.Equal(VisibilityType.Hidden, saved.Worksheets["Sheet1"].VisibilityType);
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
        Assert.Equal(["name", "sheet"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Rows_of_one_set_are_written_in_order_so_one_that_needs_protection_after_it_is_switched_off_is_refused()
    {
        const string Protect = """{"set": "sheet/Sheet1/protection", "props": {"isProtected": true}}""";

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, Protect,
            """{"set": "sheet/Sheet1/protection", "props": {"isProtected": false, "selectLockedCells": true}}""");

        Assert.Equal((1, "selectLockedCells"), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
    }

    [Fact]
    public void Rows_of_one_set_in_the_other_order_set_the_row_and_then_switch_protection_off()
    {
        JsonArray ops = Cli.Create(book,
            """{"set": "sheet/Sheet1/protection", "props": {"isProtected": true}}""",
            """{"set": "sheet/Sheet1/protection", "props": {"selectLockedCells": true, "isProtected": false}}""");

        Assert.False((bool)ops[1]!["now"]!["isProtected"]!);
        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Assert.False(workbook.Worksheets[0].Protection.IsProtected);
    }

    [Fact]
    public void A_formula_keeps_its_text_when_the_sheet_it_names_is_renamed_so_rename_first()
    {
        Cli.Create(book,
            """{"add": "sheet", "in": "workbook", "args": {"name": "Two"}}""",
            """{"set": "sheet/Two/cell/A1", "props": {"formula": "Sheet1!A1*2"}}""",
            """{"set": "sheet/Sheet1", "props": {"name": "Data"}}""");

        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Assert.Equal("=Sheet1!A1*2", workbook.Worksheets["Two"].Cells["A1"].Formula);
        Assert.Equal("Sheet1!A1*2", (string?)Cli.Objects(Cli.Success("cells", "read", book, "--at", "sheet/Two/cell/A1"))[0]!["props"]!["formula"]);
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

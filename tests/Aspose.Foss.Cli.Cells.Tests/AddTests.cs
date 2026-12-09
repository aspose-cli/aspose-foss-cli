using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Each add runs through create and is checked with the engine on the saved file: what it made, what
// belongs with it, and that what was there before is still there.
public sealed class AddTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public AddTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    private Workbook Created(params string[] ops)
    {
        Cli.Create(book, ops);
        return new Workbook(book);
    }

    private static (int, int, int, int) Area(CellArea area) => (area.StartRow, area.StartColumn, area.EndRow, area.EndColumn);

    [Fact]
    [Covers("add sheet in workbook")]
    public void A_sheet_is_appended_empty_after_the_sheets_there_are()
    {
        using Workbook workbook = Created(
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "kept"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "Two"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "Three"}}""");

        Assert.Equal(["Sheet1", "Two", "Three"], workbook.Worksheets.Select(sheet => sheet.Name));
        Assert.Equal("kept", workbook.Worksheets[0].Cells["A1"].Value);
        Assert.Equal(CellValueType.IsNull, workbook.Worksheets["Two"].Cells["A1"].Type);
    }

    [Fact]
    public void A_sheet_name_that_differs_from_one_there_only_in_case_is_refused_and_nothing_is_written()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "x"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "SHEET1"}}""");

        Assert.Equal((1, "SHEET1"), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
    }

    [Fact]
    public void Renaming_a_sheet_to_another_sheet_s_name_in_any_case_is_refused_and_nothing_is_written()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            """{"add": "sheet", "in": "workbook", "args": {"name": "Two"}}""",
            """{"set": "sheet/Two", "props": {"name": "sheet1"}}""");

        Assert.Equal((1, "sheet1"), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
    }

    [Fact]
    public void A_sheet_may_be_renamed_to_its_own_name_in_another_case()
    {
        Assert.Equal(["sheet/SHEET1"], Cli.Ats(Cli.Create(book, """{"set": "sheet/Sheet1", "props": {"name": "SHEET1"}}""")));

        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Assert.Equal(["SHEET1"], workbook.Worksheets.Select(sheet => sheet.Name));
    }

    [Theory]
    [InlineData("""{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}}""")]
    [InlineData("""{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "C3:D4", "address": "y"}}""")]
    public void A_refusal_of_the_engine_names_the_op_that_raised_it_and_nothing_is_written(string clash)
    {
        JsonObject error = Cli.CreateFails("ENGINE_ERROR", book,
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}}""",
            """{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "C3:C3", "address": "x"}}""",
            clash);

        Assert.Equal(2, (int)error["details"]!["index"]!);
        Assert.StartsWith("ops[2]: ", (string?)error["message"]);
    }

    [Fact]
    [Covers("add name in workbook")]
    [Covers("add name in sheet")]
    public void A_name_is_defined_in_the_workbook_or_in_the_sheet_it_is_added_in()
    {
        JsonArray ops = Cli.Create(
            book,
            """{"add": "name", "in": "workbook", "args": {"name": "Total", "formula": "Sheet1!$A$1:$A$9"}}""",
            """{"add": "name", "in": "sheet/Sheet1", "args": {"name": "Local", "formula": "Sheet1!$B$1"}}""");

        Assert.Equal(["name/Total", "sheet/Sheet1/name/Local"], Cli.Ats(ops));
        using var workbook = new Workbook(book);
        Assert.Equal(
            [("Local", "=Sheet1!$B$1", (int?)0), ("Total", "=Sheet1!$A$1:$A$9", null)],
            workbook.DefinedNames.Select(name => (name.Name, "=" + name.Formula.TrimStart('='), name.LocalSheetIndex)).OrderBy(name => name.Name, StringComparer.Ordinal));
    }

    [Fact]
    [Covers("add merge in sheet")]
    public void A_merge_joins_its_area_and_keeps_the_top_left_value()
    {
        using Workbook workbook = Created(
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "Title"}}""",
            """{"add": "merge", "in": "sheet/Sheet1", "args": {"area": "A1:C2"}}""");

        Assert.Equal((0, 0, 1, 2), Area(Assert.Single(workbook.Worksheets[0].Cells.MergedCells)));
        Assert.Equal("Title", workbook.Worksheets[0].Cells["A1"].Value);
    }

    [Fact]
    [Covers("add comment in sheet")]
    public void A_comment_is_put_on_its_cell_with_the_rows_given()
    {
        using Workbook workbook = Created(
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}, "props": {"note": "Check", "author": "Ann"}}""");

        Comment comment = workbook.Worksheets[0].Comments[0];
        Assert.Equal(1, workbook.Worksheets[0].Comments.Count);
        Assert.Equal((2, 2, "Check", "Ann"), (comment.Row, comment.Column, comment.Note, comment.Author));
    }

    [Fact]
    [Covers("add hyperlink in sheet")]
    public void A_hyperlink_is_put_on_its_area_with_its_address()
    {
        using Workbook workbook = Created(
            """{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "B2:C3", "address": "https://example.com/report"}}""");

        Hyperlink link = workbook.Worksheets[0].Hyperlinks[0];
        Assert.Equal(1, workbook.Worksheets[0].Hyperlinks.Count);
        Assert.Equal(("B2:C3", "https://example.com/report"), (link.Area, link.Address));
    }

    [Fact]
    [Covers("add validation in sheet")]
    public void A_validation_accepts_any_value_on_its_area_until_its_rows_set_a_rule()
    {
        using Workbook workbook = Created(
            """{"add": "validation", "in": "sheet/Sheet1", "args": {"area": "A2:A20"}}""",
            """{"add": "validation", "in": "sheet/Sheet1", "args": {"area": "C2:C5"}, "props": {"type": "List", "formula1": "\"East,West\""}}""");

        ValidationCollection validations = workbook.Worksheets[0].Validations;
        Assert.Equal(2, validations.Count);
        Assert.Equal(((1, 0, 19, 0), ValidationType.AnyValue), (Area(Assert.Single(validations[0].Areas)), validations[0].Type));
        Assert.Equal(((1, 2, 4, 2), ValidationType.List, "\"East,West\""), (Area(Assert.Single(validations[1].Areas)), validations[1].Type, validations[1].Formula1));
    }

    [Fact]
    [Covers("add conditionalFormatting in sheet")]
    public void A_conditional_format_covers_its_area_with_its_first_rule()
    {
        using Workbook workbook = Created(
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B20", "type": "CellValue", "operator": "Between", "formula1": "1", "formula2": "9"}}""");

        FormatConditionCollection format = workbook.Worksheets[0].ConditionalFormattings[0];
        Assert.Equal(1, workbook.Worksheets[0].ConditionalFormattings.Count);
        Assert.Equal((1, 1, 19, 1), Area(format.GetCellArea(0)));
        FormatCondition rule = Assert.Single(Enumerable.Range(0, format.Count).Select(i => format[i]));
        Assert.Equal((FormatConditionType.CellValue, OperatorType.Between, "1", "9"), (rule.Type, rule.Operator, rule.Formula1, rule.Formula2));
    }

    [Fact]
    [Covers("add rule in conditionalFormatting")]
    public void A_rule_is_appended_to_its_conditional_format_after_the_rules_there_are()
    {
        JsonArray ops = Cli.Create(
            book,
            """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B20", "type": "Expression", "formula1": "B2>5"}}""",
            """{"add": "rule", "in": "sheet/Sheet1/conditionalFormatting/B2:B20", "args": {"type": "DataBar"}}""");

        Assert.Equal("sheet/Sheet1/conditionalFormatting/B2:B20/rule/2", (string?)ops[1]!["at"]);
        using var workbook = new Workbook(book);
        FormatConditionCollection format = workbook.Worksheets[0].ConditionalFormattings[0];
        Assert.Equal(
            [FormatConditionType.Expression, FormatConditionType.DataBar],
            Enumerable.Range(0, format.Count).Select(i => format[i].Type));
        Assert.Equal("B2>5", format[0].Formula1.TrimStart('='));
    }

    [Fact]
    [Covers("add table in sheet")]
    public void A_table_covers_its_area_with_or_without_a_header_row()
    {
        using Workbook workbook = Created(
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [["Region", "Q1", "Q2"]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "A1:C4", "hasHeaders": true}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "E1:F3", "hasHeaders": false}}""");

        ListObjectCollection tables = workbook.Worksheets[0].ListObjects;
        Assert.Equal(2, tables.Count);
        Assert.Equal((0, 0, 3, 2, true), (tables[0].StartRow, tables[0].StartColumn, tables[0].EndRow, tables[0].EndColumn, tables[0].ShowHeaderRow));
        Assert.Equal((0, 4, 2, 5, false), (tables[1].StartRow, tables[1].StartColumn, tables[1].EndRow, tables[1].EndColumn, tables[1].ShowHeaderRow));
        Assert.NotEqual(tables[0].DisplayName, tables[1].DisplayName);
    }

    [Fact]
    [Covers("add picture in sheet")]
    public void A_picture_holds_the_bytes_of_its_file_over_its_area()
    {
        byte[] png = Png.Red(4, 2);
        string image = workspace.PathOf("logo.png");
        File.WriteAllBytes(image, png);

        using Workbook workbook = Created(new JsonObject
        {
            ["add"] = "picture",
            ["in"] = "sheet/Sheet1",
            ["args"] = new JsonObject { ["image"] = image, ["area"] = "B2:D8" },
        }.ToJsonString());

        Picture picture = workbook.Worksheets[0].Pictures[0];
        Assert.Equal(1, workbook.Worksheets[0].Pictures.Count);
        Assert.Equal(png, picture.Data);
        Assert.Equal((ImageType.Png, 1, 1, 7, 3), (picture.ImageType, picture.UpperLeftRow, picture.UpperLeftColumn, picture.LowerRightRow, picture.LowerRightColumn));
    }

    [Fact]
    public void A_picture_file_with_an_extension_the_add_does_not_take_is_refused()
    {
        string image = workspace.PathOf("logo.svg");
        File.WriteAllText(image, "<svg/>");

        JsonObject error = Cli.CreateFails("FORMAT_UNSUPPORTED", book, new JsonObject
        {
            ["add"] = "picture",
            ["in"] = "sheet/Sheet1",
            ["args"] = new JsonObject { ["image"] = image, ["area"] = "B2:D8" },
        }.ToJsonString());

        Assert.Equal((0, ".svg"), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
        Assert.Equal([".png", ".jpg", ".jpeg", ".gif", ".bmp"], Expect.Strings(error["details"]!["available"]));
    }

    [Fact]
    [Covers("add shape in sheet")]
    public void A_shape_of_the_type_given_is_drawn_over_its_area()
    {
        using Workbook workbook = Created("""{"add": "shape", "in": "sheet/Sheet1", "args": {"type": "Diamond", "area": "B2:D8"}}""");

        Shape shape = workbook.Worksheets[0].Shapes[0];
        Assert.Equal(1, workbook.Worksheets[0].Shapes.Count);
        Assert.Equal((AutoShapeType.Diamond, 1, 1, 7, 3), (shape.AutoShapeType, shape.UpperLeftRow, shape.UpperLeftColumn, shape.LowerRightRow, shape.LowerRightColumn));
    }

    [Fact]
    [Covers("add chart in sheet")]
    public void A_chart_of_the_type_given_is_drawn_over_its_area()
    {
        using Workbook workbook = Created(
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [[1], [3], [2]]}}""",
            """{"add": "chart", "in": "sheet/Sheet1", "args": {"type": "Line", "data": "Sheet1!$B$2:$B$4", "area": "F2:M18"}}""");

        Chart chart = workbook.Worksheets[0].Charts[0];
        Assert.Equal(1, workbook.Worksheets[0].Charts.Count);
        Assert.Equal((ChartType.Line, 1, 5, 17, 12), (chart.ChartType, chart.UpperLeftRow, chart.UpperLeftColumn, chart.LowerRightRow, chart.LowerRightColumn));
        Assert.Equal(3.0, Convert.ToDouble(workbook.Worksheets[0].Cells["B3"].Value));
    }
}

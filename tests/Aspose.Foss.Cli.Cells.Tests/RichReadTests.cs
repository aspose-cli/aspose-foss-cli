using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// What the CLI reads from a workbook the engine built, compared with what the engine's API reads from the
// same file: every row of every kind, the read-only ones included.
public sealed class RichReadTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;
    private readonly Workbook engine;
    private readonly Worksheet sheet;

    public RichReadTests()
    {
        book = RichBook.Write(workspace.PathOf("rich.xlsx"));
        engine = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        sheet = engine.Worksheets[RichBook.Sheet];
    }

    public void Dispose()
    {
        engine.Dispose();
        workspace.Dispose();
    }

    private JsonArray Read(params string[] options) => Cli.Objects(Cli.Success(["cells", "read", book, "--limit", "500", .. options]));

    /// <summary>The rows of the object at this address; a read at it lists the object first, then what is under it.</summary>
    private JsonObject Props(string at)
    {
        JsonNode found = Read("--at", at)[0]!;
        Assert.Equal(at, (string?)found["at"]);
        return found["props"]!.AsObject();
    }

    private static void Same(JsonObject expected, JsonObject actual, string at) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"{at}{Environment.NewLine}engine: {expected.ToJsonString()}{Environment.NewLine}cli:    {actual.ToJsonString()}");

    private static string? Hex(Color color) => color.Equals(Color.Empty) ? null : $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static string A1(int row, int column)
    {
        string letters = "";
        for (int n = column + 1; n > 0; n = (n - 1) / 26)
        {
            letters = (char)('A' + ((n - 1) % 26)) + letters;
        }

        return letters + (row + 1).ToString(CultureInfo.InvariantCulture);
    }

    private static string Area(int top, int left, int bottom, int right) =>
        top == bottom && left == right ? A1(top, left) : $"{A1(top, left)}:{A1(bottom, right)}";

    private static string Area(CellArea area) => Area(area.StartRow, area.StartColumn, area.EndRow, area.EndColumn);

    /// <summary>A JSON object of the rows given, leaving out those that are null, as a read does.</summary>
    private static JsonObject Rows(params (string Name, object? Value)[] rows)
    {
        var props = new JsonObject();
        foreach ((string name, object? value) in rows)
        {
            if (value is not null)
            {
                props[name] = JsonNode.Parse(JsonSerializer.Serialize(value, value.GetType()));
            }
        }

        return props;
    }

    [Fact]
    public void A_read_without_at_lists_the_workbook_its_sheets_and_every_listed_object_in_document_order()
    {
        JsonArray objects = Read();

        Assert.Equal(RichBook.Listed, Cli.Ats(objects));
    }

    [Fact]
    public void Kind_keeps_only_the_kinds_named_and_an_undeclared_kind_is_refused_listing_the_declared_ones()
    {
        Assert.Equal(["sheet/Report/name/Local", "sheet/Report/comment/C3", "name/Total"], Cli.Ats(Read("--kind", "comment", "--kind", "name")));

        JsonObject error = Cli.Failure("OPTION_INVALID", 2, "cells", "read", book, "--kind", "note");

        Assert.Equal("note", (string?)error["details"]!["requested"]);
        Assert.Equal(
            Cli.Success("schema", "cells/ops")["kinds"]!.AsArray().Select(kind => (string)kind!["name"]!).Order(StringComparer.Ordinal),
            Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_style_reads_the_same_at_a_cell_and_at_that_cell_within_a_range()
    {
        string at = $"sheet/{RichBook.Sheet}/range/A1:C3/cell/B2/style";

        Same(Props($"sheet/{RichBook.Sheet}/cell/B2/style"), Props(at), at);
    }

    [Fact]
    public void The_workbook_reads_its_sheet_count_active_sheet_and_document_properties()
    {
        DocumentProperties properties = engine.DocumentProperties;
        Same(
            Rows(
                ("sheetCount", engine.Worksheets.Count), ("activeSheet", engine.Worksheets.ActiveSheetName),
                ("title", properties.Title), ("subject", properties.Subject), ("author", properties.Author), ("keywords", properties.Keywords),
                ("comments", properties.Comments), ("category", properties.Category), ("company", properties.Company), ("manager", properties.Manager)),
            Props("workbook"),
            "workbook");
    }

    [Fact]
    public void Each_sheet_reads_its_name_position_visibility_and_view()
    {
        for (int index = 0; index < engine.Worksheets.Count; index++)
        {
            Worksheet each = engine.Worksheets[index];
            Same(
                Rows(
                    ("name", each.Name), ("index", index), ("visibilityType", each.VisibilityType.ToString()),
                    ("tabColor", Hex(each.TabColor)), ("showGridlines", each.ShowGridlines), ("showRowColumnHeaders", each.ShowRowColumnHeaders),
                    ("showZeros", each.ShowZeros), ("rightToLeft", each.RightToLeft), ("zoom", each.Zoom)),
                Props($"sheet/{each.Name}"),
                each.Name);
        }
    }

    [Fact]
    public void A_name_reads_what_it_refers_to_whether_it_is_hidden_and_its_comment_in_its_scope()
    {
        foreach (DefinedName name in engine.DefinedNames)
        {
            string at = name.LocalSheetIndex is int index ? $"sheet/{engine.Worksheets[index].Name}/name/{name.Name}" : $"name/{name.Name}";
            Same(Rows(("formula", name.Formula.TrimStart('=')), ("hidden", name.Hidden), ("comment", name.Comment ?? "")), Props(at), at);
        }
    }

    [Theory]
    [InlineData("A1")]
    [InlineData("B2")]
    [InlineData("B3")]
    [InlineData("B4")]
    [InlineData("B6")]
    [InlineData("Z99")]
    public void A_cell_reads_its_value_formula_display_text_and_type_as_the_engine_does(string a1)
    {
        Cell cell = sheet.Cells[a1];
        object? value = cell.Value switch
        {
            null => null,
            string text => text,
            bool flag => flag,
            _ => Convert.ToDouble(cell.Value, CultureInfo.InvariantCulture),
        };

        Same(
            Rows(("value", value), ("formula", cell.Formula.TrimStart('=')), ("text", cell.DisplayStringValue), ("type", cell.Type.ToString())),
            Props($"sheet/{RichBook.Sheet}/cell/{a1}"),
            a1);
    }

    [Fact]
    public void A_date_time_reads_as_iso_8601_text()
    {
        Assert.Equal(("2026-09-28T13:45:30", "IsDateTime"), ((string?)Props($"sheet/{RichBook.Sheet}/cell/B5")["value"], (string?)Props($"sheet/{RichBook.Sheet}/cell/B5")["type"]));
    }

    [Fact]
    public void A_style_reads_every_formatting_row_of_its_cell()
    {
        Style style = sheet.Cells["B2"].GetStyle();
        (string, Border)[] borders = [("left", style.Borders.Left), ("right", style.Borders.Right), ("top", style.Borders.Top), ("bottom", style.Borders.Bottom), ("diagonal", style.Borders.Diagonal)];
        JsonObject expected = Rows(
            ("font.name", style.Font.Name), ("font.size", style.Font.Size), ("font.isBold", style.Font.IsBold), ("font.isItalic", style.Font.IsItalic),
            ("font.underline", style.Font.Underline.ToString()), ("font.isStrikeout", style.Font.IsStrikeout), ("font.color", Hex(style.Font.Color)),
            ("pattern", style.Pattern.ToString()), ("foregroundColor", Hex(style.ForegroundColor)), ("backgroundColor", Hex(style.BackgroundColor)),
            ("numberFormat", style.NumberFormat), ("horizontalAlignment", style.HorizontalAlignment.ToString()), ("verticalAlignment", style.VerticalAlignment.ToString()),
            ("wrapText", style.WrapText), ("indentLevel", style.IndentLevel), ("textRotation", style.TextRotation), ("shrinkToFit", style.ShrinkToFit),
            ("isLocked", style.IsLocked), ("isHidden", style.IsHidden),
            ("borders.diagonalUp", style.Borders.DiagonalUp), ("borders.diagonalDown", style.Borders.DiagonalDown));
        foreach ((string side, Border border) in borders)
        {
            expected[$"borders.{side}.lineStyle"] = border.LineStyle.ToString();
            if (Hex(border.Color) is string color)
            {
                expected[$"borders.{side}.color"] = color;
            }
        }

        Same(expected, Props($"sheet/{RichBook.Sheet}/cell/B2/style"), "B2/style");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(40)]
    public void A_row_reads_its_height_and_whether_it_is_hidden(int index)
    {
        Row row = sheet.Cells.Rows[index];

        Same(Rows(("height", row.Height), ("isHidden", row.IsHidden)), Props($"sheet/{RichBook.Sheet}/row/{index + 1}"), $"row {index + 1}");
    }

    [Theory]
    [InlineData(1, "B")]
    [InlineData(4, "E")]
    public void A_column_reads_its_width_and_whether_it_is_hidden(int index, string letters)
    {
        Column column = sheet.Cells.Columns[index];

        Same(Rows(("width", column.Width), ("isHidden", column.IsHidden)), Props($"sheet/{RichBook.Sheet}/column/{letters}"), letters);
    }

    [Fact]
    public void A_merge_reads_its_size()
    {
        CellArea merge = Assert.Single(sheet.Cells.MergedCells);
        string at = $"sheet/{RichBook.Sheet}/merge/{Area(merge)}";

        Same(Rows(("rows", merge.EndRow - merge.StartRow + 1), ("columns", merge.EndColumn - merge.StartColumn + 1)), Props(at), at);
    }

    [Fact]
    public void A_comment_reads_its_note_author_and_visibility()
    {
        Comment comment = sheet.Comments[0];
        string at = $"sheet/{RichBook.Sheet}/comment/{A1(comment.Row, comment.Column)}";

        Same(Rows(("note", comment.Note), ("author", comment.Author), ("isVisible", comment.IsVisible)), Props(at), at);
    }

    [Fact]
    public void Each_hyperlink_reads_its_area_address_text_tip_and_type()
    {
        for (int i = 0; i < sheet.Hyperlinks.Count; i++)
        {
            Hyperlink link = sheet.Hyperlinks[i];
            string at = $"sheet/{RichBook.Sheet}/hyperlink/{link.Area}";
            Same(
                Rows(("area", link.Area), ("address", link.Address), ("textToDisplay", link.TextToDisplay ?? ""), ("screenTip", link.ScreenTip ?? ""), ("linkType", link.LinkType.ToString())),
                Props(at),
                at);
        }
    }

    [Fact]
    public void A_validation_reads_its_areas_and_rule()
    {
        Validation validation = sheet.Validations[0];
        string at = $"sheet/{RichBook.Sheet}/validation/{Area(validation.Areas[0])}";

        Same(
            Rows(
                ("areas", string.Join(' ', validation.Areas.Select(Area))), ("type", validation.Type.ToString()), ("operator", validation.Operator.ToString()),
                ("formula1", validation.Formula1 ?? ""), ("formula2", validation.Formula2 ?? ""), ("alertStyle", validation.AlertStyle.ToString()),
                ("ignoreBlank", validation.IgnoreBlank), ("inCellDropDown", validation.InCellDropDown), ("showInput", validation.ShowInput),
                ("inputTitle", validation.InputTitle ?? ""), ("inputMessage", validation.InputMessage ?? ""), ("showError", validation.ShowError),
                ("errorTitle", validation.ErrorTitle ?? ""), ("errorMessage", validation.ErrorMessage ?? "")),
            Props(at),
            at);
    }

    [Fact]
    public void A_conditional_format_reads_its_areas_and_each_rule_its_test_and_formatting()
    {
        FormatConditionCollection format = sheet.ConditionalFormattings[0];
        string at = $"sheet/{RichBook.Sheet}/conditionalFormatting/{Area(format.GetCellArea(0))}";
        Same(Rows(("areas", string.Join(' ', Enumerable.Range(0, format.RangeCount).Select(i => Area(format.GetCellArea(i)))))), Props(at), at);

        for (int i = 0; i < format.Count; i++)
        {
            FormatCondition rule = format[i];
            bool cellValue = rule.Type == FormatConditionType.CellValue;
            bool colorScale = rule.Type == FormatConditionType.ColorScale;
            bool dataBar = rule.Type == FormatConditionType.DataBar;
            bool styled = !colorScale && !dataBar && rule.Type != FormatConditionType.IconSet;
            Same(
                Rows(
                    ("type", rule.Type.ToString()), ("operator", cellValue ? rule.Operator.ToString() : null),
                    ("formula1", cellValue || rule.Type == FormatConditionType.Expression ? rule.Formula1 ?? "" : null), ("formula2", cellValue ? rule.Formula2 ?? "" : null),
                    ("stopIfTrue", rule.StopIfTrue), ("colorScaleCount", colorScale ? rule.ColorScaleCount : null),
                    ("minColor", colorScale ? Hex(rule.MinColor) : null), ("midColor", colorScale ? Hex(rule.MidColor) : null),
                    ("maxColor", colorScale ? Hex(rule.MaxColor) : null), ("barColor", dataBar ? Hex(rule.BarColor) : null),
                    ("style.font.color", styled ? Hex(rule.Style.Font.Color) : null),
                    ("style.font.isBold", styled ? rule.Style.Font.IsBold : null), ("style.font.isItalic", styled ? rule.Style.Font.IsItalic : null),
                    ("style.pattern", styled ? rule.Style.Pattern.ToString() : null),
                    ("style.foregroundColor", styled ? Hex(rule.Style.ForegroundColor) : null)),
                Props($"{at}/rule/{i + 1}"),
                $"{at}/rule/{i + 1}");
        }
    }

    [Fact]
    public void A_table_reads_its_name_area_header_totals_and_style()
    {
        ListObject table = sheet.ListObjects[0];
        string at = $"sheet/{RichBook.Sheet}/table/1";

        Same(
            Rows(
                ("displayName", table.DisplayName), ("area", Area(table.StartRow, table.StartColumn, table.EndRow, table.EndColumn)),
                ("showHeaderRow", table.ShowHeaderRow), ("showTotals", table.ShowTotals), ("tableStyleType", table.TableStyleType.ToString()),
                ("showTableStyleFirstColumn", table.ShowTableStyleFirstColumn), ("showTableStyleLastColumn", table.ShowTableStyleLastColumn),
                ("showTableStyleRowStripes", table.ShowTableStyleRowStripes), ("showTableStyleColumnStripes", table.ShowTableStyleColumnStripes),
                ("comment", table.Comment ?? "")),
            Props(at),
            at);
    }

    [Fact]
    public void A_picture_a_shape_and_a_chart_read_their_name_anchor_and_type()
    {
        Picture picture = sheet.Pictures[0];
        Shape shape = sheet.Shapes[0];
        Chart chart = sheet.Charts[0];
        string prefix = $"sheet/{RichBook.Sheet}";

        Same(
            Rows(("name", picture.Name), ("anchor", Area(picture.UpperLeftRow, picture.UpperLeftColumn, picture.LowerRightRow, picture.LowerRightColumn)), ("imageType", picture.ImageType.ToString())),
            Props($"{prefix}/picture/1"),
            "picture");
        Same(
            Rows(("name", shape.Name), ("anchor", Area(shape.UpperLeftRow, shape.UpperLeftColumn, shape.LowerRightRow, shape.LowerRightColumn)), ("autoShapeType", shape.AutoShapeType.ToString())),
            Props($"{prefix}/shape/1"),
            "shape");
        Same(
            Rows(("name", chart.Name), ("chartType", chart.ChartType.ToString()), ("anchor", Area(chart.UpperLeftRow, chart.UpperLeftColumn, chart.LowerRightRow, chart.LowerRightColumn))),
            Props($"{prefix}/chart/1"),
            "chart");
    }

    // The engine gives margins in centimetres and inches; the table gives points, 72 to the inch.
    private static double Points(double inches) => Math.Round(inches * 72, 6);

    [Fact]
    public void Page_setup_reads_how_the_sheet_prints()
    {
        PageSetup setup = sheet.PageSetup;

        Same(
            Rows(
                ("orientation", setup.Orientation.ToString()), ("paperSize", setup.PaperSize.ToString()), ("firstPageNumber", setup.FirstPageNumber),
                ("scale", setup.Scale), ("fitToPagesWide", setup.FitToPagesWide), ("fitToPagesTall", setup.FitToPagesTall),
                ("printArea", setup.PrintArea ?? ""), ("printTitleRows", setup.PrintTitleRows ?? ""), ("printTitleColumns", setup.PrintTitleColumns ?? ""),
                ("topMargin", Points(setup.TopMarginInch)), ("bottomMargin", Points(setup.BottomMarginInch)), ("leftMargin", Points(setup.LeftMarginInch)),
                ("rightMargin", Points(setup.RightMarginInch)), ("headerMargin", Points(setup.HeaderMarginInch)), ("footerMargin", Points(setup.FooterMarginInch)),
                ("leftHeader", setup.LeftHeader ?? ""), ("centerHeader", setup.CenterHeader ?? ""), ("rightHeader", setup.RightHeader ?? ""),
                ("leftFooter", setup.LeftFooter ?? ""), ("centerFooter", setup.CenterFooter ?? ""), ("rightFooter", setup.RightFooter ?? ""),
                ("printGridlines", setup.PrintGridlines), ("printHeadings", setup.PrintHeadings),
                ("centerHorizontally", setup.CenterHorizontally), ("centerVertically", setup.CenterVertically)),
            Props($"sheet/{RichBook.Sheet}/pageSetup"),
            "pageSetup");
    }

    [Fact]
    public void Protection_reads_whether_the_sheet_is_protected()
    {
        WorksheetProtection protection = sheet.Protection;

        Same(
            Rows(("isProtected", protection.IsProtected), ("selectLockedCells", protection.SelectLockedCells), ("selectUnlockedCells", protection.SelectUnlockedCells)),
            Props($"sheet/{RichBook.Sheet}/protection"),
            "protection");
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Every row the product declares settable has a case here, and every add and action a test marked
// [Covers]: a declaration without either fails. Cells has no edit, so every case starts from create.
public class PersistenceTests
{
    private const string Sheet = "sheet/Sheet1";
    private const string A1 = Sheet + "/cell/A1";
    private const string Style = A1 + "/style";
    private const string PageSetup = Sheet + "/pageSetup";
    private const string Protection = Sheet + "/protection";

    private const string AddSheet = """{"add": "sheet", "in": "workbook", "args": {"name": "Two"}}""";
    private const string AddName = """{"add": "name", "in": "workbook", "args": {"name": "Total", "formula": "Sheet1!$A$1:$A$9"}}""";
    private const string AddComment = """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "C3"}}""";
    private const string AddHyperlink = """{"add": "hyperlink", "in": "sheet/Sheet1", "args": {"area": "B2:B2", "address": "https://example.com/a"}}""";
    private const string AddValidation = """{"add": "validation", "in": "sheet/Sheet1", "args": {"area": "A2:A20"}}""";
    // A table with a header row needs its headers written first: distinct text, kept as they are.
    private const string TableHeaders = """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/D1", "values": [["Region", "Sales"]]}}""";
    private const string AddTable = """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "D1:E5", "hasHeaders": true}}""";

    // A table has its four style flags only while it has a style.
    private const string AddStyledTable = """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "D1:E5", "hasHeaders": true}, "props": {"tableStyleType": "TableStyleMedium2"}}""";
    private const string AddShape = """{"add": "shape", "in": "sheet/Sheet1", "args": {"type": "Ellipse", "area": "G6:H8"}}""";
    private static readonly string AddPicture = new JsonObject
    {
        ["add"] = "picture",
        ["in"] = Sheet,
        ["args"] = new JsonObject { ["image"] = Images.SharedPng, ["area"] = "G2:H4" },
    }.ToJsonString();

    private static string Validation(string props) => """{"set": "sheet/Sheet1/validation/A2:A20", "props": {""" + props + "}}";

    private static string Rule(string type, string extra = "") =>
        $$"""{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B20", "type": "{{type}}" """ + extra + "}}";

    private const string RuleAt = "sheet/Sheet1/conditionalFormatting/B2:B20/rule/1";

    // The two select rows exist only while the sheet is protected.
    private const string Protect = """{"set": "sheet/Sheet1/protection", "props": {"isProtected": true}}""";

    private static readonly string CellValueRule = Rule("CellValue", """, "operator": "GreaterThan", "formula1": "5" """);

    private static readonly Persistence Table = new("cells", ".xlsx", Cli.Run);

    internal static readonly SetCase[] Cases =
    [
        new("workbook.activeSheet", "Two") { Prepare = [AddSheet], At = "workbook" },
        new("workbook.title", "Quarterly") { At = "workbook" },
        new("workbook.subject", "Sales") { At = "workbook" },
        new("workbook.author", "Bo Chen") { At = "workbook" },
        new("workbook.keywords", "q3 east") { At = "workbook" },
        new("workbook.comments", "Draft") { At = "workbook" },
        new("workbook.category", "Finance") { At = "workbook" },
        new("workbook.company", "Contoso") { At = "workbook" },
        new("workbook.manager", "Ann Lee") { At = "workbook" },

        new("sheet.name", "Sales") { At = Sheet },
        new("sheet.visibilityType", "Hidden") { Prepare = [AddSheet] },
        new("sheet.tabColor", "#FF0000") { At = Sheet },
        new("sheet.showGridlines", false) { At = Sheet },
        new("sheet.showRowColumnHeaders", false) { At = Sheet },
        new("sheet.showZeros", false) { At = Sheet },
        new("sheet.rightToLeft", true) { At = Sheet },
        new("sheet.zoom", 150) { At = Sheet },

        new("name.formula", "Sheet1!$B$1:$B$4") { Prepare = [AddName] },
        new("name.hidden", true) { Prepare = [AddName] },
        new("name.comment", "The grand total") { Prepare = [AddName] },

        new("cell.value", "East") { At = A1 },
        new("cell.formula", "SUM(B1:B3)") { At = A1 },

        new("style.font.name", "Arial") { At = Style },
        new("style.font.size", 14.5) { At = Style },
        new("style.font.isBold", true) { At = Style },
        new("style.font.isItalic", true) { At = Style },
        new("style.font.underline", "Double") { At = Style },
        new("style.font.isStrikeout", true) { At = Style },
        new("style.font.color", "#FF0000") { At = Style },
        new("style.pattern", "Solid") { At = Style },
        new("style.foregroundColor", "#00FF00") { At = Style },
        new("style.backgroundColor", "#0000FF") { At = Style },
        new("style.numberFormat", "0.00") { At = Style },
        new("style.horizontalAlignment", "Center") { At = Style },
        new("style.verticalAlignment", "Top") { At = Style },
        new("style.wrapText", true) { At = Style },
        new("style.indentLevel", 3) { At = Style },
        new("style.textRotation", 45) { At = Style },
        new("style.shrinkToFit", true) { At = Style },
        new("style.isLocked", false) { At = Style },
        new("style.isHidden", true) { At = Style },
        new("style.borders.left.lineStyle", "Thin") { At = Style },
        new("style.borders.left.color", "#FF0000") { At = Style },
        new("style.borders.right.lineStyle", "Medium") { At = Style },
        new("style.borders.right.color", "#00FF00") { At = Style },
        new("style.borders.top.lineStyle", "Dashed") { At = Style },
        new("style.borders.top.color", "#0000FF") { At = Style },
        new("style.borders.bottom.lineStyle", "Double") { At = Style },
        new("style.borders.bottom.color", "#808080") { At = Style },
        new("style.borders.diagonal.lineStyle", "Hair") { At = Style },
        new("style.borders.diagonal.color", "#FFFF00") { At = Style },
        new("style.borders.diagonalUp", true) { At = Style },
        new("style.borders.diagonalDown", true) { At = Style },

        new("row.height", 30.0) { At = Sheet + "/row/2" },
        new("row.isHidden", true) { At = Sheet + "/row/2" },
        new("column.width", 20.0) { At = Sheet + "/column/C" },
        new("column.isHidden", true) { At = Sheet + "/column/C" },

        new("comment.note", "Check this") { Prepare = [AddComment] },
        new("comment.author", "Ann") { Prepare = [AddComment] },
        new("comment.isVisible", true) { Prepare = [AddComment] },

        new("hyperlink.address", "https://example.org/b") { Prepare = [AddHyperlink] },
        new("hyperlink.textToDisplay", "Open the site") { Prepare = [AddHyperlink] },
        new("hyperlink.screenTip", "Goes to example") { Prepare = [AddHyperlink] },

        new("validation.type", "WholeNumber") { Prepare = [AddValidation] },
        new("validation.operator", "GreaterThan") { Prepare = [AddValidation, Validation("\"type\": \"WholeNumber\"")] },
        new("validation.formula1", "10") { Prepare = [AddValidation, Validation("\"type\": \"WholeNumber\", \"operator\": \"GreaterThan\"")] },
        new("validation.formula2", "20") { Prepare = [AddValidation, Validation("\"type\": \"WholeNumber\", \"operator\": \"Between\", \"formula1\": \"10\"")] },
        new("validation.alertStyle", "Warning") { Prepare = [AddValidation] },
        new("validation.ignoreBlank", true) { Prepare = [AddValidation] },
        new("validation.inCellDropDown", false) { Prepare = [AddValidation, Validation("\"type\": \"List\", \"formula1\": \"\\\"East,West\\\"\"")] },
        new("validation.showInput", true) { Prepare = [AddValidation] },
        new("validation.inputTitle", "Region") { Prepare = [AddValidation] },
        new("validation.inputMessage", "Pick a region") { Prepare = [AddValidation] },
        new("validation.showError", true) { Prepare = [AddValidation] },
        new("validation.errorTitle", "Wrong") { Prepare = [AddValidation] },
        new("validation.errorMessage", "Not a region") { Prepare = [AddValidation] },

        new("rule.operator", "LessThan") { Prepare = [Rule("CellValue", """, "operator": "Between", "formula1": "1", "formula2": "5" """)], At = RuleAt },
        new("rule.formula1", "7") { Prepare = [CellValueRule], At = RuleAt },
        new("rule.formula2", "9") { Prepare = [Rule("CellValue", """, "operator": "Between", "formula1": "1", "formula2": "5" """)], At = RuleAt },
        new("rule.stopIfTrue", true) { Prepare = [CellValueRule], At = RuleAt },
        new("rule.colorScaleCount", 3) { Prepare = [Rule("ColorScale")], At = RuleAt },
        new("rule.minColor", "#000000") { Prepare = [Rule("ColorScale")], At = RuleAt },
        new("rule.midColor", "#808080") { Prepare = [Rule("ColorScale"), """{"set": "sheet/Sheet1/conditionalFormatting/B2:B20/rule/1", "props": {"colorScaleCount": 3}}"""], At = RuleAt },
        new("rule.maxColor", "#FFFFFF") { Prepare = [Rule("ColorScale")], At = RuleAt },
        new("rule.barColor", "#123456") { Prepare = [Rule("DataBar")], At = RuleAt },
        new("rule.style.font.color", "#FF0000") { Prepare = [CellValueRule], At = RuleAt },
        new("rule.style.font.isBold", true) { Prepare = [CellValueRule], At = RuleAt },
        new("rule.style.font.isItalic", true) { Prepare = [CellValueRule], At = RuleAt },
        new("rule.style.pattern", "Solid") { Prepare = [CellValueRule], At = RuleAt },
        new("rule.style.foregroundColor", "#FFC7CE") { Prepare = [CellValueRule], At = RuleAt },

        new("table.displayName", "Sales") { Prepare = [TableHeaders, AddTable] },
        new("table.showTotals", true) { Prepare = [TableHeaders, AddTable] },
        new("table.tableStyleType", "TableStyleMedium2") { Prepare = [TableHeaders, AddTable] },
        new("table.showTableStyleFirstColumn", true) { Prepare = [TableHeaders, AddStyledTable] },
        new("table.showTableStyleLastColumn", true) { Prepare = [TableHeaders, AddStyledTable] },
        new("table.showTableStyleRowStripes", false) { Prepare = [TableHeaders, AddStyledTable] },
        new("table.showTableStyleColumnStripes", true) { Prepare = [TableHeaders, AddStyledTable] },
        new("table.comment", "Sales by region") { Prepare = [TableHeaders, AddTable] },

        new("picture.name", "Logo") { Prepare = [AddPicture] },
        new("shape.name", "Callout") { Prepare = [AddShape] },

        new("pageSetup.orientation", "Landscape") { At = PageSetup },
        new("pageSetup.paperSize", "PaperA4") { At = PageSetup },
        new("pageSetup.firstPageNumber", 3) { At = PageSetup },
        new("pageSetup.scale", 80) { At = PageSetup },
        new("pageSetup.fitToPagesWide", 1) { At = PageSetup },
        new("pageSetup.fitToPagesTall", 2) { At = PageSetup },
        new("pageSetup.printArea", "A1:F20") { At = PageSetup, ReadsAs = "$A$1:$F$20" },
        new("pageSetup.printTitleRows", "$1:$1") { At = PageSetup },
        new("pageSetup.printTitleColumns", "$A:$A") { At = PageSetup },
        new("pageSetup.topMargin", 72.0) { At = PageSetup },
        new("pageSetup.bottomMargin", 36.0) { At = PageSetup },
        new("pageSetup.leftMargin", 18.0) { At = PageSetup },
        new("pageSetup.rightMargin", 27.0) { At = PageSetup },
        new("pageSetup.headerMargin", 9.0) { At = PageSetup },
        new("pageSetup.footerMargin", 12.0) { At = PageSetup },
        new("pageSetup.leftHeader", "Draft") { At = PageSetup },
        new("pageSetup.centerHeader", "&A") { At = PageSetup },
        new("pageSetup.rightHeader", "&D") { At = PageSetup },
        new("pageSetup.leftFooter", "Contoso") { At = PageSetup },
        new("pageSetup.centerFooter", "Page &P of &N") { At = PageSetup },
        new("pageSetup.rightFooter", "&F") { At = PageSetup },
        new("pageSetup.printGridlines", true) { At = PageSetup },
        new("pageSetup.printHeadings", true) { At = PageSetup },
        new("pageSetup.centerHorizontally", true) { At = PageSetup },
        new("pageSetup.centerVertically", true) { At = PageSetup },

        new("protection.isProtected", true) { At = Protection },
        new("protection.selectLockedCells", true) { Prepare = [Protect], At = Protection },
        new("protection.selectUnlockedCells", true) { Prepare = [Protect], At = Protection },
    ];

    public static TheoryData<string> Settable => [.. Table.Settable];

    [Theory]
    [MemberData(nameof(Settable))]
    public void A_settable_row_lands_in_the_saved_file(string row) =>
        Table.Check(Assert.Single(Cases, item => item.Row == row));

    [Fact]
    public void Every_declaration_has_a_case_and_every_case_a_declaration() =>
        Table.AssertCovered(Cases, CoversAttribute.In(typeof(PersistenceTests).Assembly));
}

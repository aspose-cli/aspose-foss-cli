using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>
/// A workbook built with the engine's API that holds one object of every kind the table lists, and
/// values different from the engine's defaults, so a read that ignored the file would show.
/// </summary>
internal static class RichBook
{
    public const string Sheet = "Report";
    public const string Hidden = "Archive";

    /// <summary>The objects a read without <c>--at</c> lists, in document order.</summary>
    public static readonly string[] Listed =
    [
        "workbook",
        $"sheet/{Sheet}",
        $"sheet/{Sheet}/name/Local",
        $"sheet/{Sheet}/merge/A1:C1",
        $"sheet/{Sheet}/comment/C3",
        $"sheet/{Sheet}/hyperlink/D2",
        $"sheet/{Sheet}/hyperlink/D3:E3",
        $"sheet/{Sheet}/validation/E2:E9",
        $"sheet/{Sheet}/conditionalFormatting/B2:B4",
        $"sheet/{Sheet}/conditionalFormatting/B2:B4/rule/1",
        $"sheet/{Sheet}/conditionalFormatting/B2:B4/rule/2",
        $"sheet/{Sheet}/table/1",
        $"sheet/{Sheet}/picture/1",
        $"sheet/{Sheet}/shape/1",
        $"sheet/{Sheet}/chart/1",
        $"sheet/{Hidden}",
        "name/Total",
    ];

    public static string Write(string path)
    {
        using var workbook = new Workbook();
        workbook.DocumentProperties.Title = "Quarterly";
        workbook.DocumentProperties.Subject = "Sales";
        workbook.DocumentProperties.Author = "Bo Chen";
        workbook.DocumentProperties.Keywords = "q3";
        workbook.DocumentProperties.Comments = "Draft";
        workbook.DocumentProperties.Category = "Finance";
        workbook.DocumentProperties.Company = "Contoso";
        workbook.DocumentProperties.Manager = "Ann Lee";

        Worksheet sheet = workbook.Worksheets[0];
        sheet.Name = Sheet;
        sheet.TabColor = Color.FromArgb(255, 0x12, 0x34, 0x56);
        sheet.ShowGridlines = false;
        sheet.Zoom = 85;
        workbook.Worksheets.Add(Hidden);
        workbook.Worksheets[Hidden].VisibilityType = VisibilityType.Hidden;
        workbook.Worksheets.ActiveSheetName = Hidden;

        workbook.DefinedNames.Add("Total", $"{Sheet}!$B$2:$B$4");
        int local = workbook.DefinedNames.Add("Local", $"{Sheet}!$A$1", 0);
        workbook.DefinedNames[local].Comment = "A local name";

        Aspose.Cells_FOSS.Cells cells = sheet.Cells;
        cells["A1"].PutValue("Title");
        cells["B2"].PutValue(1.5);
        cells["B3"].PutValue(2);
        cells["B4"].PutValue(true);
        cells["B5"].PutValue(new DateTime(2026, 9, 28, 13, 45, 30));
        cells["B6"].Formula = "=SUM(B2:B3)";
        Style style = cells["B2"].GetStyle();
        style.Font.Name = "Arial";
        style.Font.Size = 13;
        style.Font.IsItalic = true;
        style.Font.Color = Color.FromArgb(255, 0xFF, 0, 0);
        style.Pattern = FillPattern.Solid;
        style.ForegroundColor = Color.FromArgb(255, 0xFF, 0xFF, 0);
        style.NumberFormat = "0.00";
        style.HorizontalAlignment = HorizontalAlignmentType.Right;
        style.Borders.Bottom.LineStyle = BorderStyleType.Thick;
        style.Borders.Bottom.Color = Color.FromArgb(255, 0, 0, 0xFF);
        cells["B2"].SetStyle(style);
        cells.Rows[1].Height = 24;
        cells.Rows[6].IsHidden = true;
        cells.Columns[1].Width = 18.5;
        cells.Merge(0, 0, 1, 3);

        sheet.Comments.Add("C3").Note = "Check the total";
        sheet.Comments["C3"].Author = "Ann";

        sheet.Hyperlinks.Add("D2", 1, 1, "https://example.com/report");
        sheet.Hyperlinks[0].TextToDisplay = "Report";
        sheet.Hyperlinks[0].ScreenTip = "Open the report";
        sheet.Hyperlinks.Add("D3", 1, 2, $"{Hidden}!A1");

        Validation validation = sheet.Validations[sheet.Validations.Add(CellArea.CreateCellArea("E2", "E9"))];
        validation.Type = ValidationType.WholeNumber;
        validation.Operator = OperatorType.Between;
        validation.Formula1 = "1";
        validation.Formula2 = "9";
        validation.AddArea(CellArea.CreateCellArea("G2", "G3"));

        FormatConditionCollection format = sheet.ConditionalFormattings[sheet.ConditionalFormattings.Add()];
        format.AddArea(CellArea.CreateCellArea("B2", "B4"));
        format[format.AddCondition(FormatConditionType.CellValue, OperatorType.GreaterThan, "1", null)].StopIfTrue = true;
        format.AddCondition(FormatConditionType.ColorScale);

        ListObject table = sheet.ListObjects[sheet.ListObjects.Add("I1", "J4", true)];
        table.DisplayName = "Regions";
        table.TableStyleType = TableStyleType.TableStyleLight9;

        sheet.Pictures.Add(9, 1, 12, 3, Png.Red(3, 2));
        sheet.Shapes.Add(14, 1, 16, 2, AutoShapeType.Heart);
        sheet.Charts.Add(ChartType.Pie, $"{Sheet}!$B$2:$B$3", 18, 1, 28, 6);

        sheet.PageSetup.Orientation = PageOrientationType.Landscape;
        sheet.PageSetup.PaperSize = PaperSizeType.PaperA4;
        sheet.PageSetup.PrintArea = "A1:J30";
        sheet.PageSetup.CenterFooter = "&P";
        sheet.Protection.IsProtected = true;

        workbook.Save(path, SaveFormat.Xlsx);
        return path;
    }
}

using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>
/// What a sheet holds beside its cells: comments, hyperlinks, data validations, conditional formats,
/// tables, pictures, shapes and charts. A comment is named by its cell; a hyperlink, a validation and a conditional
/// format by its (first) area; a table, a picture, a shape, a chart and a conditional format's rule by its position from 1.
/// </summary>
internal static class SheetObjects
{
    public static void Place(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        PlaceComments(table, sheet);
        PlaceHyperlinks(table, sheet);
        PlaceValidations(table, sheet);
        PlaceConditionalFormats(table, sheet);
        PlaceTables(table, sheet);
        PlaceDrawings(table, sheet);
    }

    private static void PlaceComments(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<Comment> comment = new("comment", "A cell's comment (a note), named by its cell.");
        comment.Add(new Row<Comment, string>("note", "The comment's text.", CellsForms.Text, static c => c.Note ?? "") { Set = static (c, v) => c.Note = v, Searchable = true });
        comment.Add(new Row<Comment, string>("author", "Who wrote the comment.", CellsForms.Text, static c => c.Author ?? "") { Set = static (c, v) => c.Author = v });
        comment.Add(new Row<Comment, bool>("isVisible", "Whether the comment shows without pointing at its cell.", ValueKinds.Boolean, static c => c.IsVisible) { Set = static (c, v) => c.IsVisible = v });
        table.Place(sheet, comment, new Locator<Sheet, Comment>(
            "comment",
            [CellsForms.CellKey],
            static (_, c) => [new A1(c.Row, c.Column).ToString()],
            // A file made elsewhere can hold two comments on one cell, which the engine's lookup by cell does not tell apart.
            static (parent, key) =>
            {
                A1 cell = A1.Parse(key[0]);
                return Comments(parent).Where(c => c.Row == cell.Row && c.Column == cell.Column);
            })
        {
            List = Comments,
        },
        new Adder<Sheet, Comment>(
            "comment",
            "Adds a comment to a cell that has none.",
            [Argument.Value("cell", "The cell, such as B2.", CellsForms.CellKey)],
            static (parent, args) => parent.Worksheet.Comments.Add(args.Get<string>("cell"))));
    }

    private static void PlaceHyperlinks(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<Hyperlink> hyperlink = new("hyperlink", "A hyperlink, named by the cells it is on, such as B2 or B2:C3; links never overlap.");
        hyperlink.Add(CellsTable.Field<Hyperlink, string>("area", "The cells the link is on, such as B2 or B2:C3.", ValueKinds.Text, static h => h.Area));
        hyperlink.Add(CellsTable.Field<Hyperlink, string>("address", "Where the link goes: a URL, a file path, mailto:, or a place in the workbook such as Sheet2!A1. CLI and engine never open it.", CellsForms.NonEmptyText, static h => h.Address, static (h, v) => h.Address = v) with { Searchable = true });
        hyperlink.Add(CellsTable.Field<Hyperlink, string>("textToDisplay", "The link's display text; does not fill an empty cell, so write the cell's value too.", CellsForms.Text, static h => h.TextToDisplay ?? "", static (h, v) => h.TextToDisplay = v) with { Searchable = true });
        hyperlink.Add(CellsTable.Field<Hyperlink, string>("screenTip", "The tip shown when pointing at the link.", CellsForms.Text, static h => h.ScreenTip ?? "", static (h, v) => h.ScreenTip = v));
        hyperlink.Add(CellsTable.Field<Hyperlink, TargetModeType>("linkType", "What kind of place the address names.", ValueKinds.Enum<TargetModeType>(), static h => h.LinkType));
        table.Place(sheet, hyperlink, CellsTable.ByPlace<Hyperlink>("hyperlink", static w => Enumerable.Range(0, w.Hyperlinks.Count).Select(index => w.Hyperlinks[index]), static h => Area.Parse(h.Area)),
            new Adder<Sheet, Hyperlink>(
                "hyperlink",
                "Adds a link on an area that no other link covers.",
                [
                    Argument.Value("area", "The cells, such as B2:B2.", CellsForms.AreaForm),
                    Argument.Value("address", "Where the link goes: a URL, a file path, mailto:, or a place such as Sheet2!A1.", CellsForms.NonEmptyText),
                ],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    HyperlinkCollection links = parent.Worksheet.Hyperlinks;
                    return links[links.Add(area.First.Row, area.First.Column, area.Rows, area.Columns, args.Get<string>("address"))];
                }));
    }

    private static void PlaceValidations(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<Validation> validation = new("validation", "A data validation: the rule the cells of its areas accept, named by its first area, such as A2:A20; validations never overlap.");
        validation.Add(CellsTable.Field<Validation, string>("areas", "The areas it covers, separated by spaces, such as A2:A20 C2:C20.", ValueKinds.Text, static v => Areas(v.Areas)));
        validation.Add(CellsTable.Field<Validation, ValidationType>("type", "What the cells accept; List takes formula1 as the list.", ValidationTypes, static v => v.Type, static (v, x) => v.Type = x));
        validation.Add(CellsTable.Field<Validation, OperatorType>("operator", "How a value compares with formula1 and formula2.", Operators, static v => v.Operator, static (v, x) => v.Operator = x));
        validation.Add(CellsTable.Field<Validation, string>("formula1", "The first bound, or the list, such as 10, \"East,West\" or $H$1:$H$5.", CellsForms.Text, static v => v.Formula1 ?? "", static (v, x) => v.Formula1 = x));
        validation.Add(CellsTable.Field<Validation, string>("formula2", "The second bound, for Between and NotBetween.", CellsForms.Text, static v => v.Formula2 ?? "", static (v, x) => v.Formula2 = x));
        validation.Add(CellsTable.Field<Validation, ValidationAlertType>("alertStyle", "How a wrong value is met: Stop refuses it.", ValueKinds.Enum(ValidationAlertType.Stop, ValidationAlertType.Warning, ValidationAlertType.Information), static v => v.AlertStyle, static (v, x) => v.AlertStyle = x));
        validation.Add(CellsTable.Field<Validation, bool>("ignoreBlank", "Whether an empty cell is accepted.", ValueKinds.Boolean, static v => v.IgnoreBlank, static (v, x) => v.IgnoreBlank = x));
        validation.Add(CellsTable.Field<Validation, bool>("inCellDropDown", "Whether a List shows its drop-down.", ValueKinds.Boolean, static v => v.InCellDropDown, static (v, x) => v.InCellDropDown = x));
        validation.Add(CellsTable.Field<Validation, bool>("showInput", "Whether the input message shows when a cell is selected.", ValueKinds.Boolean, static v => v.ShowInput, static (v, x) => v.ShowInput = x));
        validation.Add(CellsTable.Field<Validation, string>("inputTitle", "The input message's title.", CellsForms.Text, static v => v.InputTitle ?? "", static (v, x) => v.InputTitle = x));
        validation.Add(CellsTable.Field<Validation, string>("inputMessage", "The input message.", CellsForms.Text, static v => v.InputMessage ?? "", static (v, x) => v.InputMessage = x));
        validation.Add(CellsTable.Field<Validation, bool>("showError", "Whether the error message shows for a wrong value.", ValueKinds.Boolean, static v => v.ShowError, static (v, x) => v.ShowError = x));
        validation.Add(CellsTable.Field<Validation, string>("errorTitle", "The error message's title.", CellsForms.Text, static v => v.ErrorTitle ?? "", static (v, x) => v.ErrorTitle = x));
        validation.Add(CellsTable.Field<Validation, string>("errorMessage", "The error message.", CellsForms.Text, static v => v.ErrorMessage ?? "", static (v, x) => v.ErrorMessage = x));
        table.Place(sheet, validation, CellsTable.ByPlace<Validation>("validation", static w => Enumerable.Range(0, w.Validations.Count).Select(index => w.Validations[index]), static v => CellsTable.FirstOf(v.Areas)),
            new Adder<Sheet, Validation>(
                "validation",
                "Adds a validation that accepts any value on an area no other validation covers; its rows then set the rule.",
                [Argument.Value("area", "The cells, such as A2:A20.", CellsForms.AreaForm)],
                static (parent, args) =>
                {
                    ValidationCollection validations = parent.Worksheet.Validations;
                    int index = validations.Add(CellsTable.CellArea(args.Get<Area>("area")));
                    return validations[index];
                }));
    }

    private static void PlaceConditionalFormats(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<FormatConditionCollection> format = new("conditionalFormatting", "A conditional format: the areas it covers and its rules, named by its first area, such as B2:B20. Two formats with the same first area cannot be told apart: give one more rules instead.");
        format.Add(CellsTable.Field<FormatConditionCollection, string>("areas", "The areas it covers, separated by spaces.", ValueKinds.Text,
            static f => Areas(Enumerable.Range(0, f.RangeCount).Select(f.GetCellArea))));
        table.Place(sheet, format, CellsTable.ByPlace<FormatConditionCollection>("conditionalFormatting", static w => Enumerable.Range(0, w.ConditionalFormattings.Count).Select(index => w.ConditionalFormattings[index]), CellsTable.FirstArea),
            new Adder<Sheet, FormatConditionCollection>(
                "conditionalFormatting",
                "Adds a conditional format on an area with its first rule; the rule's rows then set its formatting.",
                [Argument.Value("area", "The cells, such as B2:B20.", CellsForms.AreaForm), .. RuleArguments()],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    ConditionalFormattingCollection formats = parent.Worksheet.ConditionalFormattings;
                    for (int existing = 0; existing < formats.Count; existing++)
                    {
                        if (CellsTable.FirstArea(formats[existing]) == area)
                        {
                            string at = Locators.Address("sheet", parent.Worksheet.Name, "conditionalFormatting", area.Place);
                            throw new CliError(ErrorCode.ADDRESS_AMBIGUOUS,
                                $"sheet '{parent.Worksheet.Name}' already has a conditional format whose first area is {area.Place}; add another rule to {at} instead",
                                new JsonObject { ["at"] = at });
                        }
                    }

                    int index = formats.Add();
                    AddRule(formats[index], args, CellsTable.CellArea(area));
                    return formats[index];
                }));

        ObjectKind<Numbered<FormatCondition>> rule = new("rule", "A rule of a conditional format: when it applies and how the cells then look.");
        rule.Add(Read<FormatCondition, FormatConditionType>("type", "What the rule tests.", ValueKinds.Enum<FormatConditionType>(), static c => c.Type));
        rule.Add(Write<FormatCondition, OperatorType>("operator", "For CellValue: how the value compares with formula1 and formula2.", Comparisons, static c => c.Operator, static (c, v) => c.Operator = v) with { When = static r => r.Item.Type == FormatConditionType.CellValue });
        rule.Add(Write<FormatCondition, string>("formula1", "For CellValue the first bound and for Expression the formula, without '='; for the text tests the text, which cannot start with '=' when written.", CellsForms.Text, static c => c.Formula1 ?? "", static (c, v) =>
        {
            CheckRuleFormula1(c.Type, v);
            c.Formula1 = v;
        }) with { When = static r => r.Item.Type is FormatConditionType.CellValue or FormatConditionType.Expression or FormatConditionType.ContainsText or FormatConditionType.NotContainsText or FormatConditionType.BeginsWith or FormatConditionType.EndsWith });
        rule.Add(Write<FormatCondition, string>("formula2", "For CellValue with Between or NotBetween: the second bound.", CellsForms.Formula, static c => c.Formula2 ?? "", static (c, v) => c.Formula2 = v) with { When = static r => r.Item.Type == FormatConditionType.CellValue });
        rule.Add(Write<FormatCondition, bool>("stopIfTrue", "Whether the rules after this one are skipped where it applies.", ValueKinds.Boolean, static c => c.StopIfTrue, static (c, v) => c.StopIfTrue = v));
        rule.Add(Write<FormatCondition, int>("colorScaleCount", "For ColorScale: 2, or 3 to use midColor.", ValueKinds.BoundedInteger(2, 3), static c => c.ColorScaleCount, static (c, v) => c.ColorScaleCount = v) with { When = static r => r.Item.Type == FormatConditionType.ColorScale });
        rule.Add(Write<FormatCondition, Color>("minColor", "For ColorScale: the color of the lowest value.", CellsForms.RequiredColor, static c => c.MinColor, static (c, v) => c.MinColor = v) with { When = static r => r.Item.Type == FormatConditionType.ColorScale });
        rule.Add(Write<FormatCondition, Color>("midColor", "For ColorScale whose colorScaleCount is already 3 (set it in an earlier operation): the color of the middle value.", CellsForms.RequiredColor, static c => c.MidColor, static (c, v) => c.MidColor = v) with { When = static r => r.Item.Type == FormatConditionType.ColorScale && r.Item.ColorScaleCount == 3 });
        rule.Add(Write<FormatCondition, Color>("maxColor", "For ColorScale: the color of the highest value.", CellsForms.RequiredColor, static c => c.MaxColor, static (c, v) => c.MaxColor = v) with { When = static r => r.Item.Type == FormatConditionType.ColorScale });
        rule.Add(Write<FormatCondition, Color>("barColor", "For DataBar: the bar's color.", CellsForms.RequiredColor, static c => c.BarColor, static (c, v) => c.BarColor = v) with { When = static r => r.Item.Type == FormatConditionType.DataBar });
        rule.Add(RuleStyle("style.font.color", "The font's color where the rule applies; null for unchanged.", CellsForms.Color, static s => s.Font.Color, static (s, v) => s.Font.Color = v));
        rule.Add(RuleStyle("style.font.isBold", "Whether the font is bold where the rule applies.", ValueKinds.Boolean, static s => s.Font.IsBold, static (s, v) => s.Font.IsBold = v));
        rule.Add(RuleStyle("style.font.isItalic", "Whether the font is italic where the rule applies.", ValueKinds.Boolean, static s => s.Font.IsItalic, static (s, v) => s.Font.IsItalic = v));
        rule.Add(RuleStyle("style.pattern", "The fill's pattern where the rule applies; Solid fills with style.foregroundColor.", CellsForms.Patterns, static s => s.Pattern, static (s, v) => s.Pattern = v));
        rule.Add(RuleStyle("style.foregroundColor", "The fill's color where the rule applies.", CellsForms.Color, static s => s.ForegroundColor, static (s, v) => s.ForegroundColor = v));
        table.Place(format, rule, CellsTable.ByOrdinal<FormatConditionCollection, FormatCondition>("rule", static f => f.Count, static (f, index) => f[index]),
            new Adder<FormatConditionCollection, Numbered<FormatCondition>>(
                "rule",
                "Adds a rule to a conditional format.",
                RuleArguments(),
                static (parent, args) =>
                {
                    int index = AddRule(parent, args, null);
                    return new(parent[index], index);
                }));
    }

    private sealed record SheetTable(Worksheet Sheet, ListObject Table);

    // The engine rejects duplicate table names on the same sheet during add and rename; checking explicitly
    // keeps both paths on FEATURE_UNSUPPORTED instead of swallowing unrelated engine errors or leaking ENGINE_ERROR.
    private static void CheckTableName(Worksheet sheet, string name, int? ownIndex = null)
    {
        ListObjectCollection lists = sheet.ListObjects;
        for (int index = 0; index < lists.Count; index++)
        {
            if (index != ownIndex && string.Equals(lists[index].DisplayName, name, StringComparison.OrdinalIgnoreCase))
            {
                string guidance = ownIndex is null
                    ? $"The engine assigns '{name}' to a new table; rename the existing table on sheet '{sheet.Name}' first."
                    : "Tables and defined names share one set of names, whatever the case: give the table another displayName.";
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"Table name '{name}' duplicates table '{lists[index].DisplayName}' on sheet '{sheet.Name}'. {guidance}");
            }
        }
    }

    private static void PlaceTables(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<Numbered<SheetTable>> list = new("table", "A table (a list object) on an area of cells.");
        list.Add(new Row<Numbered<SheetTable>, string>(
            "displayName",
            "The table's name, such as Sales: a letter, _ or \\ first, then letters, digits, _, ., \\ or ?, unlike a cell reference; no other table and no defined name of the workbook has it, whatever the case.",
            CellsForms.Name,
            static t => t.Item.Table.DisplayName)
        {
            Set = static (t, name) =>
            {
                CheckTableName(t.Item.Sheet, name, t.Index);
                t.Item.Table.DisplayName = name;
            },
        });
        list.Add(Read<SheetTable, string>("area", "The cells it covers, its header row included.", ValueKinds.Text, static t => CellsTable.Anchor(t.Table.StartRow, t.Table.StartColumn, t.Table.EndRow, t.Table.EndColumn)));
        list.Add(Read<SheetTable, bool>("showHeaderRow", "Whether its first row is the header row.", ValueKinds.Boolean, static t => t.Table.ShowHeaderRow));
        list.Add(Write<SheetTable, bool>("showTotals", "Whether a totals row shows below it.", ValueKinds.Boolean, static t => t.Table.ShowTotals, static (t, v) => t.Table.ShowTotals = v));
        list.Add(Write<SheetTable, TableStyleType>("tableStyleType", "Its built-in style.", TableStyles, static t => t.Table.TableStyleType, static (t, v) => t.Table.TableStyleType = v));
        list.Add(Write<SheetTable, bool>("showTableStyleFirstColumn", "Whether the style marks the first column.", ValueKinds.Boolean, static t => t.Table.ShowTableStyleFirstColumn, static (t, v) => t.Table.ShowTableStyleFirstColumn = v) with { When = static t => t.Item.Table.TableStyleType != TableStyleType.None });
        list.Add(Write<SheetTable, bool>("showTableStyleLastColumn", "Whether the style marks the last column.", ValueKinds.Boolean, static t => t.Table.ShowTableStyleLastColumn, static (t, v) => t.Table.ShowTableStyleLastColumn = v) with { When = static t => t.Item.Table.TableStyleType != TableStyleType.None });
        list.Add(Write<SheetTable, bool>("showTableStyleRowStripes", "Whether the style bands the rows.", ValueKinds.Boolean, static t => t.Table.ShowTableStyleRowStripes, static (t, v) => t.Table.ShowTableStyleRowStripes = v) with { When = static t => t.Item.Table.TableStyleType != TableStyleType.None });
        list.Add(Write<SheetTable, bool>("showTableStyleColumnStripes", "Whether the style bands the columns.", ValueKinds.Boolean, static t => t.Table.ShowTableStyleColumnStripes, static (t, v) => t.Table.ShowTableStyleColumnStripes = v) with { When = static t => t.Item.Table.TableStyleType != TableStyleType.None });
        list.Add(Write<SheetTable, string>("comment", "The table's comment.", CellsForms.Text, static t => t.Table.Comment ?? "", static (t, v) => t.Table.Comment = v));
        table.Place(sheet, list, CellsTable.ByOrdinal<Sheet, SheetTable>("table", static s => s.Worksheet.ListObjects.Count, static (s, index) => new SheetTable(s.Worksheet, s.Worksheet.ListObjects[index])),
            new Adder<Sheet, Numbered<SheetTable>>(
                "table",
                "Makes a table of an area no other table covers.",
                [
                    Argument.Value("area", "The cells, its header row included, such as A1:D20.", CellsForms.AreaForm),
                    Argument.Value("hasHeaders", "Whether the first row holds the column names. That row must then already hold a text in each cell, different from the others whatever the case, and keep it until the workbook is saved.", ValueKinds.Boolean),
                ],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    ListObjectCollection lists = parent.Worksheet.ListObjects;
                    CheckTableName(parent.Worksheet, $"Table{lists.Count + 1}");
                    int index = lists.Add(area.First.Row, area.First.Column, area.Last.Row, area.Last.Column, args.Get<bool>("hasHeaders"));
                    return new(new SheetTable(parent.Worksheet, lists[index]), index);
                }));
    }

    private static void PlaceDrawings(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<Numbered<Picture>> picture = new("picture", "A picture on a sheet.");
        picture.Add(Write<Picture, string>("name", "The picture's name.", CellsForms.Text, static p => p.Name ?? "", static (p, v) => p.Name = v));
        picture.Add(Read<Picture, string>("anchor", "The cells it covers, such as B2:D8.", ValueKinds.Text, static p => CellsTable.Anchor(p.UpperLeftRow, p.UpperLeftColumn, p.LowerRightRow, p.LowerRightColumn)));
        picture.Add(Read<Picture, ImageType>("imageType", "The image's format.", ValueKinds.Enum<ImageType>(), static p => p.ImageType));
        table.Place(sheet, picture, CellsTable.ByOrdinal<Sheet, Picture>("picture", static s => s.Worksheet.Pictures.Count, static (s, index) => s.Worksheet.Pictures[index]),
            new Adder<Sheet, Numbered<Picture>>(
                "picture",
                "Places an image over an area of cells.",
                [
                    Argument.File("image", "The image file.", CellsFormats.Images),
                    Argument.Value("area", "The cells it covers, such as B2:D8.", CellsForms.AreaForm),
                ],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    PictureCollection pictures = parent.Worksheet.Pictures;
                    int index = pictures.Add(area.First.Row, area.First.Column, area.Last.Row, area.Last.Column, args.Get<byte[]>("image"));
                    Picture added = pictures[index];
                    return added.ImageType != ImageType.Unknown
                        ? new(added, index)
                        : throw new CliError(ErrorCode.FILE_CORRUPT, "The image file is not a valid image the engine recognizes (PNG, JPEG, GIF or BMP).");
                }));

        ObjectKind<Numbered<Shape>> shape = new("shape", "A drawn shape on a sheet. The engine gives shapes no text, fill or line.");
        shape.Add(Write<Shape, string>("name", "The shape's name.", CellsForms.Text, static s => s.Name ?? "", static (s, v) => s.Name = v));
        shape.Add(Read<Shape, string>("anchor", "The cells it covers, such as B2:D8.", ValueKinds.Text, static s => CellsTable.Anchor(s.UpperLeftRow, s.UpperLeftColumn, s.LowerRightRow, s.LowerRightColumn)));
        shape.Add(Read<Shape, AutoShapeType>("autoShapeType", "The shape's geometry.", ValueKinds.Enum<AutoShapeType>(), static s => s.AutoShapeType));
        table.Place(sheet, shape, CellsTable.ByOrdinal<Sheet, Shape>("shape", static s => s.Worksheet.Shapes.Count, static (s, index) => s.Worksheet.Shapes[index]),
            new Adder<Sheet, Numbered<Shape>>(
                "shape",
                "Draws a shape over an area of cells.",
                [
                    Argument.Value("type", "The shape's geometry.", ShapeTypes),
                    Argument.Value("area", "The cells it covers, such as B2:D8.", CellsForms.AreaForm),
                ],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    ShapeCollection shapes = parent.Worksheet.Shapes;
                    int index = shapes.Add(area.First.Row, area.First.Column, area.Last.Row, area.Last.Column, args.Get<AutoShapeType>("type"));
                    return new(shapes[index], index);
                }));

        ObjectKind<Numbered<Chart>> chart = new("chart", "A chart on a sheet. The engine reads only its name, type and anchor, and cannot change or delete one.");
        chart.Add(Read<Chart, string>("name", "The chart's name.", ValueKinds.Text, static c => c.Name ?? ""));
        chart.Add(Read<Chart, ChartType>("chartType", "The chart's type.", ValueKinds.Enum<ChartType>(), static c => c.ChartType));
        chart.Add(Read<Chart, string>("anchor", "The cells it covers, such as F2:M18.", ValueKinds.Text, static c => CellsTable.Anchor(c.UpperLeftRow, c.UpperLeftColumn, c.LowerRightRow, c.LowerRightColumn)));
        table.Place(sheet, chart, CellsTable.ByOrdinal<Sheet, Chart>("chart", static s => s.Worksheet.Charts.Count, static (s, index) => s.Worksheet.Charts[index]),
            new Adder<Sheet, Numbered<Chart>>(
                "chart",
                "Draws a chart of one series over an area of cells.",
                [
                    Argument.Value("type", "The chart's type; the engine creates the classic types only.", ChartTypes),
                    Argument.Value("data", "The series' values, such as Sheet1!$B$2:$B$9; no & or <, which the engine cannot write into a chart.", CellsForms.ChartData),
                    Argument.Value("area", "The cells it covers, such as F2:M18.", CellsForms.AreaForm),
                ],
                static (parent, args) =>
                {
                    Area area = args.Get<Area>("area");
                    ChartCollection charts = parent.Worksheet.Charts;
                    int index = charts.Add(args.Get<ChartType>("type"), args.Get<string>("data"), area.First.Row, area.First.Column, area.Last.Row, area.Last.Column);
                    return new(charts[index], index);
                }));
    }

    private static Argument[] RuleArguments() =>
    [
        Argument.Value("type", "What the rule tests.", RuleTypes),
        Argument.Value("operator", "For CellValue, which needs one: how the value compares with formula1 and formula2.", Comparisons, required: false),
        Argument.Value("formula1", "For CellValue the first bound and for Expression the formula, without '='; for the text tests the text, which cannot start with '=' when written.", CellsForms.Text, required: false),
        Argument.Value("formula2", "For CellValue with Between or NotBetween: the second bound.", CellsForms.Formula, required: false),
    ];

    /// <summary>Adds a rule, and with it the area for a format that has none yet.</summary>
    private static int AddRule(FormatConditionCollection format, Args args, CellArea? area)
    {
        FormatConditionType type = args.Get<FormatConditionType>("type");
        OperatorType comparison = args.Find<OperatorType?>("operator") ?? OperatorType.None;
        string formula1 = args.Find<string>("formula1") ?? "";
        string formula2 = args.Find<string>("formula2") ?? "";
        CheckRuleFormula1(type, formula1);
        return area is { } first
            ? format.Add(first, type, comparison, formula1, formula2)
            : format.AddCondition(type, comparison, formula1, formula2);
    }

    // The engine strips a leading '=' from FormatCondition.Formula1 on every rule type when written,
    // even though it reads text="=..." back verbatim from Excel-authored text rules.
    private static void CheckRuleFormula1(FormatConditionType type, string formula1)
    {
        if (!formula1.StartsWith('='))
        {
            return;
        }

        if (type is FormatConditionType.ContainsText or FormatConditionType.NotContainsText
            or FormatConditionType.BeginsWith or FormatConditionType.EndsWith)
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"formula1: the engine strips a leading '=' from {type} conditional formatting rules, so text starting with '=' cannot be written");
        }

        throw new CliError(ErrorCode.OPS_INVALID, "formula1: write the formula without a leading '='");
    }

    private static IEnumerable<Comment> Comments(Sheet parent) => Enumerable.Range(0, parent.Worksheet.Comments.Count).Select(index => parent.Worksheet.Comments[index]);

    private static string Areas(IEnumerable<CellArea> areas) => string.Join(' ', areas.Select(static area => CellsTable.AreaOf(area).ToString()));

    private static Row<Numbered<T>, V> Read<T, V>(string name, string help, ValueKind<V> kind, Func<T, V> get) => new(name, help, kind, found => get(found.Item));

    private static Row<Numbered<T>, V> Write<T, V>(string name, string help, ValueKind<V> kind, Func<T, V> get, Action<T, V> set) =>
        new(name, help, kind, found => get(found.Item)) { Set = (found, value) => set(found.Item, value) };

    /// <summary>A member of a rule's style: read from the rule's style, set on a copy that is set back.</summary>
    private static Row<Numbered<FormatCondition>, V> RuleStyle<V>(string name, string help, ValueKind<V> kind, Func<Style, V> get, Action<Style, V> set) =>
        Write<FormatCondition, V>(name, help, kind, condition => get(condition.Style), (condition, value) =>
        {
            Style style = condition.Style;
            set(style, value);
            condition.Style = style;
        }) with
        {
            When = static r => r.Item.Type is not (FormatConditionType.ColorScale or FormatConditionType.DataBar or FormatConditionType.IconSet),
        };

    private static readonly ValueKind<ValidationType> ValidationTypes = ValueKinds.Enum(
        ValidationType.AnyValue, ValidationType.WholeNumber, ValidationType.Decimal, ValidationType.List, ValidationType.Date, ValidationType.Time,
        ValidationType.TextLength, ValidationType.Custom);

    private static readonly ValueKind<OperatorType> Operators = ValueKinds.Enum(
        OperatorType.Between, OperatorType.Equal, OperatorType.GreaterThan, OperatorType.GreaterOrEqual, OperatorType.LessThan, OperatorType.LessOrEqual,
        OperatorType.None, OperatorType.NotBetween, OperatorType.NotEqual);

    // Only a CellValue rule compares, and the engine writes one compared by None in a way Excel cannot open.
    private static readonly ValueKind<OperatorType> Comparisons = ValueKinds.Enum(
        OperatorType.Between, OperatorType.Equal, OperatorType.GreaterThan, OperatorType.GreaterOrEqual, OperatorType.LessThan, OperatorType.LessOrEqual,
        OperatorType.NotBetween, OperatorType.NotEqual);

    // No TimePeriod: the engine writes the rule without its time period, and has nothing to set one with.
    private static readonly ValueKind<FormatConditionType> RuleTypes = ValueKinds.Enum(
        FormatConditionType.CellValue, FormatConditionType.Expression, FormatConditionType.ContainsText, FormatConditionType.NotContainsText,
        FormatConditionType.BeginsWith, FormatConditionType.EndsWith, FormatConditionType.DuplicateValues, FormatConditionType.UniqueValues,
        FormatConditionType.Top10, FormatConditionType.Bottom10, FormatConditionType.AboveAverage, FormatConditionType.BelowAverage,
        FormatConditionType.ColorScale, FormatConditionType.DataBar, FormatConditionType.IconSet);

    // No Custom: the engine does not keep it.
    private static readonly ValueKind<TableStyleType> TableStyles = ValueKinds.Enum(
        TableStyleType.None, TableStyleType.TableStyleLight1, TableStyleType.TableStyleLight2, TableStyleType.TableStyleLight3,
        TableStyleType.TableStyleLight4, TableStyleType.TableStyleLight5, TableStyleType.TableStyleLight6, TableStyleType.TableStyleLight7,
        TableStyleType.TableStyleLight8, TableStyleType.TableStyleLight9, TableStyleType.TableStyleLight10, TableStyleType.TableStyleLight11,
        TableStyleType.TableStyleLight12, TableStyleType.TableStyleLight13, TableStyleType.TableStyleLight14, TableStyleType.TableStyleLight15,
        TableStyleType.TableStyleLight16, TableStyleType.TableStyleLight17, TableStyleType.TableStyleLight18, TableStyleType.TableStyleLight19,
        TableStyleType.TableStyleLight20, TableStyleType.TableStyleLight21, TableStyleType.TableStyleMedium1, TableStyleType.TableStyleMedium2,
        TableStyleType.TableStyleMedium3, TableStyleType.TableStyleMedium4, TableStyleType.TableStyleMedium5, TableStyleType.TableStyleMedium6,
        TableStyleType.TableStyleMedium7, TableStyleType.TableStyleMedium8, TableStyleType.TableStyleMedium9, TableStyleType.TableStyleMedium10,
        TableStyleType.TableStyleMedium11, TableStyleType.TableStyleMedium12, TableStyleType.TableStyleMedium13, TableStyleType.TableStyleMedium14,
        TableStyleType.TableStyleMedium15, TableStyleType.TableStyleMedium16, TableStyleType.TableStyleMedium17, TableStyleType.TableStyleMedium18,
        TableStyleType.TableStyleMedium19, TableStyleType.TableStyleMedium20, TableStyleType.TableStyleMedium21, TableStyleType.TableStyleMedium22,
        TableStyleType.TableStyleMedium23, TableStyleType.TableStyleMedium24, TableStyleType.TableStyleMedium25, TableStyleType.TableStyleMedium26,
        TableStyleType.TableStyleMedium27, TableStyleType.TableStyleMedium28, TableStyleType.TableStyleDark1, TableStyleType.TableStyleDark2,
        TableStyleType.TableStyleDark3, TableStyleType.TableStyleDark4, TableStyleType.TableStyleDark5, TableStyleType.TableStyleDark6,
        TableStyleType.TableStyleDark7, TableStyleType.TableStyleDark8, TableStyleType.TableStyleDark9, TableStyleType.TableStyleDark10,
        TableStyleType.TableStyleDark11);

    // No Unknown, which names no geometry; no TextBox, which the engine does not keep; no Cylinder, which Excel cannot open.
    private static readonly ValueKind<AutoShapeType> ShapeTypes = ValueKinds.Enum(
        AutoShapeType.Rectangle, AutoShapeType.RoundedRectangle, AutoShapeType.Ellipse, AutoShapeType.Triangle, AutoShapeType.RightTriangle,
        AutoShapeType.Diamond, AutoShapeType.Pentagon, AutoShapeType.Hexagon, AutoShapeType.Octagon, AutoShapeType.Plus, AutoShapeType.Cube,
        AutoShapeType.Heart, AutoShapeType.Lightning, AutoShapeType.Sun, AutoShapeType.Moon, AutoShapeType.Cloud, AutoShapeType.RightArrow,
        AutoShapeType.LeftArrow, AutoShapeType.UpArrow, AutoShapeType.DownArrow, AutoShapeType.LeftRightArrow, AutoShapeType.UpDownArrow,
        AutoShapeType.Star4Point, AutoShapeType.Star5Point, AutoShapeType.Star6Point, AutoShapeType.Star7Point, AutoShapeType.Star8Point,
        AutoShapeType.Star10Point, AutoShapeType.Star12Point, AutoShapeType.Star16Point, AutoShapeType.Star24Point, AutoShapeType.Star32Point,
        AutoShapeType.MathPlus, AutoShapeType.StraightConnector, AutoShapeType.BentConnector, AutoShapeType.CurvedConnector);

    // The engine cannot create a Waterfall, Treemap, Sunburst, Histogram, BoxAndWhisker, Funnel or Map, and Unknown names no type;
    // it writes a Contour as a surface chart without the top view, which Excel shows as a 3-D surface.
    private static readonly ValueKind<ChartType> ChartTypes = ValueKinds.Enum(
        ChartType.Bar, ChartType.Column, ChartType.Line, ChartType.Area, ChartType.Pie, ChartType.Doughnut, ChartType.Scatter, ChartType.Bubble,
        ChartType.Radar, ChartType.Stock, ChartType.Bar3D, ChartType.Column3D, ChartType.Line3D, ChartType.Area3D, ChartType.Pie3D,
        ChartType.Surface3D, ChartType.SurfaceWireframe3D);
}

using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The workbook, its sheets, its defined names, and each sheet's page setup and protection.</summary>
internal static class SheetKinds
{
    public static ObjectKind<Workbook> Workbook()
    {
        ObjectKind<Workbook> workbook = new("workbook", "The workbook.");
        workbook.Add(new Row<Workbook, int>("sheetCount", "The number of sheets.", ValueKinds.Integer, static book => book.Worksheets.Count));
        workbook.Add(new Row<Workbook, string>("activeSheet", "The name of the sheet the workbook opens at. It must be visible at the end of the batch.", CellsForms.Text, static book => book.Worksheets.ActiveSheetName) { Set = static (book, name) => book.Worksheets.ActiveSheetName = name });
        workbook.Add(Property("title", static p => p.Title, static (p, v) => p.Title = v));
        workbook.Add(Property("subject", static p => p.Subject, static (p, v) => p.Subject = v));
        workbook.Add(Property("author", static p => p.Author, static (p, v) => p.Author = v));
        workbook.Add(Property("keywords", static p => p.Keywords, static (p, v) => p.Keywords = v));
        workbook.Add(Property("comments", static p => p.Comments, static (p, v) => p.Comments = v));
        workbook.Add(Property("category", static p => p.Category, static (p, v) => p.Category = v));
        workbook.Add(Property("company", static p => p.Company, static (p, v) => p.Company = v));
        workbook.Add(Property("manager", static p => p.Manager, static (p, v) => p.Manager = v));
        return workbook;
    }

    public static ObjectKind<Sheet> PlaceSheets(DocumentTable<Workbook> table)
    {
        ObjectKind<Sheet> sheet = new("sheet", "A worksheet, named by its name.");
        sheet.Add(new Row<Sheet, string>("name", "The name, unique in the workbook whatever the case. Formulas that name the sheet keep the old name: rename before writing them.", CellsForms.SheetName, static found => found.Worksheet.Name)
        {
            Set = static (found, name) => found.Worksheet.Name = Unique(found.Book, name, found.Worksheet.Name),
        });
        sheet.Add(new Row<Sheet, int>("index", "The position in the workbook, from 0.", ValueKinds.Integer, static found => found.Index));
        sheet.Add(new Row<Sheet, VisibilityType>("visibilityType", "The active sheet must be Visible when saved. Excel's menus cannot unhide a VeryHidden sheet.", ValueKinds.Enum(VisibilityType.Visible, VisibilityType.Hidden, VisibilityType.VeryHidden), static found => found.Worksheet.VisibilityType) { Set = static (found, value) => found.Worksheet.VisibilityType = value });
        sheet.Add(new Row<Sheet, Color>("tabColor", "The color of the sheet's tab; null for none.", CellsForms.Color, static found => found.Worksheet.TabColor) { Set = static (found, value) => found.Worksheet.TabColor = value });
        sheet.Add(Flag("showGridlines", "Whether gridlines show.", static w => w.ShowGridlines, static (w, v) => w.ShowGridlines = v));
        sheet.Add(Flag("showRowColumnHeaders", "Whether row numbers and column letters show.", static w => w.ShowRowColumnHeaders, static (w, v) => w.ShowRowColumnHeaders = v));
        sheet.Add(Flag("showZeros", "Whether cells holding zero show it.", static w => w.ShowZeros, static (w, v) => w.ShowZeros = v));
        sheet.Add(Flag("rightToLeft", "Whether column A is on the right.", static w => w.RightToLeft, static (w, v) => w.RightToLeft = v));
        sheet.Add(new Row<Sheet, int>("zoom", "The zoom of the sheet's view, in percent, 10 to 400.", ValueKinds.BoundedInteger(10, 400), static found => found.Worksheet.Zoom) { Set = static (found, value) => found.Worksheet.Zoom = value });

        // No delete: the engine keeps the position of each sheet-scoped name when a sheet before it goes.
        table.Place(table.Root, sheet, Locators.ByName<Workbook, Sheet>("sheet", Sheets, static found => found.Worksheet.Name),
        new Adder<Workbook, Sheet>(
            "sheet",
            "Appends an empty worksheet.",
            [Argument.Value("name", "The new sheet's name, unique in the workbook whatever the case.", CellsForms.SheetName)],
            static (book, args) =>
            {
                int index = book.Worksheets.Add(Unique(book, args.Get<string>("name"), null));
                return new Sheet(book.Worksheets[index], index, book);
            }));
        return sheet;
    }

    /// <summary>A defined name of the workbook sits under the workbook; one of a sheet's own scope sits under that sheet.</summary>
    public static void PlaceNames(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<DefinedName> name = new("name", "A defined name, such as one a formula uses.");
        name.Add(new Row<DefinedName, string>("formula", "What the name refers to, such as Sheet1!$A$1:$A$9, without '='.", CellsForms.Formula, static found => found.Formula) { Set = static (found, value) => found.Formula = value, Searchable = true });
        name.Add(new Row<DefinedName, bool>("hidden", "Whether Excel hides the name from its lists.", ValueKinds.Boolean, static found => found.Hidden) { Set = static (found, value) => found.Hidden = value });
        name.Add(new Row<DefinedName, string>("comment", "The name's comment.", CellsForms.Text, static found => found.Comment ?? "") { Set = static (found, value) => found.Comment = value });

        table.Place(table.Root, name, Names<Workbook>(static (_, defined) => defined.LocalSheetIndex is null, static book => book), NameAdd<Workbook>(static _ => null, static book => book));
        table.Place(sheet, name, Names<Sheet>(static (found, defined) => defined.LocalSheetIndex == found.Index, BookOf), NameAdd<Sheet>(static found => found.Index, BookOf));
    }

    public static void PlaceSettings(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<PageSetup> page = new("pageSetup", "How a sheet prints and exports to PDF.");
        page.Add(CellsTable.Field("orientation", "Portrait or Landscape; Default is the printer's.", ValueKinds.Enum(PageOrientationType.Default, PageOrientationType.Portrait, PageOrientationType.Landscape), static (PageSetup p) => p.Orientation, static (p, v) => p.Orientation = v));
        page.Add(CellsTable.Field("paperSize", "The paper size.", PaperSizes, static (PageSetup p) => p.PaperSize, static (p, v) => p.PaperSize = v));
        page.Add(CellsTable.Field("firstPageNumber", "The number of the first page, from 1; null to count from 1.", CellsForms.Optional(ValueKinds.BoundedInteger(min: 1)), static (PageSetup p) => p.FirstPageNumber, static (p, v) => p.FirstPageNumber = v));
        page.Add(CellsTable.Field("scale", "The print scale in percent, 10 to 400; null for none.", CellsForms.Optional(ValueKinds.BoundedInteger(10, 400)), static (PageSetup p) => p.Scale, static (p, v) => p.Scale = v));
        page.Add(CellsTable.Field("fitToPagesWide", "How many pages wide the sheet is fitted to, 0 or more; null for no fitting.", CellsForms.Optional(ValueKinds.BoundedInteger(min: 0)), static (PageSetup p) => p.FitToPagesWide, static (p, v) => p.FitToPagesWide = v));
        page.Add(CellsTable.Field("fitToPagesTall", "How many pages tall the sheet is fitted to, 0 or more; null for no fitting.", CellsForms.Optional(ValueKinds.BoundedInteger(min: 0)), static (PageSetup p) => p.FitToPagesTall, static (p, v) => p.FitToPagesTall = v));
        page.Add(CellsTable.Field("printArea", "The area that prints, such as A1:F20; empty for the whole sheet.", CellsForms.Text, static (PageSetup p) => p.PrintArea ?? "", static (p, v) => p.PrintArea = v));
        page.Add(CellsTable.Field("printTitleRows", "The rows repeated on every page, such as $1:$1; empty for none.", CellsForms.Text, static (PageSetup p) => p.PrintTitleRows ?? "", static (p, v) => p.PrintTitleRows = v));
        page.Add(CellsTable.Field("printTitleColumns", "The columns repeated on every page, such as $A:$A; empty for none.", CellsForms.Text, static (PageSetup p) => p.PrintTitleColumns ?? "", static (p, v) => p.PrintTitleColumns = v));
        page.Add(Margin("topMargin", static p => p.TopMarginInch, static (p, v) => p.TopMarginInch = v));
        page.Add(Margin("bottomMargin", static p => p.BottomMarginInch, static (p, v) => p.BottomMarginInch = v));
        page.Add(Margin("leftMargin", static p => p.LeftMarginInch, static (p, v) => p.LeftMarginInch = v));
        page.Add(Margin("rightMargin", static p => p.RightMarginInch, static (p, v) => p.RightMarginInch = v));
        page.Add(Margin("headerMargin", static p => p.HeaderMarginInch, static (p, v) => p.HeaderMarginInch = v));
        page.Add(Margin("footerMargin", static p => p.FooterMarginInch, static (p, v) => p.FooterMarginInch = v));
        page.Add(HeaderFooter("leftHeader", static p => p.LeftHeader, static (p, v) => p.LeftHeader = v));
        page.Add(HeaderFooter("centerHeader", static p => p.CenterHeader, static (p, v) => p.CenterHeader = v));
        page.Add(HeaderFooter("rightHeader", static p => p.RightHeader, static (p, v) => p.RightHeader = v));
        page.Add(HeaderFooter("leftFooter", static p => p.LeftFooter, static (p, v) => p.LeftFooter = v));
        page.Add(HeaderFooter("centerFooter", static p => p.CenterFooter, static (p, v) => p.CenterFooter = v));
        page.Add(HeaderFooter("rightFooter", static p => p.RightFooter, static (p, v) => p.RightFooter = v));
        page.Add(CellsTable.Field("printGridlines", "Whether gridlines print.", ValueKinds.Boolean, static (PageSetup p) => p.PrintGridlines, static (p, v) => p.PrintGridlines = v));
        page.Add(CellsTable.Field("printHeadings", "Whether row numbers and column letters print.", ValueKinds.Boolean, static (PageSetup p) => p.PrintHeadings, static (p, v) => p.PrintHeadings = v));
        page.Add(CellsTable.Field("centerHorizontally", "Whether the content is centered across the page.", ValueKinds.Boolean, static (PageSetup p) => p.CenterHorizontally, static (p, v) => p.CenterHorizontally = v));
        page.Add(CellsTable.Field("centerVertically", "Whether the content is centered down the page.", ValueKinds.Boolean, static (PageSetup p) => p.CenterVertically, static (p, v) => p.CenterVertically = v));
        table.Place(sheet, page, CellsTable.Single<Sheet, PageSetup>("pageSetup", static found => found.Worksheet.PageSetup));

        // Of the engine's protection flags only these keep their meaning: Excel reads the others, when
        // absent, as true, and the engine writes them only when true and reads them absent as false.
        ObjectKind<WorksheetProtection> protection = new("protection", "Whether a sheet is protected against changes, without a password.");
        protection.Add(CellsTable.Field("isProtected", "Whether the sheet is protected: its locked cells cannot be changed.", ValueKinds.Boolean, static (WorksheetProtection p) => p.IsProtected, static (p, v) => p.IsProtected = v));
        protection.Add(CellsTable.Field("selectLockedCells", "On a protected sheet (protect it in an earlier operation): whether locked cells cannot even be selected.", ValueKinds.Boolean, static (WorksheetProtection p) => p.SelectLockedCells, static (p, v) => p.SelectLockedCells = v) with { When = static p => p.IsProtected });
        protection.Add(CellsTable.Field("selectUnlockedCells", "On a protected sheet (protect it in an earlier operation): whether unlocked cells cannot be selected either.", ValueKinds.Boolean, static (WorksheetProtection p) => p.SelectUnlockedCells, static (p, v) => p.SelectUnlockedCells = v) with { When = static p => p.IsProtected });
        table.Place(sheet, protection, CellsTable.Single<Sheet, WorksheetProtection>("protection", static found => found.Worksheet.Protection));
    }

    /// <summary>A name Excel accepts beside the other sheets' names: they differ in more than case.</summary>
    /// <param name="own">The sheet's current name when it is renamed, which the new name may equal but for case.</param>
    private static string Unique(Workbook book, string name, string? own)
    {
        string? taken = book.Worksheets.Select(static worksheet => worksheet.Name)
            .FirstOrDefault(other => other != own && string.Equals(other, name, StringComparison.OrdinalIgnoreCase));
        return taken is null
            ? name
            : throw new CliError(ErrorCode.OPS_INVALID, $"the name '{name}' is the name of sheet '{taken}' but for case; sheet names differ in more than case",
                new System.Text.Json.Nodes.JsonObject { ["requested"] = name });
    }

    private static readonly ValueKind<PaperSizeType> PaperSizes = ValueKinds.Enum(
        PaperSizeType.Default, PaperSizeType.PaperLetter, PaperSizeType.PaperTabloid, PaperSizeType.PaperLegal, PaperSizeType.PaperStatement,
        PaperSizeType.PaperExecutive, PaperSizeType.PaperA3, PaperSizeType.PaperA4, PaperSizeType.PaperA5, PaperSizeType.PaperB4, PaperSizeType.PaperB5);

    private static IEnumerable<Sheet> Sheets(Workbook book) => book.Worksheets.Select((worksheet, index) => new Sheet(worksheet, index, book));

    private static Workbook BookOf(Sheet sheet) => sheet.Book;

    private static Locator<P, DefinedName> Names<P>(Func<P, DefinedName, bool> scoped, Func<P, Workbook> book) =>
        Locators.ByName<P, DefinedName>("name", parent => book(parent).DefinedNames.Where(found => scoped(parent, found)), static found => found.Name);

    private static Adder<P, DefinedName> NameAdd<P>(Func<P, int?> scope, Func<P, Workbook> book) => new(
        "name",
        "Defines a name in this scope.",
        [
            Argument.Value("name", "The name, such as Total: a letter, _ or \\ first, then letters, digits, _, ., \\ or ?, unlike a cell reference such as A1 or R1C1; no table of the workbook has it, whatever the case.", CellsForms.Name),
            Argument.Value("formula", "What it refers to, such as Sheet1!$A$1:$A$9, without '='.", CellsForms.Formula),
        ],
        (parent, args) => book(parent).DefinedNames[book(parent).DefinedNames.Add(args.Get<string>("name"), args.Get<string>("formula"), scope(parent))]);

    private static Row<Workbook, string> Property(string name, Func<DocumentProperties, string?> get, Action<DocumentProperties, string> set) =>
        new(name, $"The document property {name}; empty when the file has none.", CellsForms.Text, book => get(book.DocumentProperties) ?? "") { Set = (book, value) => set(book.DocumentProperties, value) };

    private static Row<Sheet, bool> Flag(string name, string help, Func<Worksheet, bool> get, Action<Worksheet, bool> set) =>
        new(name, help, ValueKinds.Boolean, found => get(found.Worksheet)) { Set = (found, value) => set(found.Worksheet, value) };

    private static Row<PageSetup, double> Margin(string name, Func<PageSetup, double> inches, Action<PageSetup, double> setInches) =>
        new(name, "The margin, in points, 0 or more.", ValueKinds.BoundedNumber(min: 0), page => Math.Round(inches(page) * 72, 6)) { Set = (page, points) => setInches(page, points / 72) };

    private static Row<PageSetup, string> HeaderFooter(string name, Func<PageSetup, string?> get, Action<PageSetup, string> set) =>
        new(name, "The text of this part of the header or footer, with Excel's codes such as &P for the page number (no &L, &C or &R section markers); empty for none.", CellsForms.HeaderFooter, page => get(page) ?? "") { Set = set };
}

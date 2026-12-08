using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>A worksheet with its position, which the engine does not give from the worksheet.</summary>
internal sealed record Sheet(Worksheet Worksheet, int Index);

/// <summary>A cell with its reference, which the engine's cell does not give back.</summary>
internal sealed record SheetCell(Cell Cell, A1 Reference);

/// <summary>A rectangle of cells the caller names; the engine has no range type.</summary>
internal sealed record SheetRange(Worksheet Worksheet, Area Area);

/// <summary>
/// The engine has no enumeration of cells and no used range, so a cell is reached by its reference
/// only, and a range repeats the same engine call for each cell within the bounds the caller gives.
/// </summary>
internal static class CellsTable
{
    public static DocumentTable<Workbook> Build()
    {
        ObjectKind<Workbook> workbook = new("workbook", "The workbook.");
        workbook.Add(new Row<Workbook, int>("sheetCount", "The number of sheets.", ValueKinds.Integer, static book => book.Worksheets.Count));

        ObjectKind<Sheet> sheet = new("sheet", "A worksheet, named by its name.");
        sheet.Add(new Row<Sheet, string>("name", "The name.", ValueKinds.Text, static found => found.Worksheet.Name));
        sheet.Add(new Row<Sheet, int>("index", "The position in the workbook, from 0.", ValueKinds.Integer, static found => found.Index));

        ObjectKind<SheetRange> range = new("range", "A rectangle of cells, reached by its address only. Read and search list its cells row by row.");
        range.Add(new Row<SheetRange, int>("rows", "The number of rows.", ValueKinds.Integer, static found => found.Area.Rows));
        range.Add(new Row<SheetRange, int>("columns", "The number of columns.", ValueKinds.Integer, static found => found.Area.Columns));

        ObjectKind<SheetCell> cell = new("cell", "A cell, reached by its reference, or listed in a range. Formulas are stored, never calculated.");
        cell.Add(new Row<SheetCell, object?>("value", "What the file stores: text, a number, a boolean, or null for an empty cell. A date-time is ISO 8601 text; an error is its text. A formula's value is the one last calculated by the program that saved the file, or null.", CellsForms.Stored, static found => found.Cell.Value));
        cell.Add(new Row<SheetCell, string>("formula", "The formula without its '=', or empty. A cell that shares another cell's formula reads empty.", ValueKinds.Text, static found => Formula(found.Cell)));
        cell.Add(new Row<SheetCell, string>("text", "The value as displayed, in its number format.", ValueKinds.Text, static found => found.Cell.DisplayStringValue) { Searchable = true });
        cell.Add(new Row<SheetCell, CellValueType>("type", "The engine's cell type. A formula's is IsUnknown.", ValueKinds.Enum<CellValueType>(), static found => found.Cell.Type));

        DocumentTable<Workbook> table = new(workbook);
        table.Place(workbook, sheet, new Locator<Workbook, Sheet>(
            "sheet",
            [ValueKinds.Key("name", ".+")],
            static (_, found) => [found.Worksheet.Name],
            static (book, key) => Sheets(book).Where(found => found.Worksheet.Name == key[0]))
        {
            List = Sheets,
        });
        table.Place(sheet, cell, new Locator<Sheet, SheetCell>(
            "cell",
            [CellsForms.CellKey],
            static (_, found) => [found.Reference.ToString()],
            static (parent, key) => [At(parent.Worksheet, A1.Parse(key[0]))]));
        table.Place(sheet, range, new Locator<Sheet, SheetRange>(
            "range",
            [CellsForms.RangeKey],
            static (_, found) => [found.Area.ToString()],
            static (parent, key) => [new SheetRange(parent.Worksheet, Area.Parse(key[0]))]));
        table.Place(range, cell, new Locator<SheetRange, SheetCell>(
            "cell",
            [CellsForms.CellKey],
            static (_, found) => [found.Reference.ToString()],
            static (parent, key) => A1.Parse(key[0]) is var reference && parent.Area.Contains(reference) ? [At(parent.Worksheet, reference)] : [])
        {
            List = static parent => parent.Area.Cells().Select(reference => At(parent.Worksheet, reference)),
        });
        return table;
    }

    private static IEnumerable<Sheet> Sheets(Workbook book) => book.Worksheets.Select(static (worksheet, index) => new Sheet(worksheet, index));

    // Reading a cell through the indexer does not create it in the workbook.
    private static SheetCell At(Worksheet worksheet, A1 reference) => new(worksheet.Cells[reference.Row, reference.Column], reference);

    /// <remarks>The engine writes a formula with a leading '='.</remarks>
    private static string Formula(Cell cell) => cell.Formula.Length == 0 ? "" : cell.Formula[1..];
}

using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>Cells and the ranges that list them, and each cell's style.</summary>
internal static class CellKinds
{
    public static void Place(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<SheetRange> range = new("range", "A rectangle of cells, reached by its address only. Read and search list its cells row by row.");
        range.Add(new Row<SheetRange, int>("rows", "The number of rows.", ValueKinds.Integer, static found => found.Area.Rows));
        range.Add(new Row<SheetRange, int>("columns", "The number of columns.", ValueKinds.Integer, static found => found.Area.Columns));

        ObjectKind<SheetCell> cell = new("cell", "A cell, reached by its reference, or listed in a range. Formulas are stored, never calculated.");
        cell.Add(new Row<SheetCell, object?>("value", "What the file stores: text, a number, a boolean, or null for an empty cell. A date-time is ISO 8601 text; an error is its text. A formula's value is the one last calculated by the program that saved the file, or null. Text set is kept as text, never read as a number or a formula; setting a value removes the cell's formula.", CellsForms.Stored, static found => found.Cell.Value)
        {
            Set = static (found, value) => found.Cell.Value = value,
        });
        cell.Add(new Row<SheetCell, string>("formula", "The formula without its '=', or empty. A cell that shares another cell's formula reads empty. A formula set is not calculated: the cell keeps the value it had as the formula's result, and a cell without one shows empty. A sheet named here is not renamed with the sheet: rename first.", CellsForms.Formula, static found => Formula(found.Cell))
        {
            Set = static (found, formula) => found.Cell.Formula = formula,
        });
        cell.Add(new Row<SheetCell, string>("text", "The value as displayed, in its number format.", ValueKinds.Text, static found => found.Cell.DisplayStringValue) { Searchable = true });
        cell.Add(new Row<SheetCell, CellValueType>("type", "The engine's cell type. A formula's is IsUnknown.", ValueKinds.Enum<CellValueType>(), static found => found.Cell.Type));

        table.Place(sheet, cell, new Locator<Sheet, SheetCell>(
            "cell",
            [CellsForms.CellKey],
            static (_, found) => [found.Reference.ToString()],
            static (parent, key) => [At(parent.Worksheet, A1.Parse(key[0]))]));
        table.Place(sheet, range, new Locator<Sheet, SheetRange>(
            "range",
            [CellsForms.RangeKey],
            static (_, found) => [found.Area.ToString()],
            static (parent, key) => [new SheetRange(parent.Worksheet, Area.ParseRange(key[0]))]));
        table.Place(range, cell, new Locator<SheetRange, SheetCell>(
            "cell",
            [CellsForms.CellKey],
            static (_, found) => [found.Reference.ToString()],
            static (parent, key) => A1.Parse(key[0]) is var reference && parent.Area.Contains(reference) ? [At(parent.Worksheet, reference)] : [])
        {
            List = static parent => parent.Area.Cells().Select(reference => At(parent.Worksheet, reference)),
        });

        ObjectKind<SheetCell> style = new("style", "A cell's formatting. Read it at a cell's address followed by /style; apply_style sets it on a range.");
        foreach (StyleMember member in CellStyles.Members)
        {
            member.AddTo(style);
        }

        table.Place(cell, style, CellsTable.Single<SheetCell, SheetCell>("style", static found => found));
    }

    private static SheetCell At(Worksheet worksheet, A1 reference) => new(worksheet, reference);

    /// <remarks>The engine writes a formula with a leading '='.</remarks>
    private static string Formula(Cell cell) => cell.Formula.Length == 0 ? "" : cell.Formula[1..];
}

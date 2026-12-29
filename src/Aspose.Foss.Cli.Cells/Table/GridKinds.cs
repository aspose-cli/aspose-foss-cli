using System.Globalization;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;
using EngineRow = Aspose.Cells_FOSS.Row;

namespace Aspose.Foss.Cli.Cells;

/// <summary>A row of a sheet with its number from 1, which the engine's row does not give back.</summary>
internal sealed record SheetRow(EngineRow Row, int Number);

/// <summary>A column of a sheet with its index from 0, which the engine's column does not give back.</summary>
internal sealed record SheetColumn(Column Column, int Index);

/// <summary>Rows, columns and merged areas: the shape of a sheet's grid.</summary>
internal static class GridKinds
{
    public static void Place(DocumentTable<Workbook> table, ObjectKind<Sheet> sheet)
    {
        ObjectKind<SheetRow> row = new("row", "A row of a sheet, reached by its number only.");
        row.Add(new Row<SheetRow, double?>("height", "The height in points, above 0 to 409.5; null for the default height.", CellsForms.RowHeight, static found => found.Row.Height) { Set = static (found, value) => found.Row.Height = value });
        row.Add(new Row<SheetRow, bool>("isHidden", "Whether the row is hidden.", ValueKinds.Boolean, static found => found.Row.IsHidden) { Set = static (found, value) => found.Row.IsHidden = value });
        table.Place(sheet, row, new Locator<Sheet, SheetRow>(
            "row",
            [CellsForms.RowKey],
            static (_, found) => [found.Number.ToString(CultureInfo.InvariantCulture)],
            static (parent, key) => [RowAt(parent, A1.RowNumber(key[0]))]));

        ObjectKind<SheetColumn> column = new("column", "A column of a sheet, reached by its letters only.");
        column.Add(new Row<SheetColumn, double?>("width", "The width in characters of the default font, above 0 to 255; null for the default width.", CellsForms.ColumnWidth, static found => found.Column.Width) { Set = static (found, value) => found.Column.Width = value });
        column.Add(new Row<SheetColumn, bool>("isHidden", "Whether the column is hidden.", ValueKinds.Boolean, static found => found.Column.IsHidden) { Set = static (found, value) => found.Column.IsHidden = value });
        table.Place(sheet, column, new Locator<Sheet, SheetColumn>(
            "column",
            [CellsForms.ColumnKey],
            static (_, found) => [A1.ColumnLetters(found.Index)],
            static (parent, key) => [ColumnAt(parent, A1.ColumnNumber(key[0]) - 1)]));

        ObjectKind<Area> merge = new("merge", "A merged area of a sheet, named by its area, such as A1:C1. The engine cannot unmerge one.");
        merge.Add(new Row<Area, int>("rows", "The number of rows.", ValueKinds.Integer, static found => found.Rows));
        merge.Add(new Row<Area, int>("columns", "The number of columns.", ValueKinds.Integer, static found => found.Columns));
        table.Place(sheet, merge, new Locator<Sheet, Area>(
            "merge",
            [CellsForms.AreaKey],
            static (_, found) => [found.ToString()],
            static (parent, key) =>
            {
                Area target = Area.Parse(key[0]);
                return Merged(parent).Where(found => found == target);
            })
        {
            List = Merged,
        },
        new Adder<Sheet, Area>(
            "merge",
            "Merges an area of cells into one; the top left cell's value shows.",
            [Argument.Value("area", "The area of at least two cells, such as A1:C1.", MergeArea)],
            static (parent, args) =>
            {
                Area area = args.Get<Area>("area");
                parent.Worksheet.Cells.Merge(area.First.Row, area.First.Column, area.Rows, area.Columns);
                return area;
            }));
    }

    // Excel repairs a workbook holding a single-cell mergeCell element.
    private static readonly ValueKind<Area> MergeArea = new(
        CellsForms.AreaForm.Schema,
        static written => CellsForms.AreaForm.Decode(written) is var area && area.Count >= 2
            ? area
            : throw new FormatException($"{area} is a single cell; a merge needs at least two cells"),
        CellsForms.AreaForm.Encode);

    private static SheetRow RowAt(Sheet sheet, int number) => new(sheet.Worksheet.Cells.Rows[number - 1], number);

    private static SheetColumn ColumnAt(Sheet sheet, int index) => new(sheet.Worksheet.Cells.Columns[index], index);

    private static IEnumerable<Area> Merged(Sheet sheet) => sheet.Worksheet.Cells.MergedCells.Select(CellsTable.AreaOf);
}

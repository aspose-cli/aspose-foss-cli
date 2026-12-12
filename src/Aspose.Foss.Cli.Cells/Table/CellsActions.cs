using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The actions that write many cells in one operation.</summary>
internal static class CellsActions
{
    public static void Declare(DocumentTable<Workbook> table)
    {
        table.Action(WriteValues());
        table.Action(ApplyStyle());
    }

    private static TableAction<Workbook> WriteValues() => new(
        "write_values",
        "Writes a block of values from a cell down and right: one array per row, every row from the cell's column; null skips a cell. Returns how many cells were written.",
        [
            Argument.Address("cell", "The block's top left cell.", "cell"),
            Argument.Value("values", "The rows of values: text (kept as text), numbers, booleans or null; 1 to 10000 elements, nulls included.", CellsForms.Values),
        ],
        static (_, args) =>
        {
            SheetCell corner = args.Get<SheetCell>("cell");
            object?[][] rows = args.Get<object?[][]>("values");
            CheckEdges(corner.Reference, rows);
            Worksheet sheet = corner.Worksheet;
            int written = 0;
            for (int row = 0; row < rows.Length; row++)
            {
                for (int column = 0; column < rows[row].Length; column++)
                {
                    if (rows[row][column] is { } value)
                    {
                        sheet.Cells[corner.Reference.Row + row, corner.Reference.Column + column].Value = value;
                        written++;
                    }
                }
            }

            return new Effect(Returned: JsonValue.Create(written));
        });

    private static TableAction<Workbook> ApplyStyle() => new(
        "apply_style",
        "Sets the given rows of the style kind on every cell of a range; the cells keep their other formatting.",
        [
            Argument.Address("range", "The range.", "range"),
            Argument.Value("style", "The rows of the style kind to set, by name, at least one.", CellStyles.Settings),
        ],
        static (_, args) =>
        {
            SheetRange range = args.Get<SheetRange>("range");
            (StyleMember Member, object? Value)[] settings = [.. args.Get<IReadOnlyList<KeyValuePair<string, object?>>>("style")
                .Select(static setting => (CellStyles.Members.First(member => member.Name == setting.Key), setting.Value))];
            foreach (A1 reference in range.Area.Cells())
            {
                Cell cell = range.Worksheet.Cells[reference.Row, reference.Column];
                Style style = cell.GetStyle();
                foreach ((StyleMember member, object? value) in settings)
                {
                    member.Set(style, value);
                }

                cell.SetStyle(style);
            }

            return new Effect();
        });

    /// <summary>The engine's indexer takes any cell past the grid's edge, and the file would then be broken.</summary>
    private static void CheckEdges(A1 corner, object?[][] rows)
    {
        int lastRow = corner.Row + rows.Length;
        int lastColumn = corner.Column + rows.Max(static row => row.Length);
        if (lastRow > A1.Rows || lastColumn > A1.Columns)
        {
            throw new CliError(ErrorCode.OPS_INVALID, $"values from {corner} reach past the sheet, whose rows run 1 to {A1.Rows} and columns A to XFD");
        }
    }
}

using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A row of a table by its position: the engine makes new row objects on every read.</summary>
/// <param name="Version">Where the table's changes of position stood when the handle was made.</param>
/// The version takes no part in equality: a handle names the same object as one taken later at the same position.
internal sealed record TableRow(ITable Table, int Index, int Version)
{
    public IRow Engine => Table.Rows[Index];

    public bool Equals(TableRow? other) => other is not null && ReferenceEquals(Table, other.Table) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Table, Index);
}

/// <summary>A column of a table by its position, for the same reason.</summary>
internal sealed record TableColumn(ITable Table, int Index, int Version)
{
    public IColumn Engine => Table.Columns[Index];

    public bool Equals(TableColumn? other) => other is not null && ReferenceEquals(Table, other.Table) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Table, Index);
}

/// <summary>A cell of a table by its first row and column, for the same reason.</summary>
internal sealed record TableCell(ITable Table, int Row, int Column, int Version)
{
    public ICell Engine => Table.Rows[Row][Column];

    public bool Equals(TableCell? other) => other is not null && ReferenceEquals(Table, other.Table) && Row == other.Row && Column == other.Column;

    public override int GetHashCode() => HashCode.Combine(Table, Row, Column);
}

/// <summary>The rows, columns and cells of a table shape. Positions count from 1; a merged cell is named by its first row and column.</summary>
internal static class TableKinds
{
    private const string RowAxis = "row";

    private const string ColumnAxis = "column";

    public static ObjectKind<TableRow> Row()
    {
        ObjectKind<TableRow> kind = new("row", "A row of a table.");
        kind.Add(new Row<TableRow, double>("height", "The row's height in points.", ValueKinds.Number, r => SlidesValues.Points(r.Engine.MinimalHeight))
        {
            Set = (r, v) => r.Engine.MinimalHeight = (float)v,
        });
        return kind;
    }

    public static ObjectKind<TableColumn> Column()
    {
        ObjectKind<TableColumn> kind = new("column", "A column of a table.");
        kind.Add(new Row<TableColumn, double>("width", "The column's width in points.", ValueKinds.Number, c => SlidesValues.Points(c.Engine.Width))
        {
            Set = (c, v) => c.Engine.Width = (float)v,
        });
        return kind;
    }

    public static ObjectKind<TableCell> Cell()
    {
        ObjectKind<TableCell> kind = new("cell", "A cell of a table; a merged cell once, at its first row and column.");
        kind.Add(new Row<TableCell, string>("text", "The text, one paragraph per line.", ValueKinds.Text, c => c.Engine.TextFrame!.Text)
        {
            When = c => c.Engine.TextFrame is not null,
            Set = (c, v) =>
            {
                c.Engine.TextFrame!.Text = v;
                TextKinds.Replaced(TextHolder(c));
            },
            Searchable = true,
        });
        kind.Add(new Row<TableCell, int>("rowSpan", "How many rows the cell covers.", ValueKinds.Integer, c => c.Engine.RowSpan));
        kind.Add(new Row<TableCell, int>("columnSpan", "How many columns the cell covers.", ValueKinds.Integer, c => c.Engine.ColSpan));
        SlidesValues.AddFill<TableCell, TableCell>(kind, c => c.Engine.CellFormat.FillFormat);
        SlidesValues.AddLine<TableCell, TableCell>(kind, "border.left", c => c.Engine.CellFormat.BorderLeft);
        SlidesValues.AddLine<TableCell, TableCell>(kind, "border.top", c => c.Engine.CellFormat.BorderTop);
        SlidesValues.AddLine<TableCell, TableCell>(kind, "border.right", c => c.Engine.CellFormat.BorderRight);
        SlidesValues.AddLine<TableCell, TableCell>(kind, "border.bottom", c => c.Engine.CellFormat.BorderBottom);
        return kind;
    }

    public static Locator<IShape, TableRow> Rows() => new(
        "row",
        [SlidesValues.Ordinal],
        (shape, row) => [Key(row.Table, row.Version, RowAxis, row.Index, "row")],
        (shape, key) => SlidesValues.At(RowsOf(shape), key[0]))
    {
        List = RowsOf,
        Delete = (shape, row) => Remove(row.Table, RowAxis, row.Index, () => row.Table.Rows.RemoveAt(row.Index, false)),
    };

    public static Locator<IShape, TableColumn> Columns() => new(
        "column",
        [SlidesValues.Ordinal],
        (shape, column) => [Key(column.Table, column.Version, ColumnAxis, column.Index, "column")],
        (shape, key) => SlidesValues.At(ColumnsOf(shape), key[0]))
    {
        List = ColumnsOf,
        Delete = (shape, column) => Remove(column.Table, ColumnAxis, column.Index, () => column.Table.Columns.RemoveAt(column.Index, false)),
    };

    public static Locator<IShape, TableCell> Cells() => new(
        "cell",
        [SlidesValues.OrdinalNamed("row"), SlidesValues.OrdinalNamed("column")],
        (shape, cell) => [Key(cell.Table, cell.Version, RowAxis, cell.Row, "cell"), Key(cell.Table, cell.Version, ColumnAxis, cell.Column, "cell")],
        (shape, key) => CellsOf(shape).Where(cell => cell.Row == SlidesValues.Index(key[0]) && cell.Column == SlidesValues.Index(key[1])))
    {
        List = CellsOf,
    };

    // A clone of the last row keeps its height and format; the text of the copy is emptied. It is appended, so no position moves.
    public static Adder<IShape, TableRow> AddRow() => new(
        "row",
        "Adds a row at the end, shaped like the last row, with empty cells.",
        [],
        (shape, args) =>
        {
            var table = (ITable)shape;
            IRow last = table.Rows[table.Rows.Count - 1];
            RefuseMerged(last.AsIEnumerable, "row");
            Empty(table.Rows.AddClone(last, false)[0].AsIEnumerable);
            return new TableRow(table, table.Rows.Count - 1, Positions.Of(table).Version);
        })
    {
        When = shape => shape is ITable,
    };

    public static Adder<IShape, TableColumn> AddColumn() => new(
        "column",
        "Adds a column at the end, shaped like the last column, with empty cells.",
        [],
        (shape, args) =>
        {
            var table = (ITable)shape;
            IColumn last = table.Columns[table.Columns.Count - 1];
            RefuseMerged(last.AsIEnumerable, "column");
            Empty(table.Columns.AddClone(last, false)[0].AsIEnumerable);
            return new TableColumn(table, table.Columns.Count - 1, Positions.Of(table).Version);
        })
    {
        When = shape => shape is ITable,
    };

    public static TableAction<Presentation> MergeCells() => new(
        "merge_cells",
        "Merges the rectangle of cells two corner cells span into one; its text is the first cell's.",
        [
            Argument.Address("from", "One corner cell.", "cell"),
            Argument.Address("to", "The opposite corner cell, in the same table.", "cell"),
        ],
        (presentation, args) =>
        {
            TableCell from = args.Get<TableCell>("from");
            TableCell to = args.Get<TableCell>("to");
            if (!ReferenceEquals(from.Table, to.Table))
            {
                throw new CliError(ErrorCode.OPS_INVALID, "from and to are cells of two different tables; a merge takes two corners of one table");
            }

            string table = TableAddress(presentation, from.Table);
            (int top, int bottom) = (Math.Min(from.Row, to.Row), Math.Max(from.Row, to.Row));
            (int left, int right) = (Math.Min(from.Column, to.Column), Math.Max(from.Column, to.Column));
            // The engine marks the rectangle's cells but leaves the spans of a merge already there, so the two would overlap.
            if (Merges(from.Table).Any(merge => merge.FirstRowIndex <= bottom && top < merge.FirstRowIndex + merge.RowSpan
                && merge.FirstColumnIndex <= right && left < merge.FirstColumnIndex + merge.ColSpan))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    "the rectangle holds or touches a merged cell, and the engine would merge it without undoing that merge, leaving cells that are both covered and listed");
            }

            // Every cell of the rectangle but the first stops being one a caller can name.
            string[] covered =
            [
                .. Enumerable.Range(top, bottom - top + 1)
                    .SelectMany(row => Enumerable.Range(left, right - left + 1).Select(column => (row, column)))
                    .Where(cell => cell != (top, left))
                    .Select(cell => CellAddress(table, cell.row, cell.column)),
            ];
            from.Table.MergeCells(from.Engine, to.Engine, false);
            return new Effect(At: CellAddress(table, top, left)) { Deleted = covered };
        });

    private static string Key(ITable table, int version, string axis, int index, string step)
    {
        Positions.Of(table).Check(version, axis, index, step);
        return SlidesValues.Key(index);
    }

    // The engine removes a row or column without shortening the spans of merged cells across it, which would leave a span past the table.
    private static void Remove(ITable table, string axis, int index, Action remove)
    {
        if (Merges(table).Any(merge => axis == RowAxis
            ? merge.RowSpan > 1 && merge.FirstRowIndex <= index && index < merge.FirstRowIndex + merge.RowSpan
            : merge.ColSpan > 1 && merge.FirstColumnIndex <= index && index < merge.FirstColumnIndex + merge.ColSpan))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"{axis} {SlidesValues.Key(index)} crosses a merged cell, and the engine would delete it without shortening the merge, leaving it past the table's edge");
        }

        remove();
        Positions.Of(table).Changed(axis, index, $"deletes a {axis} at or ahead of");
    }

    /// <summary>Where the paragraphs of a cell's text are counted: on its table, for its place.</summary>
    public static TextHolder TextHolder(TableCell cell) => new(cell.Table, $"text {cell.Row} {cell.Column}");

    // The engine copies the last row or column with its merge marks, so the copy would continue the merge instead of holding empty cells.
    private static void RefuseMerged(IEnumerable<ICell> last, string axis)
    {
        if (last.Any(static cell => cell.IsMergedCell))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the last {axis} holds a merged cell, and the engine would copy its merge into the new {axis} instead of empty cells");
        }
    }

    private static IEnumerable<ICell> Merges(ITable table) =>
        table.Rows.AsIEnumerable.SelectMany(static row => row.AsIEnumerable).Where(static cell => cell.RowSpan > 1 || cell.ColSpan > 1);

    private static void Empty(IEnumerable<ICell> cells)
    {
        foreach (ICell cell in cells)
        {
            cell.TextFrame!.Text = "";
        }
    }

    private static string TableAddress(Presentation presentation, ITable table) =>
        $"slide/{SlidesValues.Key(presentation.Slides.IndexOf((ISlide)table.AsISlideComponent.Slide!))}/shape/{table.UniqueId.ToString(CultureInfo.InvariantCulture)}";

    private static string CellAddress(string table, int row, int column) => $"{table}/cell/{SlidesValues.Key(row)}/{SlidesValues.Key(column)}";

    private static List<TableRow> RowsOf(IShape shape) => shape is ITable table
        ? [.. Enumerable.Range(0, table.Rows.Count).Select(index => new TableRow(table, index, Positions.Of(table).Version))]
        : [];

    private static List<TableColumn> ColumnsOf(IShape shape) => shape is ITable table
        ? [.. Enumerable.Range(0, table.Columns.Count).Select(index => new TableColumn(table, index, Positions.Of(table).Version))]
        : [];

    // A cell another one spans is no object of its own to a caller.
    private static IEnumerable<TableCell> CellsOf(IShape shape) => shape is ITable table
        ? table.Rows.AsIEnumerable.SelectMany(static row => row.AsIEnumerable)
            .Where(static cell => !cell.IsMergedCell || cell.RowSpan > 1 || cell.ColSpan > 1)
            .Select(cell => new TableCell(table, cell.FirstRowIndex, cell.FirstColumnIndex, Positions.Of(table).Version))
        : [];
}

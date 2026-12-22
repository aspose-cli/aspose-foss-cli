using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A row of a table by its position: the engine makes new row objects on every read.</summary>
/// <param name="Version">Where the table's changes of position stood when the handle was made.</param>
/// The version and cached engine wrapper take no part in equality: a handle names the same object as one taken later at the same position.
internal sealed record TableRow(ITable Table, int Index, int Version)
{
    private readonly IRow? cached;

    public TableRow(ITable table, int index, int version, IRow cached) : this(table, index, version) => this.cached = cached;

    public IRow Engine => cached is not null && Positions.Of(Table).Version == Version ? cached : Table.Rows[Index];

    public bool Equals(TableRow? other) => other is not null && ReferenceEquals(Table, other.Table) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Table, Index);
}

/// <summary>A column of a table by its position, for the same reason.</summary>
internal sealed record TableColumn(ITable Table, int Index, int Version)
{
    private readonly IColumn? cached;

    public TableColumn(ITable table, int index, int version, IColumn cached) : this(table, index, version) => this.cached = cached;

    public IColumn Engine => cached is not null && Positions.Of(Table).Version == Version ? cached : Table.Columns[Index];

    public bool Equals(TableColumn? other) => other is not null && ReferenceEquals(Table, other.Table) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Table, Index);
}

/// <summary>A cell of a table by its first row and column, for the same reason.</summary>
internal sealed record TableCell(ITable Table, int Row, int Column, int Version)
{
    private readonly ICell? cached;
    private int cachedVersion = Version;

    public TableCell(ITable table, int row, int column, int version, ICell cached) : this(table, row, column, version) => this.cached = cached;

    public ICell Engine => cached is not null && Positions.Of(Table).Version == cachedVersion ? cached : Table.Rows[Row][Column];

    // Replacing a cell's text mutates <a:txBody> in place and only appends a paragraph change to Positions.Of(Table),
    // so the cached <a:tc> wrapper remains valid unless another position change already invalidated it.
    public void KeepCachedAfterTextReplace()
    {
        if (cached is not null && Positions.Of(Table).Version == cachedVersion + 1)
        {
            cachedVersion++;
        }
    }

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
                c.KeepCachedAfterTextReplace();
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

    public static Locator<IShape, TableRow> Rows() => Locators.ByPosition<IShape, TableRow>("row", RowsOf, (shape, row) => Current(row.Table, row.Version, RowAxis, row.Index, "row")) with
    {
        Find = FindRow,
        Delete = (shape, row) => Remove(row.Table, RowAxis, row.Index, () => row.Table.Rows.RemoveAt(row.Index, false)),
    };

    public static Locator<IShape, TableColumn> Columns() => Locators.ByPosition<IShape, TableColumn>("column", ColumnsOf, (shape, column) => Current(column.Table, column.Version, ColumnAxis, column.Index, "column")) with
    {
        Find = FindColumn,
        Delete = (shape, column) => Remove(column.Table, ColumnAxis, column.Index, () => column.Table.Columns.RemoveAt(column.Index, false)),
    };

    public static Locator<IShape, TableCell> Cells() => new(
        "cell",
        [Locators.OrdinalKey("row"), Locators.OrdinalKey("column")],
        (shape, cell) => [Locators.Ordinal(Current(cell.Table, cell.Version, RowAxis, cell.Row, "cell")), Locators.Ordinal(Current(cell.Table, cell.Version, ColumnAxis, cell.Column, "cell"))],
        FindCell)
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
            IRowCollection rows = table.Rows;
            IRow last = rows[rows.Count - 1];
            RefuseMerged(last.AsIEnumerable, "row");
            IRow added = rows.AddClone(last, false)[0];
            Empty(added.AsIEnumerable);
            return new TableRow(table, rows.Count - 1, Positions.Of(table).Version, added);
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
            IColumnCollection columns = table.Columns;
            IColumn last = columns[columns.Count - 1];
            RefuseMerged(last.AsIEnumerable, "column");
            IColumn added = columns.AddClone(last, false)[0];
            Empty(added.AsIEnumerable);
            return new TableColumn(table, columns.Count - 1, Positions.Of(table).Version, added);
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

    private static int Current(ITable table, int version, string axis, int index, string step)
    {
        Positions.Of(table).Check(version, axis, index, step);
        return index;
    }

    // The engine removes a row or column without shortening the spans of merged cells across it, which would leave a span past the table.
    private static void Remove(ITable table, string axis, int index, Action remove)
    {
        if (Merges(table).Any(merge => axis == RowAxis
            ? merge.RowSpan > 1 && merge.FirstRowIndex <= index && index < merge.FirstRowIndex + merge.RowSpan
            : merge.ColSpan > 1 && merge.FirstColumnIndex <= index && index < merge.FirstColumnIndex + merge.ColSpan))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"{axis} {Locators.Ordinal(index)} crosses a merged cell, and the engine would delete it without shortening the merge, leaving it past the table's edge");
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
        $"slide/{Locators.Ordinal(presentation.Slides.IndexOf((ISlide)table.AsISlideComponent.Slide!))}/shape/{table.UniqueId.ToString(CultureInfo.InvariantCulture)}";

    private static string CellAddress(string table, int row, int column) => $"{table}/cell/{Locators.Ordinal(row)}/{Locators.Ordinal(column)}";

    private static List<TableRow> RowsOf(IShape shape)
    {
        if (shape is not ITable table)
        {
            return [];
        }

        int version = Positions.Of(table).Version;
        IRowCollection rows = table.Rows;
        var list = new List<TableRow>(rows.Count);
        for (int index = 0; index < rows.Count; index++)
        {
            list.Add(new TableRow(table, index, version, rows[index]));
        }

        return list;
    }

    private static IEnumerable<TableRow> FindRow(IShape shape, string[] key)
    {
        if (shape is not ITable table || Locators.Index(key[0]) is not int index)
        {
            return [];
        }

        IRowCollection rows = table.Rows;
        return (uint)index < (uint)rows.Count ? [new TableRow(table, index, Positions.Of(table).Version, rows[index])] : [];
    }

    private static List<TableColumn> ColumnsOf(IShape shape)
    {
        if (shape is not ITable table)
        {
            return [];
        }

        int version = Positions.Of(table).Version;
        IColumnCollection columns = table.Columns;
        var list = new List<TableColumn>(columns.Count);
        for (int index = 0; index < columns.Count; index++)
        {
            list.Add(new TableColumn(table, index, version, columns[index]));
        }

        return list;
    }

    private static IEnumerable<TableColumn> FindColumn(IShape shape, string[] key)
    {
        if (shape is not ITable table || Locators.Index(key[0]) is not int index)
        {
            return [];
        }

        IColumnCollection columns = table.Columns;
        return (uint)index < (uint)columns.Count ? [new TableColumn(table, index, Positions.Of(table).Version, columns[index])] : [];
    }

    // A cell another one spans is no object of its own to a caller.
    private static IEnumerable<TableCell> CellsOf(IShape shape)
    {
        if (shape is not ITable table)
        {
            yield break;
        }

        int version = Positions.Of(table).Version;
        foreach (IRow row in table.Rows.AsIEnumerable)
        {
            foreach (ICell cell in row.AsIEnumerable)
            {
                if (IsNamedCell(cell))
                {
                    yield return new TableCell(table, cell.FirstRowIndex, cell.FirstColumnIndex, version, cell);
                }
            }
        }
    }

    private static IEnumerable<TableCell> FindCell(IShape shape, string[] key)
    {
        if (shape is not ITable table || Locators.Index(key[0]) is not int row || Locators.Index(key[1]) is not int column)
        {
            return [];
        }

        IRowCollection rows = table.Rows;
        if ((uint)row >= (uint)rows.Count)
        {
            return [];
        }

        IRow target = rows[row];
        if ((uint)column >= (uint)target.Count)
        {
            return [];
        }

        ICell cell = target[column];
        return IsNamedCell(cell) ? [new TableCell(table, row, column, Positions.Of(table).Version, cell)] : [];
    }

    private static bool IsNamedCell(ICell cell) => !cell.IsMergedCell || cell.RowSpan > 1 || cell.ColSpan > 1;
}

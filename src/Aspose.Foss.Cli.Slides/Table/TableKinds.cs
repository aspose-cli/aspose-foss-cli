using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A row of a table by its position: the engine makes new row objects on every read.</summary>
internal sealed record TableRow(ITable Table, int Index)
{
    public IRow Engine => Table.Rows[Index];
}

/// <summary>A column of a table by its position, for the same reason.</summary>
internal sealed record TableColumn(ITable Table, int Index)
{
    public IColumn Engine => Table.Columns[Index];
}

/// <summary>The rows, columns and cells of a table shape. Positions count from 1; a merged cell is named by its first row and column.</summary>
internal static class TableKinds
{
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

    public static ObjectKind<ICell> Cell()
    {
        ObjectKind<ICell> kind = new("cell", "A cell of a table; a merged cell once, at its first row and column.");
        kind.Add(new Row<ICell, string>("text", "The text, one paragraph per line.", ValueKinds.Text, c => c.TextFrame!.Text)
        {
            When = c => c.TextFrame is not null,
            Set = (c, v) => c.TextFrame!.Text = v,
            Searchable = true,
        });
        kind.Add(new Row<ICell, int>("rowSpan", "How many rows the cell covers.", ValueKinds.Integer, c => c.RowSpan));
        kind.Add(new Row<ICell, int>("columnSpan", "How many columns the cell covers.", ValueKinds.Integer, c => c.ColSpan));
        SlidesValues.AddFill<ICell, ICell>(kind, c => c.CellFormat.FillFormat);
        SlidesValues.AddLine<ICell, ICell>(kind, "border.left", c => c.CellFormat.BorderLeft);
        SlidesValues.AddLine<ICell, ICell>(kind, "border.top", c => c.CellFormat.BorderTop);
        SlidesValues.AddLine<ICell, ICell>(kind, "border.right", c => c.CellFormat.BorderRight);
        SlidesValues.AddLine<ICell, ICell>(kind, "border.bottom", c => c.CellFormat.BorderBottom);
        return kind;
    }

    public static Locator<IShape, TableRow> Rows() => new(
        "row",
        [SlidesValues.Ordinal],
        (shape, row) => [SlidesValues.Key(row.Index)],
        (shape, key) => SlidesValues.At(RowsOf(shape), key[0]))
    {
        List = RowsOf,
        Delete = (shape, row) => row.Table.Rows.RemoveAt(row.Index, false),
    };

    public static Locator<IShape, TableColumn> Columns() => new(
        "column",
        [SlidesValues.Ordinal],
        (shape, column) => [SlidesValues.Key(column.Index)],
        (shape, key) => SlidesValues.At(ColumnsOf(shape), key[0]))
    {
        List = ColumnsOf,
        Delete = (shape, column) => column.Table.Columns.RemoveAt(column.Index, false),
    };

    public static Locator<IShape, ICell> Cells() => new(
        "cell",
        [SlidesValues.OrdinalNamed("row"), SlidesValues.OrdinalNamed("column")],
        (shape, cell) => [SlidesValues.Key(cell.FirstRowIndex), SlidesValues.Key(cell.FirstColumnIndex)],
        (shape, key) => CellsOf(shape).Where(cell => cell.FirstRowIndex == SlidesValues.Index(key[0]) && cell.FirstColumnIndex == SlidesValues.Index(key[1])))
    {
        List = CellsOf,
    };

    // A clone of a neighbouring row keeps its height and format; the text of the copy is emptied.
    public static Adder<IShape, TableRow> AddRow() => new(
        "row",
        "Adds a row at the end, shaped like the last row, with empty cells.",
        [],
        (shape, args) =>
        {
            var table = (ITable)shape;
            IRow added = table.Rows.AddClone(table.Rows[table.Rows.Count - 1], false)[0];
            foreach (ICell cell in added.AsIEnumerable)
            {
                cell.TextFrame!.Text = "";
            }

            return new TableRow(table, table.Rows.Count - 1);
        });

    public static Adder<IShape, TableColumn> AddColumn() => new(
        "column",
        "Adds a column at the end, shaped like the last column, with empty cells.",
        [],
        (shape, args) =>
        {
            var table = (ITable)shape;
            IColumn added = table.Columns.AddClone(table.Columns[table.Columns.Count - 1], false)[0];
            foreach (ICell cell in added.AsIEnumerable)
            {
                cell.TextFrame!.Text = "";
            }

            return new TableColumn(table, table.Columns.Count - 1);
        });

    public static TableAction<Presentation> MergeCells() => new(
        "merge_cells",
        "Merges the rectangle of cells two corner cells span into one; its text is the first cell's.",
        [
            Argument.Address("from", "One corner cell.", "cell"),
            Argument.Address("to", "The opposite corner cell, in the same table.", "cell"),
        ],
        (presentation, args) =>
        {
            ICell from = args.Get<ICell>("from");
            ICell merged = from.Table.MergeCells(from, args.Get<ICell>("to"), false);
            return new Effect(At: $"{ShapeAddress(presentation, from)}/cell/{SlidesValues.Key(merged.FirstRowIndex)}/{SlidesValues.Key(merged.FirstColumnIndex)}");
        });

    private static string ShapeAddress(Presentation presentation, ICell cell) =>
        $"slide/{SlidesValues.Key(presentation.Slides.IndexOf((ISlide)cell.Slide!))}/shape/{((IShape)cell.Table).UniqueId}";

    private static List<TableRow> RowsOf(IShape shape) =>
        shape is ITable table ? [.. Enumerable.Range(0, table.Rows.Count).Select(index => new TableRow(table, index))] : [];

    private static List<TableColumn> ColumnsOf(IShape shape) =>
        shape is ITable table ? [.. Enumerable.Range(0, table.Columns.Count).Select(index => new TableColumn(table, index))] : [];

    // A cell another one spans is no object of its own to a caller.
    private static IEnumerable<ICell> CellsOf(IShape shape) => shape is ITable table
        ? table.Rows.AsIEnumerable.SelectMany(static row => row.AsIEnumerable).Where(static cell => !cell.IsMergedCell || cell.RowSpan > 1 || cell.ColSpan > 1)
        : [];
}

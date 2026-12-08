using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>A worksheet with its position, which the engine does not give from the worksheet.</summary>
internal sealed record Sheet(Worksheet Worksheet, int Index, Workbook Book);

/// <summary>A cell with its reference, which the engine's cell does not give back.</summary>
internal sealed record SheetCell(Worksheet Worksheet, A1 Reference)
{
    // Reading a cell through the indexer does not create it in the workbook.
    public Cell Cell => Worksheet.Cells[Reference.Row, Reference.Column];
}

/// <summary>A rectangle of cells the caller names; the engine has no range type.</summary>
internal sealed record SheetRange(Worksheet Worksheet, Area Area);

/// <summary>
/// An object of an engine collection with its position from 1. The engine hands out a new wrapper on
/// every access, so the position is what names the object; adds append, so it does not change in a batch.
/// </summary>
internal sealed record Numbered<T>(T Item, int Ordinal);

/// <summary>
/// The Cells table. The engine has no enumeration of cells and no used range, so cells, ranges, rows and
/// columns are reached by their reference only. Nothing here opens an existing workbook for writing:
/// every row, add and action is used through <c>create</c>.
/// </summary>
internal static class CellsTable
{
    public static DocumentTable<Workbook> Build()
    {
        DocumentTable<Workbook> table = new(SheetKinds.Workbook());
        ObjectKind<Sheet> sheet = SheetKinds.PlaceSheets(table);
        SheetKinds.PlaceNames(table, sheet);
        CellKinds.Place(table, sheet);
        GridKinds.Place(table, sheet);
        SheetObjects.Place(table, sheet);
        SheetKinds.PlaceSettings(table, sheet);
        CellsActions.Declare(table);
        return table;
    }

    /// <summary>Objects reached by their position from 1 in an engine collection that only grows.</summary>
    public static Locator<P, Numbered<T>> ByOrdinal<P, T>(string segment, Func<P, int> count, Func<P, int, T> at) => new(
        segment,
        [CellsForms.Ordinal],
        static (_, item) => [item.Ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture)],
        (parent, key) => int.TryParse(key[0], out int ordinal) && ordinal <= count(parent) ? [new(at(parent, ordinal - 1), ordinal)] : [])
    {
        List = parent => Enumerable.Range(1, count(parent)).Select(ordinal => new Numbered<T>(at(parent, ordinal - 1), ordinal)),
    };

    /// <summary>
    /// Objects of a sheet named by where they sit. The engine sorts some collections by place when it saves,
    /// so a position would name another object after the save; a place names the same one.
    /// </summary>
    public static Locator<Sheet, T> ByPlace<T>(string segment, Func<Worksheet, IEnumerable<T>> list, Func<T, Area> place) => new(
        segment,
        [CellsForms.PlaceKey],
        (_, item) => [place(item).Place],
        (parent, key) => list(parent.Worksheet).Where(item => place(item) == Area.Parse(key[0])))
    {
        List = parent => list(parent.Worksheet),
    };

    /// <summary>The first of an object's areas in the order the engine writes them: by top row, then left column.</summary>
    public static Area FirstOf(IEnumerable<CellArea> areas) => AreaOf(areas.OrderBy(static area => area.StartRow).ThenBy(static area => area.StartColumn).First());

    /// <summary>The object an add appended at an index the engine returned.</summary>
    public static Numbered<T> Appended<T>(T item, int index) => new(item, index + 1);

    /// <summary>The one object of its kind below a parent, such as a sheet's page setup.</summary>
    public static Locator<P, N> Single<P, N>(string segment, Func<P, N> member) =>
        new(segment, [], static (_, _) => [], (parent, _) => [member(parent)]);

    /// <summary>An area of the engine's four anchor coordinates, written as A1 writes it.</summary>
    public static string Anchor(int upperLeftRow, int upperLeftColumn, int lowerRightRow, int lowerRightColumn) =>
        Area.Of(upperLeftRow, upperLeftColumn, lowerRightRow, lowerRightColumn).ToString();

    public static CellArea CellArea(Area area) => Aspose.Cells_FOSS.CellArea.CreateCellArea(area.First.Row, area.First.Column, area.Last.Row, area.Last.Column);

    public static Area AreaOf(CellArea area) => Area.Of(area.StartRow, area.StartColumn, area.EndRow, area.EndColumn);
}

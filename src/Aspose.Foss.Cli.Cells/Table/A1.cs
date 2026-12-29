using System.Globalization;

namespace Aspose.Foss.Cli.Cells;

/// <summary>A cell reference such as <c>B2</c>, from 0. The engine parses references but does not give one back.</summary>
internal readonly record struct A1(int Row, int Column)
{
    public const int Rows = 1_048_576;

    public const int Columns = 16_384;

    /// <summary>Reads a reference already in the form of letters then digits.</summary>
    /// <exception cref="FormatException">The reference lies outside the grid an xlsx sheet has.</exception>
    public static A1 Parse(string reference)
    {
        int digits = reference.AsSpan().IndexOfAnyInRange('0', '9');
        return new A1(RowNumber(reference[digits..]) - 1, ColumnNumber(reference[..digits]) - 1);
    }

    /// <summary>Reads a row number already in the form of digits, from 1.</summary>
    /// <exception cref="FormatException">The row lies below the last row of a sheet.</exception>
    public static int RowNumber(string digits)
    {
        int row = int.Parse(digits, CultureInfo.InvariantCulture);
        return row <= Rows ? row : throw new FormatException($"row {digits} lies outside a sheet, whose rows run 1 to {Rows}");
    }

    /// <summary>Reads column letters already in upper case, from 1.</summary>
    /// <exception cref="FormatException">The column lies right of XFD, the last column of a sheet.</exception>
    public static int ColumnNumber(string letters)
    {
        int column = letters.Aggregate(0, static (number, letter) => (number * 26) + (letter - 'A' + 1));
        return column <= Columns ? column : throw new FormatException($"column {letters} lies outside a sheet, whose columns run A to XFD");
    }

    public static string ColumnLetters(int column)
    {
        string letters = "";
        for (int number = column + 1; number > 0; number = (number - 1) / 26)
        {
            letters = (char)('A' + ((number - 1) % 26)) + letters;
        }

        return letters;
    }

    public override string ToString() => ColumnLetters(Column) + (Row + 1).ToString(CultureInfo.InvariantCulture);
}

/// <summary>A rectangle of cells such as <c>A1:C3</c>, its top left corner first.</summary>
internal sealed record Area(A1 First, A1 Last)
{
    public const int MaxCells = 10_000;

    public int Rows => Last.Row - First.Row + 1;

    public int Columns => Last.Column - First.Column + 1;

    public long Count => (long)Rows * Columns;

    /// <summary>Reads an area already in the form <c>a1:a1</c>, or <c>a1</c> for one cell.</summary>
    /// <exception cref="FormatException">The corners are reversed.</exception>
    public static Area Parse(string area)
    {
        string[] corners = area.Split(':');
        var parsed = new Area(A1.Parse(corners[0]), A1.Parse(corners[^1]));
        return parsed.Rows >= 1 && parsed.Columns >= 1
            ? parsed
            : throw new FormatException($"{area} does not start at its top left corner; write that corner first");
    }

    /// <summary>Reads a range already in the form <c>a1:a1</c>, which one read or one action may cover.</summary>
    /// <exception cref="FormatException">The corners are reversed, or the range holds more than <see cref="MaxCells"/> cells.</exception>
    public static Area ParseRange(string range)
    {
        Area area = Parse(range);
        return area.Count <= MaxCells
            ? area
            : throw new FormatException($"{range} holds {area.Count} cells and a range holds at most {MaxCells}; read it in parts, such as {area.FirstPart()}");
    }

    public static Area Of(int firstRow, int firstColumn, int lastRow, int lastColumn) => new(new A1(firstRow, firstColumn), new A1(lastRow, lastColumn));

    /// <summary>The widest block of whole rows, from the top left corner, that fits in one range.</summary>
    private Area FirstPart()
    {
        int columns = Math.Min(Columns, MaxCells);
        int rows = Math.Min(Rows, MaxCells / columns);
        return new Area(First, new A1(First.Row + rows - 1, First.Column + columns - 1));
    }

    public bool Contains(A1 cell) =>
        cell.Row >= First.Row && cell.Row <= Last.Row && cell.Column >= First.Column && cell.Column <= Last.Column;

    public bool Overlaps(Area other) =>
        First.Row <= other.Last.Row && other.First.Row <= Last.Row
        && First.Column <= other.Last.Column && other.First.Column <= Last.Column;

    /// <summary>Row by row, left to right.</summary>
    public IEnumerable<A1> Cells()
    {
        for (int row = First.Row; row <= Last.Row; row++)
        {
            for (int column = First.Column; column <= Last.Column; column++)
            {
                yield return new A1(row, column);
            }
        }
    }

    public override string ToString() => $"{First}:{Last}";

    /// <summary>The area as Excel writes where an object sits: <c>B2</c> for one cell, <c>B2:C3</c> otherwise.</summary>
    public string Place => First == Last ? First.ToString() : ToString();
}

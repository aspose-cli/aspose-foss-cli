using System.Globalization;

namespace Aspose.Foss.Cli.Cells;

/// <summary>A cell reference such as <c>B2</c>, from 0. The engine parses references but does not give one back.</summary>
internal readonly record struct A1(int Row, int Column)
{
    private const int Rows = 1_048_576;

    private const int Columns = 16_384;

    /// <summary>Reads a reference already in the form of letters then digits.</summary>
    /// <exception cref="FormatException">The reference lies outside the grid an xlsx sheet has.</exception>
    public static A1 Parse(string reference)
    {
        int digits = reference.IndexOfAny("0123456789".ToCharArray());
        int column = reference[..digits].Aggregate(0, static (number, letter) => (number * 26) + (letter - 'A' + 1));
        int row = int.Parse(reference[digits..], CultureInfo.InvariantCulture);
        return column <= Columns && row <= Rows
            ? new A1(row - 1, column - 1)
            : throw new FormatException($"{reference} lies outside a sheet, whose columns run A to XFD and rows 1 to {Rows}");
    }

    public override string ToString()
    {
        string letters = "";
        for (int number = Column + 1; number > 0; number = (number - 1) / 26)
        {
            letters = (char)('A' + ((number - 1) % 26)) + letters;
        }

        return letters + (Row + 1).ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>A rectangle of cells such as <c>A1:C3</c>, its top left corner first.</summary>
internal sealed record Area(A1 First, A1 Last)
{
    public const int MaxCells = 10_000;

    public int Rows => Last.Row - First.Row + 1;

    public int Columns => Last.Column - First.Column + 1;

    /// <summary>Reads a range already in the form <c>a1:a1</c>.</summary>
    /// <exception cref="FormatException">The corners are reversed, or the range holds more than <see cref="MaxCells"/> cells.</exception>
    public static Area Parse(string range)
    {
        string[] corners = range.Split(':');
        var area = new Area(A1.Parse(corners[0]), A1.Parse(corners[1]));
        if (area.Rows < 1 || area.Columns < 1)
        {
            throw new FormatException($"{range} does not start at its top left corner; write that corner first");
        }

        long cells = (long)area.Rows * area.Columns;
        return cells <= MaxCells
            ? area
            : throw new FormatException($"{range} holds {cells} cells and a range holds at most {MaxCells}; read it in parts, such as {area.FirstPart()}");
    }

    /// <summary>The widest block of whole rows, from the top left corner, that fits in one range.</summary>
    private Area FirstPart()
    {
        int columns = Math.Min(Columns, MaxCells);
        int rows = Math.Min(Rows, MaxCells / columns);
        return new Area(First, new A1(First.Row + rows - 1, First.Column + columns - 1));
    }

    public bool Contains(A1 cell) =>
        cell.Row >= First.Row && cell.Row <= Last.Row && cell.Column >= First.Column && cell.Column <= Last.Column;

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
}

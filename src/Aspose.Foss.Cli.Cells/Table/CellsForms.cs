using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The written forms only Cells has: a cell's stored value and the two keys that name cells.</summary>
internal static class CellsForms
{
    private const string Reference = "[A-Z]{1,3}[1-9][0-9]{0,6}";

    /// <summary>A reference such as <c>B2</c>, inside the grid of an xlsx sheet.</summary>
    public static ValueKind<string> CellKey { get; } = Checked(ValueKinds.Key("a1", Reference), static reference => A1.Parse(reference));

    /// <summary>A range such as <c>A1:C3</c>, top left corner first, of at most <see cref="Area.MaxCells"/> cells.</summary>
    public static ValueKind<string> RangeKey { get; } = Checked(ValueKinds.Key("a1:a1", $"{Reference}:{Reference}"), static range => Area.Parse(range));

    /// <summary>
    /// What the file stores, as the engine reads it: text, a number, a boolean or null. The engine turns a
    /// number in a date format into a date, written here in ISO 8601; an error value is its text, such as <c>#DIV/0!</c>.
    /// </summary>
    public static ValueKind<object?> Stored { get; } = new(
        new JsonObject { ["type"] = new JsonArray("string", "number", "boolean", "null") },
        // Only read in this slice: nothing sets a cell, so nothing decodes a value.
        static _ => throw new FormatException("a cell's value is only read"),
        static value => value switch
        {
            null => null,
            string text => text,
            bool flag => flag,
            int number => number,
            decimal number => number,
            DateTime date => date.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
            _ => ValueKinds.Number.Encode(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
        });

    /// <summary>A key form that also refuses what its pattern lets through, such as a column past XFD.</summary>
    private static ValueKind<string> Checked(ValueKind<string> form, Action<string> check) => new(
        form.Schema,
        written =>
        {
            string key = form.Decode(written);
            check(key);
            return key;
        },
        static key => key);
}

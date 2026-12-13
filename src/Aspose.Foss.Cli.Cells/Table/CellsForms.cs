using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core;
using EngineColor = Aspose.Cells_FOSS.Color;
using FillPattern = Aspose.Cells_FOSS.FillPattern;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The written forms only Cells has: text and names the engine can save, cell values, colors, and the keys and areas that name cells.</summary>
internal static partial class CellsForms
{
    private const string Reference = "[A-Z]{1,3}[1-9][0-9]{0,6}";

    /// <summary>A reference such as <c>B2</c>, inside the grid of an xlsx sheet.</summary>
    public static ValueKind<string> CellKey { get; } = Checked(ValueKinds.Key("a1", Reference), static reference => A1.Parse(reference));

    /// <summary>A range such as <c>A1:C3</c>, top left corner first, of at most <see cref="Area.MaxCells"/> cells.</summary>
    public static ValueKind<string> RangeKey { get; } = Checked(ValueKinds.Key("a1:a1", $"{Reference}:{Reference}"), static range => Area.ParseRange(range));

    /// <summary>An area such as <c>A1:C3</c>, top left corner first, of any size.</summary>
    public static ValueKind<string> AreaKey { get; } = Checked(ValueKinds.Key("area", $"{Reference}:{Reference}"), static area => Area.Parse(area));

    /// <summary>Where an object sits, such as <c>B2</c> or <c>B2:C3</c>; <c>B2:B2</c> names <c>B2</c> too.</summary>
    public static ValueKind<string> PlaceKey { get; } = Checked(ValueKinds.Key("area", $"{Reference}(?::{Reference})?"), static area => Area.Parse(area));

    /// <summary>A row number such as <c>3</c>, from 1.</summary>
    public static ValueKind<string> RowKey { get; } = Checked(ValueKinds.Key("row", "[1-9][0-9]{0,6}"), static row => A1.RowNumber(row));

    /// <summary>Column letters such as <c>C</c>.</summary>
    public static ValueKind<string> ColumnKey { get; } = Checked(ValueKinds.Key("column", "[A-Z]{1,3}"), static column => A1.ColumnNumber(column));

    /// <summary>An area such as <c>A1:C3</c>, top left corner first, as an argument.</summary>
    public static ValueKind<Area> AreaForm { get; } = new(AreaKey.Schema, static written => Area.Parse(AreaKey.Decode(written)), static area => area.ToString());

    /// <summary>Text the engine can save: any but a character XML has not.</summary>
    public static ValueKind<string> Text { get; } = new(new JsonObject { ["type"] = "string" }, static written => Savable(ValueKinds.Text.Decode(written)), static text => text);

    /// <summary>
    /// A name Excel takes for a defined name or a table: 1 to 255 characters, a letter, _ or \ first, then letters,
    /// combining marks, digits 0 to 9, _, ., \ and ?; neither TRUE, FALSE nor what reads as a cell reference.
    /// </summary>
    /// <remarks>
    /// The engine writes any name, and Excel repairs a file holding another. Of the names tried on Excel, it opened
    /// some this form refuses, such as A1 for a defined name, and every one it takes.
    /// </remarks>
    public static ValueKind<string> Name { get; } = new(
        new JsonObject { ["type"] = "string" },
        static written => Text.Decode(written) is var name && IsExcelName(name)
            ? name
            : throw new FormatException(
                $"Excel takes no name \"{name}\": a name has 1 to 255 characters, starts with a letter, _ or \\, goes on with letters, digits 0 to 9, _, ., \\ and ?, "
                + "and reads neither as a cell reference, such as A1, R1C1 or R, nor as TRUE or FALSE. The engine would write it, and Excel would have to repair the file"),
        static name => name);

    /// <summary>A name Excel accepts for a sheet: 1 to 31 characters, none of <c>[]:*?/\</c>, not starting or ending with an apostrophe.</summary>
    public static ValueKind<string> SheetName { get; } = new(
        new JsonObject { ["type"] = "string", ["pattern"] = SheetNamePattern },
        static written => written.ValueKind == JsonValueKind.String && SheetNameRegex().IsMatch(written.GetString()!)
            ? Savable(written.GetString()!)
            : throw new FormatException("a sheet's name has 1 to 31 characters, none of []:*?/\\, and does not start or end with an apostrophe"),
        static name => name);

    /// <summary>What a cell stores: text, a number, a boolean, or null for none.</summary>
    /// <remarks>
    /// The engine turns a number in a date format into a date, written here in ISO 8601; an error value
    /// is its text, such as <c>#DIV/0!</c>. A value given is written as its own type: text is never parsed.
    /// </remarks>
    public static ValueKind<object?> Stored { get; } = new(
        new JsonObject { ["type"] = new JsonArray("string", "number", "boolean", "null") },
        Scalar,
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

    /// <summary>A block of values, one array per row; each element is what <see cref="Stored"/> takes.</summary>
    public static ValueKind<object?[][]> Values { get; } = new(
        new JsonObject
        {
            ["type"] = "array",
            ["items"] = new JsonObject { ["type"] = "array", ["items"] = Stored.Schema.DeepClone() },
        },
        static written =>
        {
            if (written.ValueKind != JsonValueKind.Array || written.EnumerateArray().Any(static row => row.ValueKind != JsonValueKind.Array))
            {
                throw new FormatException("values is an array of rows, each an array of values");
            }

            object?[][] rows = [.. written.EnumerateArray().Select(static row => row.EnumerateArray().Select(Scalar).ToArray())];
            int count = rows.Sum(static row => row.Length);
            return count is >= 1 and <= Area.MaxCells
                ? rows
                : throw new FormatException($"values holds {count} elements, and it holds 1 to {Area.MaxCells}, nulls included");
        },
        static rows => new JsonArray([.. rows.Select(static row => (JsonNode)new JsonArray([.. row.Select(Stored.Encode)]))]));

    /// <summary>A color written <c>#RRGGBB</c>, or null for none: the form of <see cref="ValueKinds.Color"/>, on the engine's own color type.</summary>
    /// <summary>The patterns of a fill, of a cell's style and of a conditional format's rule alike.</summary>
    public static ValueKind<FillPattern> Patterns { get; } = ValueKinds.Enum(
        FillPattern.None, FillPattern.Solid, FillPattern.MediumGray, FillPattern.DarkGray, FillPattern.LightGray, FillPattern.Gray125, FillPattern.Gray0625,
        FillPattern.DarkHorizontal, FillPattern.DarkVertical, FillPattern.DarkDown, FillPattern.DarkUp, FillPattern.DarkGrid, FillPattern.DarkTrellis,
        FillPattern.LightHorizontal, FillPattern.LightVertical, FillPattern.LightDown, FillPattern.LightUp, FillPattern.LightGrid, FillPattern.LightTrellis);

    public static ValueKind<EngineColor> Color { get; } = new(
        ValueKinds.Color.Schema,
        static written => ValueKinds.Color.Decode(written) is { IsEmpty: false } color ? EngineColor.FromArgb(255, color.R, color.G, color.B) : EngineColor.Empty,
        static color => color.Equals(EngineColor.Empty) ? null : ValueKinds.Color.Encode(System.Drawing.Color.FromArgb(255, color.R, color.G, color.B)));

    /// <summary>The reference of a chart's data, such as <c>Sheet1!$B$2:$B$9</c>.</summary>
    /// <remarks>
    /// The engine writes the reference into the chart's XML as it is, so an &amp; or a &lt;, mostly from a sheet's
    /// name, leaves a chart part that is no XML and a file Excel cannot open, not even by repairing it.
    /// </remarks>
    public static ValueKind<string> ChartData { get; } = new(
        new JsonObject { ["type"] = "string" },
        static written =>
        {
            string data = Text.Decode(written);
            int at = data.AsSpan().IndexOfAny('&', '<');
            string? held = at >= 0 ? data[at].ToString() : data.Contains("]]>", StringComparison.Ordinal) ? "]]>" : null;
            return held is null
                ? data
                : throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"the chart's data {data} holds '{held}', which the engine writes into the chart unescaped, leaving a file Excel cannot open; chart cells whose reference has no &, < or ]]>, such as those of a sheet with no & or < in its name");
        },
        static data => data);

    /// <summary>A whole number, or null where the engine holds none.</summary>
    public static ValueKind<int?> OptionalInteger { get; } = Optional(ValueKinds.Integer);

    /// <summary>A number, or null where the engine holds none.</summary>
    public static ValueKind<double?> OptionalNumber { get; } = Optional(ValueKinds.Number);

    private const string SheetNamePattern = @"^(?!')[^\[\]:*?/\\]{1,31}(?<!')$";

    [GeneratedRegex(@"^(?!')[^\[\]:*?/\\]{1,31}(?<!')\z", RegexOptions.CultureInvariant)]
    private static partial Regex SheetNameRegex();

    // What Excel reads as a reference in R1C1 style, such as R1C1, RC, R or C5, or as a logical value.
    [GeneratedRegex(@"^(?:[Rr][0-9]*(?:[Cc][0-9]*)?|[Cc][0-9]*|(?i:true|false))\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceLikeRegex();

    [GeneratedRegex(@"^([A-Za-z]{1,3})([0-9]+)\z", RegexOptions.CultureInvariant)]
    private static partial Regex LettersThenDigitsRegex();

    // XML has no control character but tab, line feed and carriage return, nor U+FFFE and U+FFFF.
    private static readonly SearchValues<char> NotInXml = SearchValues.Create(
        [.. Enumerable.Range(0, 0x20).Select(static code => (char)code).Where(static c => c is not ('\t' or '\n' or '\r')), (char)0xFFFE, (char)0xFFFF]);

    /// <summary>The engine writes every text into the package's XML, and its save fails on a character XML has not.</summary>
    private static string Savable(string text)
    {
        int at = text.AsSpan().IndexOfAny(NotInXml);
        if (at >= 0)
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the text holds U+{(int)text[at]:X4} at position {at}, which the engine cannot save: a workbook is XML, which has no control character but tab, line feed and carriage return, nor U+FFFE or U+FFFF");
        }

        // Excel reads _xHHHH_ in the text of a workbook as the character it encodes, and the engine does not escape it.
        return EscapeLikeRegex().Match(text) is { Success: true } escape
            ? throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the text holds {escape.Value} at position {escape.Index}, which the engine writes as it is and Excel reads as U+{escape.Value[2..6].ToUpperInvariant()}")
            : text;
    }

    [GeneratedRegex("_x[0-9A-Fa-f]{4}_", RegexOptions.CultureInvariant)]
    private static partial Regex EscapeLikeRegex();

    private static bool IsExcelName(string name)
    {
        Rune[] runes = [.. name.EnumerateRunes()];
        return name.Length is >= 1 and <= 255
            // The engine takes no table name that begins with a letter beyond U+FFFF.
            && ((Rune.IsLetter(runes[0]) && runes[0].IsBmp) || IsAsciiOf(runes[0], "_\\"))
            && runes.Skip(1).All(static rune => Rune.IsLetter(rune) || IsAsciiOf(rune, "0123456789_.\\?")
                || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark)
            && !ReferenceLikeRegex().IsMatch(name)
            && !IsCell(name);
    }

    // A cell of the grid in A1 style: three letters compare as their columns do, so YTD2026, right of XFD, is a name.
    private static bool IsCell(string name) => LettersThenDigitsRegex().Match(name) is { Success: true } match
        && (match.Groups[1].Length < 3 || string.Compare(match.Groups[1].Value, "XFD", StringComparison.OrdinalIgnoreCase) <= 0)
        && int.TryParse(match.Groups[2].Value, CultureInfo.InvariantCulture, out int row) && row is >= 1 and <= A1.Rows;

    private static bool IsAsciiOf(Rune rune, string characters) => rune.IsAscii && characters.Contains((char)rune.Value);

    private static object? Scalar(JsonElement written) => written.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => Savable(written.GetString()!),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => Number(written),
        _ => throw new FormatException($"{written.GetRawText()} is not text, a number, a boolean or null"),
    };

    // A cell takes text as well, which keeps every digit of a number a double cannot hold.
    private static double Number(JsonElement written)
    {
        try
        {
            return ValueKinds.Number.Decode(written);
        }
        catch (FormatException refused)
        {
            throw new FormatException($"{refused.Message}; write it as text, \"{written.GetRawText()}\", to keep it as written");
        }
    }

    private static ValueKind<V?> Optional<V>(ValueKind<V> kind) where V : struct => new(
        new JsonObject { ["type"] = new JsonArray(kind.Schema["type"]!.DeepClone(), "null") },
        written => written.ValueKind == JsonValueKind.Null ? null : kind.Decode(written),
        value => value is { } present ? kind.Encode(present) : null);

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

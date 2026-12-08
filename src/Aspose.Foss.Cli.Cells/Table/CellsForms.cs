using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core;
using EngineColor = Aspose.Cells_FOSS.Color;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The written forms only Cells has: cell values, colors, and the keys and areas that name cells.</summary>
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

    /// <summary>A position from 1 in a collection of the engine.</summary>
    public static ValueKind<string> Ordinal { get; } = ValueKinds.Key("ordinal", "[1-9][0-9]{0,8}");

    /// <summary>An area such as <c>A1:C3</c>, top left corner first, as an argument.</summary>
    public static ValueKind<Area> AreaForm { get; } = new(AreaKey.Schema, static written => Area.Parse(AreaKey.Decode(written)), static area => area.ToString());

    /// <summary>A name Excel accepts for a sheet: 1 to 31 characters, none of <c>[]:*?/\</c>, not starting or ending with an apostrophe.</summary>
    public static ValueKind<string> SheetName { get; } = new(
        new JsonObject { ["type"] = "string", ["pattern"] = SheetNamePattern },
        static written => written.ValueKind == JsonValueKind.String && SheetNameRegex().IsMatch(written.GetString()!)
            ? written.GetString()!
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
    public static ValueKind<EngineColor> Color { get; } = new(
        ValueKinds.Color.Schema,
        static written => ValueKinds.Color.Decode(written) is { IsEmpty: false } color ? EngineColor.FromArgb(255, color.R, color.G, color.B) : EngineColor.Empty,
        static color => color.Equals(EngineColor.Empty) ? null : ValueKinds.Color.Encode(System.Drawing.Color.FromArgb(255, color.R, color.G, color.B)));

    /// <summary>The members of an engine enumeration but those the engine accepts and then cannot write.</summary>
    public static ValueKind<T> EnumWithout<T>(params T[] unwritable) where T : struct, Enum
    {
        T[] members = [.. Enum.GetValues<T>().Except(unwritable)];
        return ValueKinds.Enum(members[0], members[1..]);
    }

    /// <summary>A whole number, or null where the engine holds none.</summary>
    public static ValueKind<int?> OptionalInteger { get; } = Optional(ValueKinds.Integer);

    /// <summary>A number, or null where the engine holds none.</summary>
    public static ValueKind<double?> OptionalNumber { get; } = Optional(ValueKinds.Number);

    private const string SheetNamePattern = @"^(?!')[^\[\]:*?/\\]{1,31}(?<!')$";

    [GeneratedRegex(@"^(?!')[^\[\]:*?/\\]{1,31}(?<!')\z", RegexOptions.CultureInvariant)]
    private static partial Regex SheetNameRegex();

    private static object? Scalar(JsonElement written) => written.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => written.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => ValueKinds.Number.Decode(written),
        _ => throw new FormatException($"{written.GetRawText()} is not text, a number, a boolean or null"),
    };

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

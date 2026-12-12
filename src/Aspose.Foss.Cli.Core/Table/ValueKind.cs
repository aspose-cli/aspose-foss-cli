using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Aspose.Foss.Cli.Core;

/// <summary>The form a value is written in: of a row, of an argument, or of one part of an address key.</summary>
public abstract class ValueKind(JsonObject schema)
{
    /// <summary>The JSON Schema of the written form.</summary>
    public JsonObject Schema { get; } = schema;

    /// <summary>Reads a value whose engine type the reader does not know, such as an argument's or a key part's.</summary>
    internal abstract object? DecodeObject(JsonElement written);
}

/// <inheritdoc/>
/// <param name="decode">Reads the written form. Throws <see cref="FormatException"/>, with a message a caller can act on, when the JSON does not have this form.</param>
/// <param name="encode">Writes the engine's value in the same form.</param>
public sealed class ValueKind<V>(JsonObject schema, Func<JsonElement, V> decode, Func<V, JsonNode?> encode) : ValueKind(schema)
{
    public V Decode(JsonElement written) => decode(written);

    public JsonNode? Encode(V value) => encode(value);

    internal override object? DecodeObject(JsonElement written) => decode(written);
}

/// <summary>The forms every product shares. A product builds a form of its own with <see cref="ValueKind{V}"/>.</summary>
public static class ValueKinds
{
    public static ValueKind<string> Text { get; } = new(
        new JsonObject { ["type"] = "string" },
        static value => value.ValueKind == JsonValueKind.String ? value.GetString()! : throw Expected("a string", value),
        static value => value);

    public static ValueKind<int> Integer { get; } = new(
        new JsonObject { ["type"] = "integer" },
        static value => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : throw Expected("a whole number", value),
        static value => value);

    /// <remarks>An engine value that is no number (NaN, an infinity) is written as null.</remarks>
    public static ValueKind<double> Number { get; } = new(
        new JsonObject { ["type"] = "number" },
        static value => value.ValueKind == JsonValueKind.Number && double.IsFinite(value.GetDouble()) ? value.GetDouble() : throw Expected("a number", value),
        static value => double.IsFinite(value) ? value : null);

    public static ValueKind<bool> Boolean { get; } = new(
        new JsonObject { ["type"] = "boolean" },
        static value => value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Expected("true or false", value),
        },
        static value => value);

    /// <summary>A color, written <c>#RRGGBB</c>.</summary>
    /// <remarks>An engine's empty color is written as null, and null is read as it.</remarks>
    public static ValueKind<System.Drawing.Color> Color { get; } = new(
        new JsonObject { ["type"] = new JsonArray("string", "null"), ["pattern"] = "^#[0-9A-Fa-f]{6}$" },
        static value => value.ValueKind switch
        {
            JsonValueKind.Null => System.Drawing.Color.Empty,
            JsonValueKind.String when value.GetString() is { Length: 7 } text && text[0] == '#'
                && int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
                => System.Drawing.Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF),
            _ => throw Expected("a color written #RRGGBB", value),
        },
        static value => value.IsEmpty ? null : $"#{value.R:X2}{value.G:X2}{value.B:X2}");

    /// <summary>An enumeration, written as the engine's member name.</summary>
    public static ValueKind<TEnum> Enum<TEnum>() where TEnum : struct, Enum => Named<TEnum>(System.Enum.GetNames<TEnum>());

    /// <summary>The members of an enumeration an engine call really takes: only these are accepted, and the schema lists only these.</summary>
    public static ValueKind<TEnum> Enum<TEnum>(TEnum first, params TEnum[] others) where TEnum : struct, Enum =>
        Named<TEnum>([.. others.Prepend(first).Select(static member => System.Enum.GetName(member)!)]);

    private static ValueKind<TEnum> Named<TEnum>(string[] names) where TEnum : struct, Enum
    {
        return new(
            new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(static name => (JsonNode)name)]) },
            value => value.ValueKind == JsonValueKind.String && names.Contains(value.GetString(), StringComparer.Ordinal)
                ? System.Enum.Parse<TEnum>(value.GetString()!)
                : throw Expected($"one of {string.Join(", ", names)}", value),
            // A value the enumeration does not name, such as a combination of flags, keeps its number.
            static value => System.Enum.GetName(value) ?? Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// An object whose keys are named members, at least one, each written in its member's form. It reads as the members
    /// written with their values, in the order written. A key no member has, a key written twice and a value not in its
    /// member's form are refused as a row of <c>props</c> is: the refusal names the key and lists the members.
    /// </summary>
    /// <param name="members">Each member's name and form, in the order the schema lists them.</param>
    public static ValueKind<IReadOnlyList<KeyValuePair<string, object?>>> Object(IReadOnlyList<KeyValuePair<string, ValueKind>> members) =>
        throw new NotImplementedException();

    /// <summary>The form of one part of an address key: text that matches a pattern, such as an ordinal or a name.</summary>
    /// <param name="name">What the part is, as the table's description states it, such as <c>ordinal</c>.</param>
    /// <param name="pattern">A regular expression the whole part matches.</param>
    public static ValueKind<string> Key(string name, string pattern)
    {
        string anchored = $"^(?:{pattern})$";
        // .NET's $ also matches before a final newline; \z holds the whole text to the form.
        var regex = new Regex($"^(?:{pattern})\\z", RegexOptions.CultureInvariant);
        return new(
            new JsonObject { ["type"] = "string", ["title"] = name, ["pattern"] = anchored },
            value => value.ValueKind == JsonValueKind.String && regex.IsMatch(value.GetString()!) ? value.GetString()! : throw Expected($"a valid {name}", value),
            static value => value);
    }

    private static FormatException Expected(string expected, JsonElement value) => new($"{Describe(value)} is not {expected}");

    /// <summary>What the caller wrote, short enough for a message.</summary>
    private static string Describe(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() is { Length: <= 40 } text ? $"\"{text}\"" : "the string",
        JsonValueKind.Array => "an array",
        JsonValueKind.Object => "an object",
        _ => value.GetRawText(),
    };
}

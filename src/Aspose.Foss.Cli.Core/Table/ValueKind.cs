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
    private readonly Func<string, V>? decodeText;

    internal ValueKind(JsonObject schema, Func<JsonElement, V> decode, Func<V, JsonNode?> encode, Func<string, V> decodeText)
        : this(schema, decode, encode) => this.decodeText = decodeText;

    public V Decode(JsonElement written) => decode(written);

    public JsonNode? Encode(V value) => encode(value);

    internal V DecodeText(string text) => decodeText is not null ? decodeText(text) : decode(JsonSerializer.SerializeToElement(text));

    internal override object? DecodeObject(JsonElement written) => decode(written);
}

/// <summary>The forms every product shares. A product builds a form of its own with <see cref="ValueKind{V}"/>.</summary>
public static class ValueKinds
{
    public static ValueKind<string> Text { get; } = new(
        new JsonObject { ["type"] = "string" },
        static value => value.ValueKind == JsonValueKind.String ? value.GetString()! : throw Expected("a string", value),
        static value => value);

    public static ValueKind<string> NonEmptyText { get; } = new(
        new JsonObject { ["type"] = "string", ["minLength"] = 1 },
        static value => value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : throw Expected("a non-empty string", value),
        static value => value);

    public static ValueKind<int> Integer { get; } = new(
        new JsonObject { ["type"] = "integer" },
        static value => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : throw Expected("a whole number", value),
        static value => value);

    /// <summary>A whole number within inclusive bounds; null leaves a side unbounded.</summary>
    public static ValueKind<int> BoundedInteger(int? min = null, int? max = null)
    {
        if (min is { } lo && max is { } hi && lo > hi)
        {
            throw new ArgumentException($"min ({lo}) cannot exceed max ({hi}).", nameof(min));
        }

        var schema = new JsonObject { ["type"] = "integer" };
        if (min is { } minBound)
        {
            schema["minimum"] = minBound;
        }

        if (max is { } maxBound)
        {
            schema["maximum"] = maxBound;
        }

        return new(
            schema,
            value =>
            {
                int number = Integer.Decode(value);
                if ((min is { } low && number < low) || (max is { } high && number > high))
                {
                    throw new FormatException(RangeMessage(value.GetRawText(), min, max, exclusiveMin: false));
                }

                return number;
            },
            static value => value);
    }

    /// <remarks>
    /// An engine value that is no number (NaN, an infinity) is written as null. A number written whole, with neither a
    /// point nor an exponent, beyond 2^53 is refused: a double holds only some of those and would quietly keep a neighbor.
    /// </remarks>
    public static ValueKind<double> Number { get; } = new(
        new JsonObject { ["type"] = "number" },
        DecodeNumber,
        static value => double.IsFinite(value) ? value : null);

    /// <summary>A finite number within optional bounds, optionally constrained to single-precision finite values.</summary>
    public static ValueKind<double> BoundedNumber(double? min = null, double? max = null, bool exclusiveMin = false, bool asFloat = false)
    {
        if (min is { } minCheck && !double.IsFinite(minCheck))
        {
            throw new ArgumentException("min must be finite.", nameof(min));
        }

        if (max is { } maxCheck && !double.IsFinite(maxCheck))
        {
            throw new ArgumentException("max must be finite.", nameof(max));
        }

        if (exclusiveMin && min is null)
        {
            throw new ArgumentException("exclusiveMin requires min.", nameof(exclusiveMin));
        }

        if (min is { } lo && max is { } hi && (exclusiveMin ? lo >= hi : lo > hi))
        {
            throw new ArgumentException($"min ({lo}) cannot exceed max ({hi}).", nameof(min));
        }

        var schema = new JsonObject { ["type"] = "number" };
        if (min is { } minBound)
        {
            schema[exclusiveMin ? "exclusiveMinimum" : "minimum"] = minBound;
        }

        if (max is { } maxBound)
        {
            schema["maximum"] = maxBound;
        }

        return new(
            schema,
            value =>
            {
                double number = DecodeNumber(value);
                if (asFloat && !float.IsFinite((float)number))
                {
                    throw new FormatException($"{value.GetRawText()} is outside single-precision range");
                }

                // Single-precision rows read back via shortest round-trip; match that precision so sub-ULP writes compare equal.
                double effective = asFloat
                    ? double.Parse(((float)number).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
                    : number;
                if ((min is { } low && (exclusiveMin ? effective <= low : effective < low))
                    || (max is { } high && effective > high))
                {
                    throw new FormatException(RangeMessage(value.GetRawText(), min, max, exclusiveMin));
                }

                return effective;
            },
            static value => double.IsFinite(value) ? value : null);
    }

    private const long Exact = 1L << 53;

    private static double DecodeNumber(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw Expected("a number", value);
        }

        string written = value.GetRawText();
        bool whole = !written.AsSpan().ContainsAny('.', 'e', 'E');
        if (whole && !(value.TryGetInt64(out long exact) && exact is >= -Exact and <= Exact))
        {
            throw new FormatException($"{written} is a whole number beyond 2^53 ({Exact}), where a double cannot hold every whole number exactly");
        }

        double number = value.GetDouble();
        return double.IsFinite(number) ? number : throw Expected("a number", value);
    }

    private static string RangeMessage(string written, double? min, double? max, bool exclusiveMin) => (min, max) switch
    {
        ({ } lo, { } hi) => $"{written} is out of range ({(exclusiveMin ? ">" : "")}{lo.ToString(CultureInfo.InvariantCulture)} to {hi.ToString(CultureInfo.InvariantCulture)})",
        ({ } lo, null) => $"{written} must be {(exclusiveMin ? "greater than" : "at least")} {lo.ToString(CultureInfo.InvariantCulture)}",
        (null, { } hi) => $"{written} must be at most {hi.ToString(CultureInfo.InvariantCulture)}",
        (null, null) => $"{written} is out of range",
    };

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
        static value => value.ValueKind == JsonValueKind.Null ? System.Drawing.Color.Empty : DecodeHexColor(value),
        static value => value.IsEmpty ? null : $"#{value.R:X2}{value.G:X2}{value.B:X2}");

    /// <summary>A color, written <c>#RRGGBB</c>, never null.</summary>
    public static ValueKind<System.Drawing.Color> RequiredColor { get; } = new(
        new JsonObject { ["type"] = "string", ["pattern"] = "^#[0-9A-Fa-f]{6}$" },
        DecodeHexColor,
        static value => value.IsEmpty ? null : $"#{value.R:X2}{value.G:X2}{value.B:X2}");

    private static System.Drawing.Color DecodeHexColor(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { Length: 7 } text && text[0] == '#'
            && int.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
            ? System.Drawing.Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF)
            : throw Expected("a color written #RRGGBB", value);

    /// <summary>An enumeration, written as the engine's member name.</summary>
    public static ValueKind<TEnum> Enum<TEnum>() where TEnum : struct, Enum => Named<TEnum>(System.Enum.GetNames<TEnum>());

    /// <summary>The members of an enumeration an engine call really takes: only these are accepted, and the schema lists only these.</summary>
    public static ValueKind<TEnum> Enum<TEnum>(TEnum first, params TEnum[] others) where TEnum : struct, Enum =>
        Named<TEnum>([.. others.Prepend(first).Select(static member => System.Enum.GetName(member)!)]);

    private static ValueKind<TEnum> Named<TEnum>(string[] names) where TEnum : struct, Enum
    {
        string[] distinct = [.. names.Distinct(StringComparer.Ordinal)];
        return new(
            new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. distinct.Select(static name => (JsonNode)name)]) },
            value => value.ValueKind == JsonValueKind.String && distinct.Contains(value.GetString(), StringComparer.Ordinal)
                ? System.Enum.Parse<TEnum>(value.GetString()!)
                : throw new KeyRefusal(null, $"{Describe(value)} is not one of {Undeclared.FormatAvailable(distinct)}",
                    value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText(), distinct),
            // A value the enumeration does not name, such as a combination of flags, keeps its number.
            static value => System.Enum.GetName(value) ?? Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// An object whose keys are named members, at least one, each written in its member's form. It reads as the members
    /// written with their values, in the order written. A key no member has, a key written twice and a value not in its
    /// member's form are refused as a row of <c>props</c> is: the refusal names the key and lists the members.
    /// </summary>
    /// <param name="members">Each member's name and form, in the order the schema lists them.</param>
    /// <remarks>The form of an argument, which is only written: it writes nothing back.</remarks>
    public static ValueKind<IReadOnlyList<KeyValuePair<string, object?>>> Object(IReadOnlyList<KeyValuePair<string, ValueKind>> members)
    {
        var kinds = new Dictionary<string, ValueKind>(members);
        string[] names = [.. members.Select(static member => member.Key)];
        return new(
            new JsonObject
            {
                ["type"] = "object",
                ["minProperties"] = 1,
                ["properties"] = new JsonObject(members.Select(static member => KeyValuePair.Create(member.Key, (JsonNode?)member.Value.Schema.DeepClone()))),
                ["additionalProperties"] = false,
            },
            written => written.ValueKind != JsonValueKind.Object ? throw Expected("an object", written)
                : !written.EnumerateObject().Any() ? throw new FormatException("the object has no key; write at least one member")
                : Members(written, key => kinds.GetValueOrDefault(key), static key => $"there is no member '{key}'", names),
            static _ => null);
    }

    /// <summary>
    /// The members of a written object in the order written, each read in its form. An operation's <c>props</c> are
    /// read with it too, so that an object value and <c>props</c> refuse a key alike.
    /// </summary>
    /// <param name="kindOf">The form of a key the object takes; null for any other key.</param>
    /// <param name="unknown">Why a key is not taken.</param>
    /// <param name="available">The keys the object takes.</param>
    /// <exception cref="KeyRefusal">A key is written twice or not taken, or its value is not in its form.</exception>
    internal static List<KeyValuePair<string, object?>> Members(JsonElement written, Func<string, ValueKind?> kindOf, Func<string, string> unknown, IEnumerable<string> available)
    {
        var values = new List<KeyValuePair<string, object?>>();
        foreach (JsonProperty member in written.EnumerateObject())
        {
            string key = member.Name;
            if (values.Any(value => value.Key == key))
            {
                throw new KeyRefusal(null, $"'{key}' is written twice");
            }

            ValueKind kind = kindOf(key) ?? throw new KeyRefusal(null, unknown(key), key, available);
            try
            {
                values.Add(KeyValuePair.Create(key, kind.DecodeObject(member.Value)));
            }
            catch (FormatException invalid)
            {
                throw KeyRefusal.Below(key, invalid);
            }
        }

        return values;
    }

    /// <summary>The form of one part of an address key: text that matches a pattern, such as an ordinal or a name.</summary>
    /// <param name="name">What the part is, as the table's description states it, such as <c>ordinal</c>.</param>
    /// <param name="pattern">A regular expression the whole part matches.</param>
    /// <param name="check">Optional validation beyond the pattern, throwing <see cref="FormatException"/> on refusal.</param>
    public static ValueKind<string> Key(string name, string pattern, Action<string>? check = null)
    {
        string anchored = $"^(?:{pattern})$";
        // .NET's $ also matches before a final newline; \z holds the whole text to the form.
        var regex = new Regex($"^(?:{pattern})\\z", RegexOptions.CultureInvariant);
        string Check(string text)
        {
            if (!regex.IsMatch(text))
            {
                throw new FormatException($"{DescribeText(text)} is not a valid {name}");
            }

            check?.Invoke(text);
            return text;
        }

        return new(
            new JsonObject { ["type"] = "string", ["title"] = name, ["pattern"] = anchored },
            value => value.ValueKind == JsonValueKind.String ? Check(value.GetString()!) : throw Expected($"a valid {name}", value),
            static value => value,
            Check);
    }

    private static FormatException Expected(string expected, JsonElement value) => new($"{Describe(value)} is not {expected}");

    /// <summary>What the caller wrote, short enough for a message.</summary>
    private static string Describe(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => DescribeText(value.GetString()!),
        JsonValueKind.Array => "an array",
        JsonValueKind.Object => "an object",
        _ => value.GetRawText(),
    };

    private static string DescribeText(string text) => text is { Length: <= 40 } ? $"\"{text}\"" : "the string";
}

/// <summary>
/// A refusal inside a written object. A form cannot know where its value was written, so each object on the way
/// out puts its key in front, and the operation's field comes last, as in <c>args.style.font.size</c>.
/// </summary>
/// <param name="path">The keys down to the refused value, joined by dots; null when the value itself is refused.</param>
/// <param name="requested">A key the object does not take, or a name an enumeration does not have.</param>
/// <param name="available">The keys it takes, or the names the enumeration has.</param>
/// <param name="code">The error code to report; defaults to <see cref="ErrorCode.OPS_INVALID"/>.</param>
public sealed class KeyRefusal(
    string? path,
    string reason,
    string? requested = null,
    IEnumerable<string>? available = null,
    ErrorCode code = ErrorCode.OPS_INVALID) : FormatException(reason)
{
    public string? Path { get; } = path;

    public string? Requested { get; } = requested;

    public IEnumerable<string>? Available { get; } = available;

    public ErrorCode Code { get; } = code;

    /// <summary>The refusal of a value written under <paramref name="key"/>.</summary>
    internal static KeyRefusal Below(string key, FormatException invalid) => invalid is KeyRefusal inner
        ? new(inner.Path is null ? key : $"{key}.{inner.Path}", inner.Message, inner.Requested, inner.Available, inner.Code)
        : new(key, invalid.Message);
}

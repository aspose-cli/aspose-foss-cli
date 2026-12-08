using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>The form a value is written in: of a row, of an argument, or of one part of an address key.</summary>
public abstract class ValueKind(JsonObject schema)
{
    /// <summary>The JSON Schema of the written form.</summary>
    public JsonObject Schema { get; } = schema;
}

/// <inheritdoc/>
/// <param name="decode">Reads the written form. Throws <see cref="FormatException"/>, with a message a caller can act on, when the JSON does not have this form.</param>
/// <param name="encode">Writes the engine's value in the same form.</param>
public sealed class ValueKind<V>(JsonObject schema, Func<JsonElement, V> decode, Func<V, JsonNode?> encode) : ValueKind(schema)
{
    public V Decode(JsonElement written) => decode(written);

    public JsonNode? Encode(V value) => encode(value);
}

/// <summary>The forms every product shares. A product builds a form of its own with <see cref="ValueKind{V}"/>.</summary>
public static class ValueKinds
{
    public static ValueKind<string> Text => throw new NotImplementedException();

    public static ValueKind<int> Integer => throw new NotImplementedException();

    public static ValueKind<double> Number => throw new NotImplementedException();

    public static ValueKind<bool> Boolean => throw new NotImplementedException();

    /// <summary>A color, written <c>#RRGGBB</c>.</summary>
    public static ValueKind<System.Drawing.Color> Color => throw new NotImplementedException();

    /// <summary>An enumeration, written as the engine's member name.</summary>
    public static ValueKind<TEnum> Enum<TEnum>() where TEnum : struct, Enum => throw new NotImplementedException();

    /// <summary>The form of one part of an address key: text that matches a pattern, such as an ordinal or a name.</summary>
    /// <param name="name">What the part is, as the table's description states it, such as <c>ordinal</c>.</param>
    public static ValueKind<string> Key(string name, string pattern) => throw new NotImplementedException();
}

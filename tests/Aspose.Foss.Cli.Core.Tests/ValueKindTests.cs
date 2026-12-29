using System.Drawing;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class ValueKindTests
{
    private sealed class Holder<T>
    {
        public T Value { get; set; } = default!;
    }

    private static DocumentTable<Holder<T>> TableOf<T>(ValueKind<T> kind)
    {
        ObjectKind<Holder<T>> root = new("doc", "Doc.");
        root.Add(new Row<Holder<T>, T>("value", "Value.", kind, h => h.Value) { Set = (h, v) => h.Value = v });
        return new DocumentTable<Holder<T>>(root);
    }

    private static CliError ParseRefusal<T>(ValueKind<T> kind, string valueJson) =>
        Assert.Throws<CliError>(() => Table.Parse(TableOf(kind), Json.Parse($$"""{"ops": [{"set": "doc", "props": {"value": {{valueJson}} } }]}""")));

    private static T Decode<T>(ValueKind<T> kind, string valueJson) =>
        kind.Decode(Json.Parse(valueJson));

    [Fact]
    public void NonEmptyText_declares_minLength_1_and_refuses_empty_or_non_string()
    {
        Assert.Equal(1, ValueKinds.NonEmptyText.Schema["minLength"]!.GetValue<int>());
        Assert.Equal("a", Decode(ValueKinds.NonEmptyText, "\"a\""));
        Assert.Equal(" ", Decode(ValueKinds.NonEmptyText, "\" \""));

        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(ValueKinds.NonEmptyText, "\"\"").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(ValueKinds.NonEmptyText, "null").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(ValueKinds.NonEmptyText, "42").Code);
    }

    [Fact]
    public void RequiredColor_declares_string_pattern_schema_decodes_hex_and_refuses_null()
    {
        Assert.Equal("string", ValueKinds.RequiredColor.Schema["type"]!.GetValue<string>());
        Assert.Equal("^#[0-9A-Fa-f]{6}$", ValueKinds.RequiredColor.Schema["pattern"]!.GetValue<string>());
        Assert.Equal(2, ValueKinds.RequiredColor.Schema.Count);

        Assert.Equal(Color.FromArgb(0x11, 0x22, 0x33), Decode(ValueKinds.RequiredColor, "\"#112233\""));
        Assert.Throws<FormatException>(() => Decode(ValueKinds.RequiredColor, "null"));
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(ValueKinds.RequiredColor, "null").Code);
    }

    [Fact]
    public void BoundedInteger_declares_only_given_bounds_and_enforces_them()
    {
        ValueKind<int> both = ValueKinds.BoundedInteger(min: 1, max: 10);
        Assert.Equal(1, both.Schema["minimum"]!.GetValue<int>());
        Assert.Equal(10, both.Schema["maximum"]!.GetValue<int>());

        ValueKind<int> lowerOnly = ValueKinds.BoundedInteger(min: 0);
        Assert.Equal(0, lowerOnly.Schema["minimum"]!.GetValue<int>());
        Assert.False(lowerOnly.Schema.ContainsKey("maximum"));

        Assert.Equal(1, Decode(both, "1"));
        Assert.Equal(10, Decode(both, "10"));
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(both, "0").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(both, "11").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(both, "1.5").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(both, "null").Code);
    }

    [Fact]
    public void BoundedNumber_enforces_bounds_exclusiveMin_asFloat_and_non_finite_values()
    {
        ValueKind<double> positive = ValueKinds.BoundedNumber(min: 0, max: 100, exclusiveMin: true);
        Assert.Equal(0, positive.Schema["exclusiveMinimum"]!.GetValue<double>());
        Assert.False(positive.Schema.ContainsKey("minimum"));
        Assert.Equal(100, positive.Schema["maximum"]!.GetValue<double>());

        Assert.Equal(0.5, Decode(positive, "0.5"));
        Assert.Equal(100, Decode(positive, "100"));
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(positive, "0").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(positive, "-1").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(positive, "100.1").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(positive, "1e309").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(positive, "-1e309").Code);

        ValueKind<double> floatPositive = ValueKinds.BoundedNumber(min: 0, exclusiveMin: true, asFloat: true);
        Assert.Equal(1.5, Decode(floatPositive, "1.5"));
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(floatPositive, "1e39").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(floatPositive, "-1e39").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(floatPositive, "1e-50").Code);

        ValueKind<double> anyFloat = ValueKinds.BoundedNumber(asFloat: true);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(anyFloat, "1e39").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(anyFloat, "-1e39").Code);
        Assert.Equal(ErrorCode.OPS_INVALID, ParseRefusal(anyFloat, "1e309").Code);
        Assert.Equal(1e38, Decode(anyFloat, "1e38"));
        Assert.Null(anyFloat.Encode(double.NaN));
        Assert.Null(anyFloat.Encode(double.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => ValueKinds.BoundedNumber(min: double.NaN));
        Assert.Throws<ArgumentException>(() => ValueKinds.BoundedNumber(max: double.PositiveInfinity));
    }

    [Fact]
    public void BoundedNumber_asFloat_normalizes_decoded_values_to_shortest_float_round_trip()
    {
        ValueKind<double> anyFloat = ValueKinds.BoundedNumber(asFloat: true);

        Assert.Equal(100.0, Decode(anyFloat, "100.0000001"));
        Assert.Equal(18.0, Decode(anyFloat, "18.0000001"));
        Assert.Equal(72.3, Decode(anyFloat, "72.3"));
        Assert.Equal(100.0000001, Decode(ValueKinds.BoundedNumber(), "100.0000001"));
    }

    [Fact]
    public void KeyRefusal_with_custom_ErrorCode_preserves_code_and_nested_field_path_through_OpsParser()
    {
        ValueKind<string> fontName = new(
            new JsonObject { ["type"] = "string" },
            element => throw new KeyRefusal(null, "font is not supported", element.GetString(), ["Arial"], ErrorCode.FEATURE_UNSUPPORTED),
            value => JsonValue.Create(value));
        var font = ValueKinds.Object([KeyValuePair.Create<string, ValueKind>("name", fontName)]);
        var style = ValueKinds.Object([KeyValuePair.Create<string, ValueKind>("font", font)]);

        ObjectKind<Holder<int>> root = new("doc", "Doc.");
        DocumentTable<Holder<int>> table = new(root);
        table.Action(new TableAction<Holder<int>>("apply", "Applies style.",
            [Argument.Value("style", "The style.", style)],
            (_, _) => new Effect()));

        CliError error = Assert.Throws<CliError>(() => Table.Parse(table, Json.Parse("""
            {"ops": [{"do": "apply", "args": {"style": {"font": {"name": "BadFont"}}}}]}
            """)));

        Assert.Equal(ErrorCode.FEATURE_UNSUPPORTED, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("BadFont", error.Details["requested"]!.GetValue<string>());
        Assert.Equal(["Arial"], error.Details["available"].Strings());
        Assert.Contains("args.style.font.name", error.Message, StringComparison.Ordinal);
    }
}

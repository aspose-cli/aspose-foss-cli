using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;
using EngineColor = Aspose.Slides.Foss.Drawing.Color;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>The forms and conversions the Slides table shares: ordinals, points, colours, fills and lines.</summary>
internal static class SlidesValues
{
    /// <summary>A position among siblings, from 1.</summary>
    public static ValueKind<string> Ordinal { get; } = ValueKinds.Key("ordinal", "[1-9][0-9]{0,8}");

    public static ValueKind<string> OrdinalNamed(string name) => ValueKinds.Key(name, "[1-9][0-9]{0,8}");

    /// <summary>A list of lengths in points, such as a table's column widths.</summary>
    public static ValueKind<double[]> Lengths { get; } = new(
        new JsonObject { ["type"] = "array", ["minItems"] = 1, ["items"] = new JsonObject { ["type"] = "number", ["exclusiveMinimum"] = 0 } },
        static value => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0
            && value.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.Number && item.GetDouble() > 0 && double.IsFinite(item.GetDouble()))
                ? [.. value.EnumerateArray().Select(static item => item.GetDouble())]
                : throw new FormatException("the value is not a non-empty array of positive numbers"),
        static value => new JsonArray([.. value.Select(static item => (JsonNode)item)]));

    /// <summary>The engine's tri-state flag as a JSON boolean; null when the object inherits it, and null sets it back to inherited.</summary>
    public static ValueKind<NullableBool> Flag { get; } = new(
        new JsonObject { ["type"] = new JsonArray("boolean", "null") },
        static value => value.ValueKind switch
        {
            JsonValueKind.True => NullableBool.True,
            JsonValueKind.False => NullableBool.False,
            JsonValueKind.Null => NullableBool.NotDefined,
            _ => throw new FormatException("the value is not true, false or null"),
        },
        static value => value switch
        {
            NullableBool.True => true,
            NullableBool.False => false,
            _ => null,
        });

    public static string Key(int index) => (index + 1).ToString(CultureInfo.InvariantCulture);

    public static int Index(string key) => int.Parse(key, CultureInfo.InvariantCulture) - 1;

    /// <summary>The item an ordinal names, or none.</summary>
    public static IEnumerable<T> At<T>(IReadOnlyList<T> items, string key) => Index(key) is int index && index < items.Count ? [items[index]] : [];

    /// <summary>The address of the object at a position, or null when there is none.</summary>
    public static string? Address(string segment, int index) => index < 0 ? null : $"{segment}/{Key(index)}";

    // The engine keeps lengths as floats; widening one to a double would show digits the float never had (28.8 as 28.799999237060547).
    public static double Points(float value) => double.Parse(value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>
    /// The rows of a fill under <c>fill.</c>: its type, and its colour when it is a solid RGB one. Setting a colour
    /// makes the fill solid; setting null removes the fill.
    /// </summary>
    public static void AddFill<N, S>(ObjectKind<N> kind, Func<S, IFillFormat> fill) where S : N
    {
        kind.Add(new Row<S, FillType>("fill.fillType", "How the object is filled; NotDefined inherits it.", ValueKinds.Enum<FillType>(), s => fill(s).FillType));
        kind.Add(new Row<S, System.Drawing.Color>("fill.color", "The solid RGB fill colour; null for any other fill, a theme colour too. Setting null removes the fill.", ValueKinds.Color,
            s => fill(s) is { FillType: FillType.Solid } solid ? Color(solid.SolidFillColor) : System.Drawing.Color.Empty)
        {
            Set = (s, value) => SetFill(fill(s), value),
        });
    }

    /// <summary>The rows of a line under <paramref name="prefix"/>: its colour, the same way a fill's is, and its width.</summary>
    public static void AddLine<N, S>(ObjectKind<N> kind, string prefix, Func<S, ILineFormat> line) where S : N
    {
        kind.Add(new Row<S, System.Drawing.Color>($"{prefix}.color", "The solid RGB line colour; null for any other line, a theme colour too. Setting null removes the line.", ValueKinds.Color,
            s => line(s).FillFormat is { FillType: FillType.Solid } solid ? Color(solid.SolidFillColor) : System.Drawing.Color.Empty)
        {
            Set = (s, value) => SetLine(line(s).FillFormat, value),
        });
        kind.Add(new Row<S, double>($"{prefix}.width", "The line width in points; absent when the line is inherited.", ValueKinds.Number,
            s => line(s).IsFormatNotDefined ? double.NaN : Points(line(s).Width))
        {
            Set = (s, value) => line(s).Width = (float)value,
        });
    }

    private static void SetFill(IFillFormat fill, System.Drawing.Color value)
    {
        if (value.IsEmpty)
        {
            fill.FillType = FillType.NoFill;
            return;
        }

        fill.FillType = FillType.Solid;
        fill.SolidFillColor.Color = new EngineColor(255, value.R, value.G, value.B);
    }

    private static void SetLine(ILineFillFormat fill, System.Drawing.Color value)
    {
        if (value.IsEmpty)
        {
            fill.FillType = FillType.NoFill;
            return;
        }

        fill.FillType = FillType.Solid;
        fill.SolidFillColor.Color = new EngineColor(255, value.R, value.G, value.B);
    }

    // The engine reads any colour that is not an RGB one (a theme colour) as black, so only an RGB colour is read.
    private static System.Drawing.Color Color(IColorFormat format) =>
        format.ColorType == ColorType.RGB && format.Color is { } color
            ? System.Drawing.Color.FromArgb(255, color.R, color.G, color.B)
            : System.Drawing.Color.Empty;
}

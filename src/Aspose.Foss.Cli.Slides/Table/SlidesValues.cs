using System.Buffers;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;
using EngineColor = Aspose.Slides.Foss.Drawing.Color;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>The forms and conversions the Slides table shares: points, colours, fills and lines.</summary>
internal static class SlidesValues
{
    // XML 1.0 has no control character but tab, line feed and carriage return, nor U+FFFE and U+FFFF.
    private static readonly SearchValues<char> NotInXml = SearchValues.Create(
        [.. Enumerable.Range(0, 0x20).Select(static code => (char)code).Where(static c => c is not ('\t' or '\n' or '\r')), (char)0xFFFE, (char)0xFFFF]);

    /// <summary>Text the engine can save: any string without characters XML 1.0 forbids.</summary>
    public static ValueKind<string> Text { get; } = new(
        new JsonObject { ["type"] = "string" },
        static value => Savable(ValueKinds.Text.Decode(value)),
        static value => value);

    /// <summary>Non-empty text the engine can save, for font names.</summary>
    public static ValueKind<string> NonEmptyText { get; } = new(
        ValueKinds.NonEmptyText.Schema,
        static value => Savable(ValueKinds.NonEmptyText.Decode(value)),
        static value => value);

    // The engine converts points to 32-bit EMUs (12,700 per point; max 169,093.2 pt) and degrees to 60,000ths (max 35,791.39 deg).
    private const double MaxEmuPoints = 169093;

    /// <summary>A shape coordinate in points, within the engine's non-clamping 32-bit EMU range.</summary>
    public static ValueKind<double> Coordinate { get; } = ValueKinds.BoundedNumber(min: -MaxEmuPoints, max: MaxEmuPoints, asFloat: true);

    /// <summary>A non-negative shape dimension in points, within the engine's non-clamping 32-bit EMU range.</summary>
    public static ValueKind<double> Size { get; } = ValueKinds.BoundedNumber(min: 0, max: MaxEmuPoints, asFloat: true);

    /// <summary>A strictly positive table track size in points, within the engine's non-clamping 32-bit EMU range.</summary>
    public static ValueKind<double> PositiveSize { get; } = ValueKinds.BoundedNumber(min: 0, max: MaxEmuPoints, exclusiveMin: true, asFloat: true);

    /// <summary>A shape rotation in degrees, within the engine's non-clamping 32-bit 60,000th-degree range.</summary>
    public static ValueKind<double> Rotation { get; } = ValueKinds.BoundedNumber(min: -35791, max: 35791, asFloat: true);

    /// <summary>DrawingML <c>ST_LineWidth</c> range in points (0 to 20,116,800 EMU = 0 to 1,584 pt).</summary>
    public static ValueKind<double> LineWidth { get; } = ValueKinds.BoundedNumber(min: 0, max: 1584, asFloat: true);

    /// <summary>DrawingML <c>ST_TextMargin</c> range in points (0 to 51,206,400 EMU = 0 to 4,032 pt).</summary>
    public static ValueKind<double> Margin { get; } = ValueKinds.BoundedNumber(min: 0, max: 4032, asFloat: true);

    /// <summary>DrawingML <c>ST_TextIndent</c> range in points (-51,206,400 to 51,206,400 EMU = -4,032 to 4,032 pt).</summary>
    public static ValueKind<double> Indent { get; } = ValueKinds.BoundedNumber(min: -4032, max: 4032, asFloat: true);

    /// <summary>DrawingML paragraph spacing: -1,584 to 0 points (<c>ST_TextSpacingPoint</c>) or 0 to 13,200 percent (<c>ST_TextSpacingPercent</c>).</summary>
    public static ValueKind<double> Spacing { get; } = ValueKinds.BoundedNumber(min: -1584, max: 13200, asFloat: true);

    /// <summary>DrawingML <c>ST_TextFontSize</c> range in points (100 to 400000 hundredths of a point).</summary>
    public static ValueKind<double> FontHeight { get; } = ValueKinds.BoundedNumber(min: 1, max: 4000, asFloat: true);

    /// <summary>A single Unicode character, for bullet symbols.</summary>
    public static ValueKind<string> SingleCharacter { get; } = new(
        new JsonObject { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 1 },
        static value => value.ValueKind == JsonValueKind.String
            && value.GetString() is { } text
            && ((text.Length == 1 && !char.IsSurrogate(text[0])) || (text.Length == 2 && char.IsSurrogatePair(text, 0)))
            ? Savable(text)
            : throw new FormatException("the value must be a single character"),
        static value => string.IsNullOrEmpty(value) ? null : value);

    /// <summary>Text of a single line, with no carriage return or line feed.</summary>
    public static ValueKind<string> SingleLineText { get; } = new(
        new JsonObject { ["type"] = "string", ["pattern"] = @"^[^\r\n]*$" },
        static value =>
        {
            string text = Text.Decode(value);
            return text.AsSpan().ContainsAny('\r', '\n')
                ? throw new FormatException("the value must be a single line without line breaks")
                : text;
        },
        static value => value);

    private static string Savable(string text)
    {
        int at = text.AsSpan().IndexOfAny(NotInXml);
        return at >= 0
            ? throw new KeyRefusal(null,
                $"the text holds U+{(int)text[at]:X4} at position {at}, which the engine cannot save: a presentation is XML, which has no control character but tab, line feed and carriage return, nor U+FFFE or U+FFFF",
                code: ErrorCode.FEATURE_UNSUPPORTED)
            : text;
    }

    /// <summary>A list of lengths in points, such as a table's column widths.</summary>
    public static ValueKind<double[]> Lengths { get; } = new(
        new JsonObject { ["type"] = "array", ["minItems"] = 1, ["items"] = PositiveSize.Schema.DeepClone() },
        static value =>
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("the value is not a non-empty array of positive numbers");
            }

            double[] lengths = [.. value.EnumerateArray().Select(PositiveSize.Decode)];
            return lengths.Length > 0 ? lengths : throw new FormatException("the value is not a non-empty array of positive numbers");
        },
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

    // The engine keeps lengths as floats; widening one to a double would show digits the float never had (28.8 as 28.799999237060547).
    public static double Points(float value) => double.Parse(value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>
    /// The rows of a fill under <c>fill.</c>: its type, and its colour when it is a solid RGB one. Setting a colour
    /// makes the fill solid; setting null removes the fill.
    /// </summary>
    /// <param name="refuse">Throws, before the fill changes, where the engine would write the new fill to a place a reader drops.</param>
    public static void AddFill<N, S>(ObjectKind<N> kind, Func<S, IFillFormat> fill, Action<S, System.Drawing.Color>? refuse = null) where S : N
    {
        kind.Add(new Row<S, FillType>("fill.fillType", "How the object is filled; NotDefined inherits it.", ValueKinds.Enum<FillType>(), s => fill(s).FillType));
        kind.Add(new Row<S, System.Drawing.Color>("fill.color", "The solid RGB fill colour; null for any other fill, a theme colour too. Setting null removes the fill.", ValueKinds.Color,
            s => fill(s) is { FillType: FillType.Solid } solid ? Color(solid.SolidFillColor) : System.Drawing.Color.Empty)
        {
            Set = (s, value) =>
            {
                refuse?.Invoke(s, value);
                SetFill(fill(s), value);
            },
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
        kind.Add(new Row<S, double>($"{prefix}.width", "The line width in points, 0 to 1584; absent when the line is inherited.", LineWidth,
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

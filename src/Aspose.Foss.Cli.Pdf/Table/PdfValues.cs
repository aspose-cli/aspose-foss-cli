using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The written forms only the PDF table uses.</summary>
internal static class PdfValues
{
    /// <summary>A positive finite number, such as a page or image dimension.</summary>
    public static ValueKind<double> PositiveNumber { get; } = ValueKinds.BoundedNumber(min: 0, exclusiveMin: true);

    /// <summary>A rectangle written "left bottom right top" in points, the form a search hit's rect has.</summary>
    public static ValueKind<Rectangle?> Rectangle { get; } = new(
        new JsonObject { ["type"] = "string", ["pattern"] = @"^\S+ \S+ \S+ \S+$" },
        static written => ParseRectangle(written) ?? throw new FormatException(
            $"{written.GetRawText()} is not a rectangle written \"left bottom right top\", with right above left and top above bottom"),
        static rectangle => Corners(rectangle));

    /// <summary>A list of texts, in the engine's order.</summary>
    public static ValueKind<IReadOnlyList<string>> Texts { get; } = new(
        new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        static written => throw new FormatException("a list is only read"),
        static texts => new JsonArray([.. texts.Select(static text => (JsonNode)text)]));

    /// <summary>A whole number that the engine may not have, such as the page a bookmark leads to.</summary>
    public static ValueKind<int?> OptionalInteger { get; } = new(
        new JsonObject { ["type"] = "integer" },
        static written => written.TryGetInt32(out int number) ? number : throw new FormatException($"{written.GetRawText()} is not a whole number"),
        static number => number);

    /// <summary>A moment written in ISO 8601, such as 2026-12-08T09:11:53Z.</summary>
    public static ValueKind<DateTime> Moment { get; } = new(
        new JsonObject { ["type"] = "string", ["format"] = "date-time" },
        static written => throw new FormatException("a moment is only read"),
        static moment => moment.ToString("yyyy-MM-dd'T'HH:mm:ssK", CultureInfo.InvariantCulture));

    /// <summary>Written "left bottom right top", in points, without the digits that only calculating with the page's size leaves.</summary>
    public static string? Corners(Rectangle? rectangle) => rectangle is null
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"{rectangle.LLX:0.######} {rectangle.LLY:0.######} {rectangle.URX:0.######} {rectangle.URY:0.######}");

    // Disallow whitespace inside a split token so embedded tabs or newlines fail per the ^\S+ \S+ \S+ \S+$ schema.
    private const NumberStyles Coordinate = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;

    private static Rectangle? ParseRectangle(JsonElement written)
    {
        if (written.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string[] parts = written.GetString()!.Split(' ');
        double[] numbers = [.. parts.Select(static part => double.TryParse(part, Coordinate, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number) ? number : double.NaN)];
        return numbers is [var left, var bottom, var right, var top] && right > left && top > bottom
            ? new Rectangle(left, bottom, right, top)
            : null;
    }
}

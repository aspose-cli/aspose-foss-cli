using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>
/// The members of the engine's <see cref="Style"/> a caller sets: each is a row of the <c>style</c> kind
/// and a key of the style <c>apply_style</c> takes.
/// </summary>
internal static class CellStyles
{
    public static IReadOnlyList<StyleMember> Members { get; } =
    [
        Member("font.name", "The font's name.", ValueKinds.Text, static s => s.Font.Name, static (s, v) => s.Font.Name = v),
        Member("font.size", "The font's size, in points.", ValueKinds.Number, static s => s.Font.Size, static (s, v) => s.Font.Size = v),
        Member("font.isBold", "Whether the font is bold.", ValueKinds.Boolean, static s => s.Font.IsBold, static (s, v) => s.Font.IsBold = v),
        Member("font.isItalic", "Whether the font is italic.", ValueKinds.Boolean, static s => s.Font.IsItalic, static (s, v) => s.Font.IsItalic = v),
        // The engine saves every other underline as Single.
        Member("font.underline", "The font's underline.", ValueKinds.Enum(FontUnderlineType.None, FontUnderlineType.Single, FontUnderlineType.Double, FontUnderlineType.Accounting, FontUnderlineType.DoubleAccounting), static s => s.Font.Underline, static (s, v) => s.Font.Underline = v),
        Member("font.isStrikeout", "Whether the font is struck out.", ValueKinds.Boolean, static s => s.Font.IsStrikeout, static (s, v) => s.Font.IsStrikeout = v),
        Member("font.color", "The font's color; null for the automatic one.", CellsForms.Color, static s => s.Font.Color, static (s, v) => s.Font.Color = v),
        Member("pattern", "The fill's pattern; Solid fills the cell with foregroundColor.", ValueKinds.Enum<FillPattern>(), static s => s.Pattern, static (s, v) => s.Pattern = v),
        Member("foregroundColor", "The fill's color, which shows under a pattern other than None.", CellsForms.Color, static s => s.ForegroundColor, static (s, v) => s.ForegroundColor = v),
        Member("backgroundColor", "The color behind a pattern's lines.", CellsForms.Color, static s => s.BackgroundColor, static (s, v) => s.BackgroundColor = v),
        Member("numberFormat", "The number format, such as 0.00, #,##0 or yyyy-mm-dd; General for none.", ValueKinds.Text, static s => s.NumberFormat, static (s, v) => s.NumberFormat = v),
        Member("horizontalAlignment", "The horizontal alignment.", ValueKinds.Enum<HorizontalAlignmentType>(), static s => s.HorizontalAlignment, static (s, v) => s.HorizontalAlignment = v),
        Member("verticalAlignment", "The vertical alignment.", ValueKinds.Enum<VerticalAlignmentType>(), static s => s.VerticalAlignment, static (s, v) => s.VerticalAlignment = v),
        Member("wrapText", "Whether text wraps onto more lines within the cell.", ValueKinds.Boolean, static s => s.WrapText, static (s, v) => s.WrapText = v),
        Member("indentLevel", "The indent, 0 to 250.", ValueKinds.Integer, static s => s.IndentLevel, static (s, v) => s.IndentLevel = v),
        Member("textRotation", "The text's angle in degrees, 0 to 180 (91 to 180 turn it downward), or 255 for letters stacked vertically.", ValueKinds.Integer, static s => s.TextRotation, static (s, v) => s.TextRotation = v),
        Member("shrinkToFit", "Whether the text shrinks to fit the cell's width.", ValueKinds.Boolean, static s => s.ShrinkToFit, static (s, v) => s.ShrinkToFit = v),
        Member("isLocked", "Whether the cell cannot be changed while its sheet is protected.", ValueKinds.Boolean, static s => s.IsLocked, static (s, v) => s.IsLocked = v),
        Member("isHidden", "Whether the cell's formula is hidden while its sheet is protected.", ValueKinds.Boolean, static s => s.IsHidden, static (s, v) => s.IsHidden = v),
        .. Border("left", static b => b.Left),
        .. Border("right", static b => b.Right),
        .. Border("top", static b => b.Top),
        .. Border("bottom", static b => b.Bottom),
        .. Border("diagonal", static b => b.Diagonal),
        Member("borders.diagonalUp", "Whether the diagonal border runs from bottom left to top right.", ValueKinds.Boolean, static s => s.Borders.DiagonalUp, static (s, v) => s.Borders.DiagonalUp = v),
        Member("borders.diagonalDown", "Whether the diagonal border runs from top left to bottom right.", ValueKinds.Boolean, static s => s.Borders.DiagonalDown, static (s, v) => s.Borders.DiagonalDown = v),
    ];

    /// <summary>An object whose keys are rows of the style kind, at least one, each in its row's form.</summary>
    public static ValueKind<IReadOnlyList<Action<Style>>> Settings { get; } = new(
        new JsonObject
        {
            ["type"] = "object",
            ["minProperties"] = 1,
            ["properties"] = new JsonObject(Members.Select(static member => KeyValuePair.Create(member.Name, (JsonNode?)member.Schema.DeepClone()))),
            ["additionalProperties"] = false,
        },
        static written =>
        {
            if (written.ValueKind != JsonValueKind.Object || !written.EnumerateObject().Any())
            {
                throw new FormatException("style is an object of at least one row of the style kind");
            }

            List<Action<Style>> settings = [];
            HashSet<string> seen = [];
            foreach (JsonProperty property in written.EnumerateObject())
            {
                StyleMember member = Members.FirstOrDefault(candidate => candidate.Name == property.Name)
                    ?? throw new FormatException($"'{property.Name}' is no row of the style kind; the rows are {string.Join(", ", Members.Select(static candidate => candidate.Name))}");
                settings.Add(seen.Add(property.Name) ? member.Decode(property.Value) : throw new FormatException($"'{property.Name}' is written twice"));
            }

            return settings;
        },
        static _ => null);

    private static StyleMember<V> Member<V>(string name, string help, ValueKind<V> kind, Func<Style, V> get, Action<Style, V> set) => new(name, help, kind, get, set);

    private static StyleMember[] Border(string side, Func<Borders, Border> border) =>
    [
        Member($"borders.{side}.lineStyle", $"The {side} border's line; None for no border.", ValueKinds.Enum<BorderStyleType>(), s => border(s.Borders).LineStyle, (s, v) => border(s.Borders).LineStyle = v),
        Member($"borders.{side}.color", $"The {side} border's color; null for the automatic one.", CellsForms.Color, s => border(s.Borders).Color, (s, v) => border(s.Borders).Color = v),
    ];
}

/// <summary>One member of the engine's <see cref="Style"/>.</summary>
internal abstract class StyleMember
{
    public abstract string Name { get; }

    public abstract JsonObject Schema { get; }

    /// <summary>Adds the member as a row of a cell's style: read from the cell's style, set on a copy that is set back.</summary>
    public abstract void AddTo(ObjectKind<SheetCell> style);

    /// <exception cref="FormatException">The value is not in the member's form.</exception>
    public abstract Action<Style> Decode(JsonElement written);
}

internal sealed class StyleMember<V>(string name, string help, ValueKind<V> kind, Func<Style, V> get, Action<Style, V> set) : StyleMember
{
    public override string Name => name;

    public override JsonObject Schema => kind.Schema;

    public override void AddTo(ObjectKind<SheetCell> style) => style.Add(new Row<SheetCell, V>(name, help, kind, found => get(found.Cell.GetStyle()))
    {
        Set = (found, value) =>
        {
            Style copy = found.Cell.GetStyle();
            set(copy, value);
            found.Cell.SetStyle(copy);
        },
    });

    public override Action<Style> Decode(JsonElement written)
    {
        V value = kind.Decode(written);
        return target => set(target, value);
    }
}

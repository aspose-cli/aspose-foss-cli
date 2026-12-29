using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>Where the position changes of a text's paragraphs are counted: an engine object that lasts, and a line of it.</summary>
internal sealed record TextHolder(object Owner, string Line);

/// <summary>
/// A paragraph of a text frame by its position. The engine makes a new paragraph object on every read, so
/// the table keeps the frame and the position instead; replacing the whole text makes the handle stale.
/// </summary>
/// <param name="Version">Where the holder's position changes stood when the handle was made; no part of equality.</param>
internal sealed record TextParagraph(ITextFrame Frame, int Index, TextHolder Holder, int Version)
{
    public IParagraph Engine => Frame.Paragraphs[Index];

    public bool Equals(TextParagraph? other) => other is not null && Holder == other.Holder && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Holder, Index);
}

/// <summary>A run of a paragraph by its position, for the same reason.</summary>
internal sealed record TextRun(TextParagraph Paragraph, int Index)
{
    public IPortion Engine => Paragraph.Engine.Portions[Index];
}

/// <summary>The text of shapes, table cells and notes: paragraphs and their runs.</summary>
internal static class TextKinds
{
    // The engine writes a Latin font, an East Asian font or a fill new to a run at the end of its a:rPr, a fill before an
    // a:ln or the text's effects, not at the place the DrawingML schema gives it. PowerPoint then drops the element out of
    // order, the new one or the outline, while the engine reads the new one back as set; so a change is refused where that
    // would happen. One that replaces an element of its own kind keeps that element's place. The engine does not show a
    // hyperlink, a highlight, an underline that follows the text, right-to-left text or an extension list, so those are not
    // checked (and the highlight's getter would write one).
    private const string WhatWorks = "if an earlier row or op of this batch gave the run what stands in the way, set fill.color, then latinFont, " +
        "then eastAsianFont instead; if the run had it when the file was opened, no order helps: ask the user to make this change in PowerPoint";

    public static ObjectKind<TextParagraph> Paragraph()
    {
        ObjectKind<TextParagraph> kind = new("paragraph", "A paragraph of a shape's, a table cell's or the notes' text.");
        // The engine's paragraph text setter keeps the value in memory only; a run's text is written.
        kind.Add(new Row<TextParagraph, string>("text", "The paragraph's text; change it through its runs.", ValueKinds.Text, p => p.Engine.Text));
        kind.Add(Format("alignment", "The horizontal alignment; NotDefined inherits it.", Alignments, f => f.Alignment, (f, v) => f.Alignment = v));
        kind.Add(Format("depth", "The outline level, from 0 to 8.", ValueKinds.BoundedInteger(0, 8), f => f.Depth, (f, v) => f.Depth = v));
        kind.Add(Format("bullet.type", "The kind of bullet; NotDefined inherits it.", Bullets, f => f.Bullet.Type, (f, v) => f.Bullet.Type = v));
        kind.Add(Format("bullet.char", "The bullet character of a Symbol bullet.", SlidesValues.SingleCharacter, f => f.Bullet.Char, (f, v) => f.Bullet.Char = v));
        kind.Add(Format("marginLeft", "The left margin in points, 0 to 4032.", SlidesValues.Margin, f => SlidesValues.Points(f.MarginLeft), (f, v) => f.MarginLeft = (float)v));
        kind.Add(Format("indent", "The first line's indent in points, -4032 to 4032.", SlidesValues.Indent, f => SlidesValues.Points(f.Indent), (f, v) => f.Indent = (float)v));
        kind.Add(Format("spaceBefore", "The space before the paragraph: positive (0 to 13200) for percent of line height, negative (-1584 to 0) for points.", SlidesValues.Spacing, f => SlidesValues.Points(f.SpaceBefore), (f, v) => f.SpaceBefore = (float)v));
        kind.Add(Format("spaceAfter", "The space after the paragraph: positive (0 to 13200) for percent of line height, negative (-1584 to 0) for points.", SlidesValues.Spacing, f => SlidesValues.Points(f.SpaceAfter), (f, v) => f.SpaceAfter = (float)v));
        return kind;
    }

    public static ObjectKind<TextRun> Run()
    {
        ObjectKind<TextRun> kind = new("run", "A run of text in one format.");
        kind.Add(new Row<TextRun, string>("text", "The run's text.", SlidesValues.SingleLineText, r => r.Engine.Text) { Set = (r, v) => r.Engine.Text = v });
        kind.Add(Character("latinFont", "The Latin font's name; absent when inherited.", SlidesValues.NonEmptyText, f => f.LatinFont?.FontName!, SetLatinFont));
        kind.Add(Character("eastAsianFont", "The East Asian font's name; absent when inherited.", SlidesValues.NonEmptyText, f => f.EastAsianFont?.FontName!, SetEastAsianFont));
        kind.Add(Character("fontHeight", "The font size in points, 1 to 4000; absent when inherited.", SlidesValues.FontHeight, f => SlidesValues.Points(f.FontHeight), (f, v) => f.FontHeight = (float)v));
        kind.Add(Character("fontBold", "Bold; absent when inherited, and null inherits it again.", SlidesValues.Flag, f => f.FontBold, (f, v) => f.FontBold = v));
        kind.Add(Character("fontItalic", "Italic; absent when inherited, and null inherits it again.", SlidesValues.Flag, f => f.FontItalic, (f, v) => f.FontItalic = v));
        kind.Add(Character("fontUnderline", "The underline; NotDefined inherits it.", Underlines, f => f.FontUnderline, (f, v) => f.FontUnderline = v));
        SlidesValues.AddFill<TextRun, TextRun>(kind, r => r.Engine.PortionFormat!.FillFormat!, (r, color) => RefuseMisplacedFill(r.Engine.PortionFormat!, color));
        return kind;
    }

    /// <summary>The paragraphs below an object whose text frame <paramref name="frame"/> gives, null when it has none.</summary>
    public static Locator<P, TextParagraph> Paragraphs<P>(Func<P, ITextFrame?> frame, Func<P, TextHolder> holder) =>
        Locators.ByPosition<P, TextParagraph>(
            "paragraph",
            owner => frame(owner)?.Paragraphs.Count ?? 0,
            (owner, index) =>
            {
                TextHolder at = holder(owner);
                return new TextParagraph(frame(owner)!, index, at, Positions.Of(at.Owner).VersionOf(at.Line));
            },
            (owner, paragraph) => Current(paragraph));

    /// <summary>Records that a text was replaced as a whole: the paragraphs taken from it before name other ones now.</summary>
    public static void Replaced(TextHolder holder) => Positions.Of(holder.Owner).Changed(holder.Line, 0, "replaces the whole text that held");

    public static Adder<P, TextParagraph> AddParagraph<P>(Func<P, ITextFrame?> frame, Func<P, TextHolder> holder) => new(
        "paragraph",
        "Appends a paragraph with one run of text.",
        [Argument.Value("text", "The paragraph's text.", SlidesValues.SingleLineText)],
        (owner, args) =>
        {
            ITextFrame text = frame(owner)!;
            var paragraph = new Aspose.Slides.Foss.Paragraph();
            paragraph.Portions.Add(new Portion(args.Get<string>("text")));
            text.Paragraphs.Add(paragraph);
            TextHolder at = holder(owner);
            return new TextParagraph(text, text.Paragraphs.Count - 1, at, Positions.Of(at.Owner).VersionOf(at.Line));
        })
    {
        When = owner => frame(owner) is not null,
    };

    public static Locator<TextParagraph, TextRun> Runs() => Locators.ByPosition<TextParagraph, TextRun>(
        "run",
        paragraph => paragraph.Engine.Portions.Count,
        (paragraph, index) => new TextRun(paragraph, index),
        (paragraph, run) => run.Index);

    private static int Current(TextParagraph paragraph)
    {
        Positions.Of(paragraph.Holder.Owner).Check(paragraph.Version, paragraph.Holder.Line, paragraph.Index, "paragraph");
        return paragraph.Index;
    }

    private static Row<TextParagraph, V> Format<V>(string name, string help, ValueKind<V> value, Func<IParagraphFormat, V> get, Action<IParagraphFormat, V> set) =>
        new(name, help, value, p => get(p.Engine.ParagraphFormat)) { Set = (p, v) => set(p.Engine.ParagraphFormat, v) };

    private static Row<TextRun, V> Character<V>(string name, string help, ValueKind<V> value, Func<IBasePortionFormat, V> get, Action<IBasePortionFormat, V> set) =>
        new(name, help, value, r => get(r.Engine.PortionFormat!)) { Set = (r, v) => set(r.Engine.PortionFormat!, v) };

    private static void SetLatinFont(IBasePortionFormat format, string name)
    {
        if (format.LatinFont is null && (format.EastAsianFont ?? format.ComplexScriptFont ?? format.SymbolFont) is not null)
        {
            throw Misplaced("the run has an East Asian, complex-script or symbol font but no Latin font, so the engine would write the new Latin font after them");
        }

        format.LatinFont = new FontData(name);
    }

    private static void SetEastAsianFont(IBasePortionFormat format, string name)
    {
        if (format.EastAsianFont is null && (format.ComplexScriptFont ?? format.SymbolFont) is not null)
        {
            throw Misplaced("the run has a complex-script or symbol font but no East Asian font, so the engine would write the new East Asian font after it");
        }

        format.EastAsianFont = new FontData(name);
    }

    private static void RefuseMisplacedFill(IBasePortionFormat format, System.Drawing.Color color)
    {
        FillType to = color.IsEmpty ? FillType.NoFill : FillType.Solid;
        // Before the text's effects the new fill stands where it belongs; before an outline, or at the end after a font or
        // an underline of its own, it does not.
        bool misplaced = !format.LineFormat!.IsFormatNotDefined
            || (format.EffectFormat!.IsNoEffects
                && ((format.LatinFont ?? format.EastAsianFont ?? format.ComplexScriptFont ?? format.SymbolFont) is not null
                    || format.IsHardUnderlineLine == NullableBool.True
                    || format.IsHardUnderlineFill == NullableBool.True));
        if (format.FillFormat!.FillType != to && misplaced)
        {
            throw Misplaced($"the run has a text outline, or a font or an underline line or fill of its own and no text effects, and its fill.fillType is not {to} yet, so the engine would write the new fill out of order among them");
        }
    }

    private static readonly ValueKind<TextAlignment> Alignments = ValueKinds.Enum(
        TextAlignment.NotDefined, TextAlignment.Left, TextAlignment.Center, TextAlignment.Right, TextAlignment.Justify, TextAlignment.JustifyLow,
        TextAlignment.Distributed);

    // No Picture: the engine writes an empty a:buBlip, which PowerPoint cannot open, and the CLI has no way to give the picture.
    private static readonly ValueKind<BulletType> Bullets = ValueKinds.Enum(BulletType.NotDefined, BulletType.None, BulletType.Symbol, BulletType.Numbered);

    private static readonly ValueKind<TextUnderlineType> Underlines = ValueKinds.Enum(
        TextUnderlineType.NotDefined, TextUnderlineType.None, TextUnderlineType.Words, TextUnderlineType.Single, TextUnderlineType.Double,
        TextUnderlineType.Heavy, TextUnderlineType.Dotted, TextUnderlineType.HeavyDotted, TextUnderlineType.Dashed, TextUnderlineType.HeavyDashed,
        TextUnderlineType.LongDashed, TextUnderlineType.HeavyLongDashed, TextUnderlineType.DotDash, TextUnderlineType.HeavyDotDash,
        TextUnderlineType.DotDotDash, TextUnderlineType.HeavyDotDotDash, TextUnderlineType.Wavy, TextUnderlineType.HeavyWavy, TextUnderlineType.DoubleWavy);

    private static CliError Misplaced(string why) => new(ErrorCode.FEATURE_UNSUPPORTED,
        $"{why}, and PowerPoint drops what stands out of the schema's order when it opens the file, though this CLI reads it back as set; {WhatWorks}");
}

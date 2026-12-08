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
    public static ObjectKind<TextParagraph> Paragraph()
    {
        ObjectKind<TextParagraph> kind = new("paragraph", "A paragraph of a shape's, a table cell's or the notes' text.");
        // The engine's paragraph text setter keeps the value in memory only; a run's text is written.
        kind.Add(new Row<TextParagraph, string>("text", "The paragraph's text; change it through its runs.", ValueKinds.Text, p => p.Engine.Text));
        kind.Add(Format("alignment", "The horizontal alignment; NotDefined inherits it.", ValueKinds.Enum<TextAlignment>(), f => f.Alignment, (f, v) => f.Alignment = v));
        kind.Add(Format("depth", "The outline level, from 0.", ValueKinds.Integer, f => f.Depth, (f, v) => f.Depth = v));
        kind.Add(Format("bullet.type", "The kind of bullet; NotDefined inherits it.", ValueKinds.Enum<BulletType>(), f => f.Bullet.Type, (f, v) => f.Bullet.Type = v));
        kind.Add(Format("bullet.char", "The bullet character of a Symbol bullet.", ValueKinds.Text, f => f.Bullet.Char, (f, v) => f.Bullet.Char = v));
        kind.Add(Format("marginLeft", "The left margin in points.", ValueKinds.Number, f => SlidesValues.Points(f.MarginLeft), (f, v) => f.MarginLeft = (float)v));
        kind.Add(Format("indent", "The first line's indent in points.", ValueKinds.Number, f => SlidesValues.Points(f.Indent), (f, v) => f.Indent = (float)v));
        kind.Add(Format("spaceBefore", "The space before the paragraph.", ValueKinds.Number, f => SlidesValues.Points(f.SpaceBefore), (f, v) => f.SpaceBefore = (float)v));
        kind.Add(Format("spaceAfter", "The space after the paragraph.", ValueKinds.Number, f => SlidesValues.Points(f.SpaceAfter), (f, v) => f.SpaceAfter = (float)v));
        return kind;
    }

    public static ObjectKind<TextRun> Run()
    {
        ObjectKind<TextRun> kind = new("run", "A run of text in one format.");
        kind.Add(new Row<TextRun, string>("text", "The run's text.", ValueKinds.Text, r => r.Engine.Text) { Set = (r, v) => r.Engine.Text = v });
        kind.Add(Character("latinFont", "The Latin font's name; absent when inherited.", ValueKinds.Text, f => f.LatinFont?.FontName!, (f, v) => f.LatinFont = new FontData(v)));
        kind.Add(Character("eastAsianFont", "The East Asian font's name; absent when inherited.", ValueKinds.Text, f => f.EastAsianFont?.FontName!, (f, v) => f.EastAsianFont = new FontData(v)));
        kind.Add(Character("fontHeight", "The font size in points; absent when inherited.", ValueKinds.Number, f => SlidesValues.Points(f.FontHeight), (f, v) => f.FontHeight = (float)v));
        kind.Add(Character("fontBold", "Bold; absent when inherited, and null inherits it again.", SlidesValues.Flag, f => f.FontBold, (f, v) => f.FontBold = v));
        kind.Add(Character("fontItalic", "Italic; absent when inherited, and null inherits it again.", SlidesValues.Flag, f => f.FontItalic, (f, v) => f.FontItalic = v));
        kind.Add(Character("fontUnderline", "The underline; NotDefined inherits it.", ValueKinds.Enum<TextUnderlineType>(), f => f.FontUnderline, (f, v) => f.FontUnderline = v));
        SlidesValues.AddFill<TextRun, TextRun>(kind, r => r.Engine.PortionFormat!.FillFormat!);
        return kind;
    }

    /// <summary>The paragraphs below an object whose text frame <paramref name="frame"/> gives, null when it has none.</summary>
    public static Locator<P, TextParagraph> Paragraphs<P>(Func<P, ITextFrame?> frame, Func<P, TextHolder> holder) => new(
        "paragraph",
        [SlidesValues.Ordinal],
        (owner, paragraph) => [Key(paragraph)],
        (owner, key) => SlidesValues.At(All(frame(owner), holder(owner)), key[0]))
    {
        List = owner => All(frame(owner), holder(owner)),
    };

    /// <summary>Records that a text was replaced as a whole: the paragraphs taken from it before name other ones now.</summary>
    public static void Replaced(TextHolder holder) => Positions.Of(holder.Owner).Changed(holder.Line, 0, "replaces the whole text that held");

    public static Adder<P, TextParagraph> AddParagraph<P>(Func<P, ITextFrame?> frame, Func<P, TextHolder> holder) => new(
        "paragraph",
        "Appends a paragraph with one run of text.",
        [Argument.Value("text", "The paragraph's text.", ValueKinds.Text)],
        (owner, args) =>
        {
            ITextFrame text = frame(owner)!;
            text.Paragraphs.Add(new Aspose.Slides.Foss.Paragraph { Text = args.Get<string>("text") });
            TextHolder at = holder(owner);
            return new TextParagraph(text, text.Paragraphs.Count - 1, at, Positions.Of(at.Owner).Version);
        })
    {
        When = owner => frame(owner) is not null,
    };

    public static Locator<TextParagraph, TextRun> Runs() => new(
        "run",
        [SlidesValues.Ordinal],
        (paragraph, run) => [SlidesValues.Key(run.Index)],
        (paragraph, key) => SlidesValues.At(All(paragraph), key[0]))
    {
        List = All,
    };

    private static string Key(TextParagraph paragraph)
    {
        Positions.Of(paragraph.Holder.Owner).Check(paragraph.Version, paragraph.Holder.Line, paragraph.Index, "paragraph");
        return SlidesValues.Key(paragraph.Index);
    }

    private static List<TextParagraph> All(ITextFrame? frame, TextHolder holder) => frame is null
        ? []
        : [.. Enumerable.Range(0, frame.Paragraphs.Count).Select(index => new TextParagraph(frame, index, holder, Positions.Of(holder.Owner).Version))];

    private static List<TextRun> All(TextParagraph paragraph) =>
        [.. Enumerable.Range(0, paragraph.Engine.Portions.Count).Select(index => new TextRun(paragraph, index))];

    private static Row<TextParagraph, V> Format<V>(string name, string help, ValueKind<V> value, Func<IParagraphFormat, V> get, Action<IParagraphFormat, V> set) =>
        new(name, help, value, p => get(p.Engine.ParagraphFormat)) { Set = (p, v) => set(p.Engine.ParagraphFormat, v) };

    private static Row<TextRun, V> Character<V>(string name, string help, ValueKind<V> value, Func<IBasePortionFormat, V> get, Action<IBasePortionFormat, V> set) =>
        new(name, help, value, r => get(r.Engine.PortionFormat!)) { Set = (r, v) => set(r.Engine.PortionFormat!, v) };
}

using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>The presentation, its slides, layouts and masters. The engine gives slides and layouts no usable id, so all three are named by position.</summary>
internal static class SlideKinds
{
    public static ObjectKind<Presentation> Presentation()
    {
        ObjectKind<Presentation> kind = new("presentation", "The presentation and its document properties.");
        kind.Add(new Row<Presentation, int>("slideCount", "The number of slides.", ValueKinds.Integer, p => p.Slides.Count));
        kind.Add(Property("title", "The title.", d => d.Title, (d, v) => d.Title = v));
        kind.Add(Property("subject", "The subject.", d => d.Subject, (d, v) => d.Subject = v));
        kind.Add(Property("author", "The author.", d => d.Author, (d, v) => d.Author = v));
        kind.Add(Property("keywords", "The keywords.", d => d.Keywords, (d, v) => d.Keywords = v));
        kind.Add(Property("comments", "The comments of the document properties.", d => d.Comments, (d, v) => d.Comments = v));
        kind.Add(Property("category", "The category.", d => d.Category, (d, v) => d.Category = v));
        kind.Add(Property("company", "The company.", d => d.Company, (d, v) => d.Company = v));
        kind.Add(Property("manager", "The manager.", d => d.Manager, (d, v) => d.Manager = v));
        return kind;
    }

    public static ObjectKind<ISlide> Slide()
    {
        ObjectKind<ISlide> kind = new("slide", "A slide.");
        kind.Add(new Row<ISlide, string>("name", "The slide's name.", ValueKinds.Text, s => s.Name) { Set = (s, v) => s.Name = v });
        kind.Add(new Row<ISlide, bool>("hidden", "Whether the slide is left out of the show.", ValueKinds.Boolean, s => s.Hidden) { Set = (s, v) => s.Hidden = v });
        kind.Add(new Row<ISlide, string>("layout", "The address of the layout the slide follows.", ValueKinds.Text,
            s => $"layout/{SlidesValues.Key(s.Presentation!.LayoutSlides.ToList().IndexOf(s.LayoutSlide!))}")
        {
            When = s => s.LayoutSlide is not null,
        });
        return kind;
    }

    // The engine reads every layout's and master's name as empty, its type as Custom and its shapes as none:
    // a layout is known by its position only, which a slide's layout row gives.
    public static ObjectKind<ILayoutSlide> Layout() => new("layout", "A layout slide, read only; the engine reads none of its properties.");

    public static ObjectKind<IMasterSlide> Master()
    {
        ObjectKind<IMasterSlide> kind = new("master", "A master slide, read only.");
        kind.Add(new Row<IMasterSlide, int>("layoutCount", "The number of layouts of the master.", ValueKinds.Integer, m => m.LayoutSlides.Count()));
        return kind;
    }

    public static Locator<Presentation, ISlide> Slides() => new(
        "slide",
        [SlidesValues.Ordinal],
        (p, s) => [SlidesValues.Key(p.Slides.IndexOf(s))],
        (p, key) => SlidesValues.At(p.Slides.ToList(), key[0]))
    {
        List = p => p.Slides,
        Delete = (p, s) => p.Slides.Remove(s),
    };

    public static Locator<Presentation, ILayoutSlide> Layouts() => new(
        "layout",
        [SlidesValues.Ordinal],
        (p, l) => [SlidesValues.Key(p.LayoutSlides.ToList().IndexOf(l))],
        (p, key) => SlidesValues.At(p.LayoutSlides.ToList(), key[0]))
    {
        List = p => p.LayoutSlides,
    };

    public static Locator<Presentation, IMasterSlide> Masters() => new(
        "master",
        [SlidesValues.Ordinal],
        (p, m) => [SlidesValues.Key(p.Masters.AsICollection.IndexOf(m))],
        (p, key) => SlidesValues.At(p.Masters.AsICollection.ToList(), key[0]))
    {
        List = p => p.Masters.AsIEnumerable,
    };

    private static Row<Presentation, string> Property(string name, string help, Func<IDocumentProperties, string> get, Action<IDocumentProperties, string> set) =>
        new(name, help, ValueKinds.Text, p => get(p.DocumentProperties)) { Set = (p, v) => set(p.DocumentProperties, v) };
}

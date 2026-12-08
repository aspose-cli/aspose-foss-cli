using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>
/// The presentation and its slides. The engine gives a slide no usable id, so a slide is named by its position.
/// Layouts and masters are left out: the engine reads none of their names or types, and no call here can use one.
/// </summary>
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
        return kind;
    }

    public static Locator<Presentation, ISlide> Slides() => new(
        "slide",
        [SlidesValues.Ordinal],
        (p, s) => [SlidesValues.Key(p.Slides.IndexOf(s))],
        (p, key) => SlidesValues.At(p.Slides.ToList(), key[0]))
    {
        List = p => p.Slides,
        Delete = Delete,
    };

    // The engine keeps sections right through a slide's removal only when it has read them first, and even then
    // not when the slide starts a later section or is the first section's only slide.
    private static void Delete(Presentation p, ISlide slide)
    {
        List<ISection> sections = [.. p.Sections];
        int starts = sections.FindIndex(section => ReferenceEquals(section.StartedFromSlide, slide));
        if (starts > 0 || starts == 0 && sections[0].GetSlidesListOfSection().Count == 1)
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"slide/{SlidesValues.Key(p.Slides.IndexOf(slide))} starts section/{SlidesValues.Key(starts)}, and the engine would give the wrong slides to the sections after it; " +
                "delete the section first (its slides join the section before), then the slide");
        }

        p.Slides.Remove(slide);
    }

    private static Row<Presentation, string> Property(string name, string help, Func<IDocumentProperties, string> get, Action<IDocumentProperties, string> set) =>
        new(name, help, ValueKinds.Text, p => get(p.DocumentProperties)) { Set = (p, v) => set(p.DocumentProperties, v) };
}

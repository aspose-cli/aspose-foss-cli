using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>The sections a presentation's slides are grouped in, by position.</summary>
internal static class SectionKinds
{
    public static ObjectKind<ISection> Section()
    {
        ObjectKind<ISection> kind = new("section", "A section of slides; it runs from its first slide to the next section's.");
        kind.Add(new Row<ISection, string>("name", "The section's name.", ValueKinds.Text, s => s.Name) { Set = (s, v) => s.Name = v });
        kind.Add(new Row<ISection, string>("firstSlide", "The address of the section's first slide.", ValueKinds.Text,
            s => $"slide/{SlidesValues.Key(s.StartedFromSlide!.Presentation!.Slides.IndexOf(s.StartedFromSlide))}")
        {
            When = s => s.StartedFromSlide is not null,
        });
        kind.Add(new Row<ISection, int>("slideCount", "The number of slides in the section.", ValueKinds.Integer, s => s.GetSlidesListOfSection().Count));
        return kind;
    }

    public static Locator<Presentation, ISection> Sections() => new(
        "section",
        [SlidesValues.Ordinal],
        (p, section) => [SlidesValues.Key(p.Sections.IndexOf(section))],
        (p, key) => SlidesValues.At(p.Sections.ToList(), key[0]))
    {
        List = p => p.Sections,
        // The slides stay; they join the section before.
        Delete = (p, section) => p.Sections.RemoveSection(section),
    };

    public static Adder<Presentation, ISection> AddSection() => new(
        "section",
        "Starts a section at a slide.",
        [
            Argument.Value("name", "The section's name.", ValueKinds.Text),
            Argument.Address("slide", "The section's first slide.", "slide"),
        ],
        (p, args) => p.Sections.AddSection(args.Get<string>("name"), args.Get<ISlide>("slide")));
}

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
        "Starts a section at a slide after the start of every section there is.",
        [
            Argument.Value("name", "The section's name.", ValueKinds.Text),
            Argument.Address("slide", "The section's first slide.", "slide"),
        ],
        (p, args) =>
        {
            ISlide slide = args.Get<ISlide>("slide");
            int start = p.Slides.IndexOf(slide);
            // The engine appends a section to its list and reads the list in order, so one that starts earlier
            // than an existing section would take over that section's slides; it has no call that inserts.
            if (p.Sections.Any(section => section.StartedFromSlide is { } first && p.Slides.IndexOf(first) > start))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"a section can only start after every existing section's start; slide/{SlidesValues.Key(start)} comes before one, and the engine cannot insert a section");
            }

            return p.Sections.AddSection(args.Get<string>("name"), slide);
        });
}

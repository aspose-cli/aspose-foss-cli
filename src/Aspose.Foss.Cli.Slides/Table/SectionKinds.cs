using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A section with its presentation: an empty section has no slide to reach the presentation through.</summary>
internal sealed record SlideSection(Presentation Presentation, ISection Engine);

/// <summary>
/// The sections a presentation's slides are grouped in, by position. The engine places an empty section by the
/// next section's start and then reads, and on any change rewrites, the other sections' slides wrongly; so with
/// an empty section the membership is not read and nothing that rewrites the sections is done.
/// </summary>
internal static class SectionKinds
{
    public static ObjectKind<SlideSection> Section()
    {
        ObjectKind<SlideSection> kind = new("section", "A section of slides; it runs from its first slide to the next section's.");
        kind.Add(new Row<SlideSection, string>("name", "The section's name.", ValueKinds.Text, s => s.Engine.Name)
        {
            Set = (s, v) =>
            {
                RefuseUnplaced(s.Presentation, "rename a section");
                s.Engine.Name = v;
            },
        });
        kind.Add(new Row<SlideSection, string>("firstSlide", "The address of the section's first slide; absent while the presentation has an empty section.", ValueKinds.Text,
            s => $"slide/{SlidesValues.Key(s.Presentation.Slides.IndexOf(s.Engine.StartedFromSlide!))}")
        {
            When = s => Placed(s.Presentation),
        });
        kind.Add(new Row<SlideSection, int>("slideCount", "The number of slides in the section; absent while the presentation has an empty section.", ValueKinds.Integer,
            s => s.Engine.GetSlidesListOfSection().Count)
        {
            When = s => Placed(s.Presentation),
        });
        return kind;
    }

    public static Locator<Presentation, SlideSection> Sections() => new(
        "section",
        [SlidesValues.Ordinal],
        (p, section) => [SlidesValues.Key(p.Sections.IndexOf(section.Engine))],
        (p, key) => SlidesValues.At(All(p), key[0]))
    {
        List = All,
        // The slides stay; they join the section before.
        Delete = (p, section) =>
        {
            RefuseUnplaced(p, "delete a section");
            p.Sections.RemoveSection(section.Engine);
        },
    };

    public static Adder<Presentation, SlideSection> AddSection() => new(
        "section",
        "Starts a section at a slide: the first section at slide/1, each later one after the start of every section there is.",
        [
            Argument.Value("name", "The section's name.", ValueKinds.Text),
            Argument.Address("slide", "The section's first slide.", "slide"),
        ],
        (p, args) =>
        {
            RefuseUnplaced(p, "add a section");
            ISlide slide = args.Get<ISlide>("slide");
            int start = p.Slides.IndexOf(slide);
            // The engine starts the first section at the first slide whatever it is given, and appends every later one
            // to its list, reading the list in order: a section at or before an existing start would take over its slides.
            if (p.Sections.Count == 0 && start > 0)
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"the first section starts at slide/1 on this engine, not at slide/{SlidesValues.Key(start)}");
            }

            if (p.Sections.Any(section => section.StartedFromSlide is { } first && p.Slides.IndexOf(first) >= start))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"a section can only start after every existing section's start, and slide/{SlidesValues.Key(start)} does not; the engine cannot insert a section");
            }

            return new SlideSection(p, p.Sections.AddSection(args.Get<string>("name"), slide));
        });

    /// <summary>
    /// Removes a slide, and refuses it when the engine would move other slides between sections: every section
    /// has to hold afterwards exactly the slides it held before, in order, but the removed one.
    /// </summary>
    public static void RemoveSlide(Presentation p, ISlide slide)
    {
        RefuseUnplaced(p, "delete a slide");
        // Reading the sections first also makes the engine rewrite them after the removal; unread, it would not.
        List<(ISection Section, List<ISlide> Slides)> before = [.. p.Sections.Select(section => (section, section.GetSlidesListOfSection().ToList()))];
        int position = p.Slides.IndexOf(slide);
        p.Slides.Remove(slide);
        foreach ((ISection section, List<ISlide> slides) in before)
        {
            List<ISlide> kept = [.. slides.Where(kept => !ReferenceEquals(kept, slide))];
            string named = $"section/{SlidesValues.Key(p.Sections.IndexOf(section))} ('{section.Name}')";
            if (!section.GetSlidesListOfSection().SequenceEqual(kept, ReferenceEqualityComparer.Instance))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"deleting slide/{SlidesValues.Key(position)} would make the engine move slides into or out of {named}; delete the sections first, then the slide");
            }

            // An empty section is the one state the engine reads the other sections wrongly in; no delete leads there.
            if (kept.Count == 0 && slides.Count > 0)
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"deleting slide/{SlidesValues.Key(position)} would leave {named} empty, which the engine cannot handle; delete the section first, then the slide");
            }
        }
    }

    private static List<SlideSection> All(Presentation p) => [.. p.Sections.Select(section => new SlideSection(p, section))];

    private static bool Placed(Presentation p) => p.Sections.All(static section => section.StartedFromSlide is not null);

    private static void RefuseUnplaced(Presentation p, string change)
    {
        if (!Placed(p))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the presentation has an empty section, which this engine misplaces: it would rewrite the other sections' slides wrongly, so it cannot {change} here. " +
                "Nothing here can change that; remove the empty section in PowerPoint first. Edits that leave slides and sections alone still work.");
        }
    }
}

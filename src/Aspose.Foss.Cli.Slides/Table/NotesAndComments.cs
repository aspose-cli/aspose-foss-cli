using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A slide's notes.</summary>
internal static class NotesAndComments
{
    public static ObjectKind<INotesSlide> Notes()
    {
        ObjectKind<INotesSlide> kind = new("notes", "The speaker notes of a slide.");
        kind.Add(new Row<INotesSlide, string>("text", "The notes, one paragraph per line.", ValueKinds.Text, n => n.NotesTextFrame.Text)
        {
            Set = (n, v) =>
            {
                n.NotesTextFrame.Text = v;
                TextKinds.Replaced(NotesHolder(n));
            },
            Searchable = true,
        });
        return kind;
    }

    /// <summary>Where the paragraphs of the notes are counted.</summary>
    public static TextHolder NotesHolder(INotesSlide notes) => new(notes, "text");

    public static Locator<ISlide, INotesSlide> NotesOf() => new(
        "notes",
        [],
        (slide, notes) => [],
        (slide, key) => Present(slide))
    {
        List = Present,
        Delete = (slide, notes) => slide.NotesSlideManager.RemoveNotesSlide(),
    };

    public static Adder<ISlide, INotesSlide> AddNotes() => new(
        "notes",
        "Gives a slide empty notes; a slide that has notes keeps them.",
        [],
        (slide, args) => slide.NotesSlideManager.AddNotesSlide());

    private static IEnumerable<INotesSlide> Present(ISlide slide) =>
        slide.NotesSlideManager.NotesSlide is { } notes ? [notes] : [];
}

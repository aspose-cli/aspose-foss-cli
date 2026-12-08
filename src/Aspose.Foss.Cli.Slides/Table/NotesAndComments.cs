using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;
using PointF = Aspose.Slides.Foss.Drawing.PointF;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>A comment author by position: the engine makes new author objects on every read.</summary>
internal sealed record CommentAuthor(Presentation Presentation, int Index)
{
    public ICommentAuthor Engine => Presentation.CommentAuthors[Index];
}

/// <summary>
/// A comment on a slide by its author's position and its position among that author's comments on the slide.
/// The engine makes new comment and author objects on every read, and two authors may share a name.
/// </summary>
/// <param name="Version">Where the slide's position changes stood when the handle was made; no part of equality.</param>
internal sealed record SlideComment(ISlide Slide, int Author, int Index, int Version)
{
    public IComment Engine => NotesAndComments.By(Slide, Author)[Index];

    public bool Equals(SlideComment? other) => other is not null && ReferenceEquals(Slide, other.Slide) && Author == other.Author && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Slide, Author, Index);
}

/// <summary>A slide's notes, the presentation's comment authors and the comments on a slide.</summary>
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

    public static ObjectKind<CommentAuthor> Author()
    {
        ObjectKind<CommentAuthor> kind = new("author", "Someone who wrote comments.");
        kind.Add(new Row<CommentAuthor, string>("name", "The author's name.", ValueKinds.Text, a => a.Engine.Name) { Set = (a, v) => a.Engine.Name = v });
        kind.Add(new Row<CommentAuthor, string>("initials", "The author's initials.", ValueKinds.Text, a => a.Engine.Initials) { Set = (a, v) => a.Engine.Initials = v });
        return kind;
    }

    public static Locator<Presentation, CommentAuthor> Authors() => new(
        "author",
        [SlidesValues.Ordinal],
        (p, author) => [SlidesValues.Key(author.Index)],
        (p, key) => SlidesValues.At(AuthorsOf(p), key[0]))
    {
        List = AuthorsOf,
    };

    public static Adder<Presentation, CommentAuthor> AddAuthor() => new(
        "author",
        "Adds a comment author.",
        [
            Argument.Value("name", "The author's name.", ValueKinds.Text),
            Argument.Value("initials", "The author's initials.", ValueKinds.Text),
        ],
        (p, args) =>
        {
            p.CommentAuthors.AddAuthor(args.Get<string>("name"), args.Get<string>("initials"));
            return new CommentAuthor(p, p.CommentAuthors.Count - 1);
        });

    public static ObjectKind<SlideComment> Comment()
    {
        ObjectKind<SlideComment> kind = new("comment", "A comment on a slide.");
        kind.Add(new Row<SlideComment, string>("text", "The comment.", ValueKinds.Text, c => c.Engine.Text) { Set = (c, v) => c.Engine.Text = v, Searchable = true });
        kind.Add(new Row<SlideComment, string>("author", "The address of the comment's author.", ValueKinds.Text, c => $"author/{SlidesValues.Key(c.Author)}"));
        kind.Add(new Row<SlideComment, string>("createdTime", "When the comment was written, as ISO 8601 text.", ValueKinds.Text,
            c => c.Engine.CreatedTime!.Value.ToString("s", CultureInfo.InvariantCulture))
        {
            When = c => c.Engine.CreatedTime is not null,
        });
        return kind;
    }

    public static Locator<ISlide, SlideComment> Comments() => new(
        "comment",
        [SlidesValues.Ordinal],
        (slide, comment) => [Key(comment)],
        (slide, key) => SlidesValues.At(CommentsOf(slide), key[0]))
    {
        List = CommentsOf,
        // The engine also removes the replies the same author wrote to it.
        Delete = (slide, comment) =>
        {
            comment.Engine.Remove();
            Positions.Of(slide).Changed(Line(comment.Author), comment.Index, "deletes a comment of the same author at or ahead of");
        },
    };

    public static Adder<ISlide, SlideComment> AddComment() => new(
        "comment",
        "Adds a comment to a slide, written now by an author.",
        [
            Argument.Address("author", "The author.", "author"),
            Argument.Value("text", "The comment.", ValueKinds.Text),
        ],
        (slide, args) =>
        {
            CommentAuthor author = args.Get<CommentAuthor>("author");
            author.Engine.Comments.AddComment(args.Get<string>("text"), slide, new PointF(0, 0), DateTime.Now);
            // A new comment comes last among its author's comments on the slide, so no handle moves.
            return new SlideComment(slide, author.Index, By(slide, author.Index).Count - 1, Positions.Of(slide).Version);
        });

    private static IEnumerable<INotesSlide> Present(ISlide slide) =>
        slide.NotesSlideManager.NotesSlide is { } notes ? [notes] : [];

    private static List<CommentAuthor> AuthorsOf(Presentation p) =>
        [.. Enumerable.Range(0, p.CommentAuthors.Count).Select(index => new CommentAuthor(p, index))];

    /// <summary>An author's comments on a slide, in the author's order.</summary>
    public static List<IComment> By(ISlide slide, int author) =>
        [.. slide.Presentation!.CommentAuthors[author].Comments.ToArray().Where(comment => ReferenceEquals(comment.Slide, slide))];

    // A slide lists its comments author by author.
    private static List<SlideComment> CommentsOf(ISlide slide) =>
        [.. Enumerable.Range(0, slide.Presentation!.CommentAuthors.Count).SelectMany(author =>
            Enumerable.Range(0, By(slide, author).Count).Select(index => new SlideComment(slide, author, index, Positions.Of(slide).Version)))];

    private static string Key(SlideComment comment)
    {
        Positions.Of(comment.Slide).Check(comment.Version, Line(comment.Author), comment.Index, "comment");
        return SlidesValues.Key(Enumerable.Range(0, comment.Author).Sum(author => By(comment.Slide, author).Count) + comment.Index);
    }

    private static string Line(int author) => $"comments of author {author}";
}

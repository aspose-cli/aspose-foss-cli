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

/// <summary>A comment on a slide by its position among the slide's comments, for the same reason.</summary>
/// The version takes no part in equality: a handle names the same object as one taken later at the same position.
internal sealed record SlideComment(ISlide Slide, int Index, int Version)
{
    public IComment Engine => Slide.GetSlideComments(null)[Index];

    public bool Equals(SlideComment? other) => other is not null && ReferenceEquals(Slide, other.Slide) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Slide, Index);
}

/// <summary>A slide's notes, the presentation's comment authors and the comments on a slide.</summary>
internal static class NotesAndComments
{
    private const string CommentAxis = "comment";

    public static ObjectKind<INotesSlide> Notes()
    {
        ObjectKind<INotesSlide> kind = new("notes", "The speaker notes of a slide.");
        kind.Add(new Row<INotesSlide, string>("text", "The notes, one paragraph per line.", ValueKinds.Text, n => n.NotesTextFrame.Text)
        {
            Set = (n, v) => n.NotesTextFrame.Text = v,
            Searchable = true,
        });
        return kind;
    }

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
        kind.Add(new Row<SlideComment, string>("author", "The address of the comment's author.", ValueKinds.Text, AuthorOf));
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
            Positions.Of(slide).Changed(CommentAxis, comment.Index);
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
            ICommentAuthor author = args.Get<CommentAuthor>("author").Engine;
            author.Comments.AddComment(args.Get<string>("text"), slide, new PointF(0, 0), DateTime.Now);
            // The slide lists its comments author by author, so a new one lands ahead of the comments of later authors.
            int index = slide.GetSlideComments(null).FindLastIndex(comment => SameAuthor(comment.Author, author));
            Positions.Of(slide).Changed(CommentAxis, index);
            return new SlideComment(slide, index, Positions.Of(slide).Version);
        });

    private static IEnumerable<INotesSlide> Present(ISlide slide) =>
        slide.NotesSlideManager.NotesSlide is { } notes ? [notes] : [];

    private static List<CommentAuthor> AuthorsOf(Presentation p) =>
        [.. Enumerable.Range(0, p.CommentAuthors.Count).Select(index => new CommentAuthor(p, index))];

    private static List<SlideComment> CommentsOf(ISlide slide) =>
        [.. Enumerable.Range(0, slide.GetSlideComments(null).Count).Select(index => new SlideComment(slide, index, Positions.Of(slide).Version))];

    private static string Key(SlideComment comment)
    {
        Positions.Of(comment.Slide).Check(comment.Version, CommentAxis, comment.Index, "comment");
        return SlidesValues.Key(comment.Index);
    }

    private static string AuthorOf(SlideComment comment)
    {
        ICommentAuthor[] authors = comment.Slide.Presentation!.CommentAuthors.ToArray();
        return $"author/{SlidesValues.Key(Array.FindIndex(authors, author => SameAuthor(author, comment.Engine.Author)))}";
    }

    // The engine makes a new author object on every read; the same author has the same name and initials.
    private static bool SameAuthor(ICommentAuthor one, ICommentAuthor other) => one.Name == other.Name && one.Initials == other.Initials;
}

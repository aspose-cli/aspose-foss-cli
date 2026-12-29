using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document outline: bookmarks and the bookmarks below them, by position among their siblings.</summary>
internal static class Bookmarks
{
    private sealed record Bookmark(Document Document, OutlineItemCollection Item);

    public static void Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<Bookmark> bookmark = new("bookmark", "A bookmark of the document outline.");
        bookmark.Add(new Row<Bookmark, string>("title", "The text shown in the outline.", ValueKinds.Text, b => b.Item.Title)
        {
            Set = (b, title) => b.Item.Title = title,
            Searchable = true,
        });
        bookmark.Add(new Row<Bookmark, int?>("page", "The page it leads to; absent when it leads to no page of this document.", PdfValues.OptionalInteger,
            b => b.Item.DestinationPageNumber is > 0 and var number && number <= b.Document.Pages.Count ? number : null));

        table.Place(document, bookmark, TopLevel(), new Adder<Document, Bookmark>("bookmark", AddHelp, Arguments, (d, args) =>
        {
            OutlineItemCollection added = New(d, args);
            d.Outlines.Add(added);
            return new(d, added);
        }));
        table.Place(bookmark, bookmark, Nested(), new Adder<Bookmark, Bookmark>("bookmark", AddHelp, Arguments, (parent, args) =>
        {
            OutlineItemCollection added = New(null, args);
            parent.Item.Add(added);
            return new(parent.Document, added);
        }));
    }

    /// <summary>
    /// Updates bookmarks added earlier in the same batch after a page is removed: those hold a page number rather than
    /// an indirect page reference, so without this Save() would write a dangling or shifted /GoTo destination.
    /// </summary>
    public static void OnPageDeleted(Document document, int removed) => Adjust(document, document.Outlines, removed);

    private static void Adjust(Document document, IEnumerable<OutlineItemCollection> items, int removed)
    {
        foreach (OutlineItemCollection item in items)
        {
            if (item.Action is GoToAction { Destination: ExplicitDestination { Page: null } destination })
            {
                item.Action = destination.PageNumber == removed
                    ? null
                    : destination.PageNumber > removed && destination.PageNumber - 1 <= document.Pages.Count
                        ? new GoToAction(document.Pages[destination.PageNumber - 1])
                        : item.Action;
            }

            if (item.Count > 0)
            {
                Adjust(document, item, removed);
            }
        }
    }

    private const string AddHelp = "Adds a bookmark after the last one at its level.";

    private static readonly IReadOnlyList<Argument> Arguments =
    [
        Argument.Value("title", "The text shown in the outline.", ValueKinds.Text),
        Argument.Address("page", "The page it leads to.", "page"),
    ];

    private static OutlineItemCollection New(Document? document, Args args) =>
        new(document?.Outlines) { Title = args.Get<string>("title"), Action = new GoToAction(args.Get<Page>("page")) };

    private static Locator<Document, Bookmark> TopLevel() => Locators.ByPosition<Document, Bookmark>(
        "bookmark",
        d => Top(d).Select(item => new Bookmark(d, item)),
        (d, b) => IndexOf(Top(d), b.Item)) with
    {
        Delete = (d, b) => d.Outlines.Remove(b.Item),
    };

    private static Locator<Bookmark, Bookmark> Nested() => Locators.ByPosition<Bookmark, Bookmark>(
        "bookmark",
        parent => parent.Item.Select(item => new Bookmark(parent.Document, item)),
        (parent, b) => IndexOf(parent.Item, b.Item)) with
    {
        Delete = (parent, b) => parent.Item.Remove(b.Item),
    };

    /// <summary>The top-level bookmarks; the outline also enumerates them under their base type.</summary>
    private static IEnumerable<OutlineItemCollection> Top(Document document) => document.Outlines;

    private static int IndexOf(IEnumerable<OutlineItemCollection> siblings, OutlineItemCollection bookmark) =>
        siblings.TakeWhile(sibling => !ReferenceEquals(sibling, bookmark)).Count();
}

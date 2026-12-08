using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document outline: bookmarks and the bookmarks below them, by position among their siblings.</summary>
internal static class Bookmarks
{
    public static void Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<OutlineItemCollection> bookmark = new("bookmark", "A bookmark of the document outline.");
        bookmark.Add(new Row<OutlineItemCollection, string>("title", "The text shown in the outline.", ValueKinds.Text, b => b.Title)
        {
            Set = (b, title) => b.Title = title,
            Searchable = true,
        });
        bookmark.Add(new Row<OutlineItemCollection, int?>("page", "The page it leads to; absent when it leads to no page of this document.", PdfValues.OptionalInteger,
            b => b.DestinationPageNumber is > 0 and var number ? number : null));

        table.Place(document, bookmark, TopLevel(), new Adder<Document, OutlineItemCollection>("bookmark", AddHelp, Arguments, (d, args) =>
        {
            OutlineItemCollection added = New(d, args);
            d.Outlines.Add(added);
            return added;
        }));
        table.Place(bookmark, bookmark, Nested(), new Adder<OutlineItemCollection, OutlineItemCollection>("bookmark", AddHelp, Arguments, (parent, args) =>
        {
            OutlineItemCollection added = New(null, args);
            parent.Add(added);
            return added;
        }));
    }

    private const string AddHelp = "Adds a bookmark after the last one at its level.";

    private static readonly IReadOnlyList<Argument> Arguments =
    [
        Argument.Value("title", "The text shown in the outline.", ValueKinds.Text),
        Argument.Address("page", "The page it leads to.", "page"),
    ];

    private static OutlineItemCollection New(Document? document, Args args) =>
        new(document?.Outlines) { Title = args.Get<string>("title"), Action = new GoToAction(args.Get<Page>("page")) };

    private static Locator<Document, OutlineItemCollection> TopLevel() => new(
        "bookmark",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (d, b) => [Ordinal(Top(d), b)],
        (d, key) => Top(d).Skip(Skipped(key)).Take(1))
    {
        List = Top,
        Delete = (d, b) => d.Outlines.Remove(b),
    };

    private static Locator<OutlineItemCollection, OutlineItemCollection> Nested() => new(
        "bookmark",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (parent, b) => [Ordinal(parent, b)],
        (parent, key) => parent.Skip(Skipped(key)).Take(1))
    {
        List = parent => parent,
        Delete = (parent, b) => parent.Remove(b),
    };

    /// <summary>The top-level bookmarks; the outline also enumerates them under their base type.</summary>
    private static IEnumerable<OutlineItemCollection> Top(Document document) => document.Outlines;

    private static int Skipped(string[] key) => int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) ? number - 1 : int.MaxValue;

    private static string Ordinal(IEnumerable<OutlineItemCollection> siblings, OutlineItemCollection bookmark) =>
        (siblings.TakeWhile(sibling => !ReferenceEquals(sibling, bookmark)).Count() + 1).ToString(CultureInfo.InvariantCulture);
}

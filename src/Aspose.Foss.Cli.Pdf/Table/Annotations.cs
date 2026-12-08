using System.Globalization;
using System.Runtime.CompilerServices;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>
/// An annotation by its position among those its page lists: the engine makes new annotation objects after one is
/// added or removed, so its own object cannot be found among them later.
/// </summary>
/// <param name="Version">How many annotations had gone from the page when the handle was made; no part of equality.</param>
internal sealed record PageAnnotation(Page Page, int Index, int Version, Annotation Engine)
{
    public bool Equals(PageAnnotation? other) => other is not null && ReferenceEquals(Page, other.Page) && Index == other.Index;

    public override int GetHashCode() => HashCode.Combine(Page, Index);
}

/// <summary>
/// The annotations of a page that stand on their own, such as notes, links and highlights, by position.
/// A form field's widget belongs to its field and a pop-up to its annotation, so neither is listed.
/// </summary>
internal static class Annotations
{
    /// <summary>The positions annotations went from while a batch runs, page by page. An added one comes last and moves none.</summary>
    private static readonly ConditionalWeakTable<Page, List<int>> Gone = [];

    public static void Place(DocumentTable<Document> table, ObjectKind<Page> page)
    {
        ObjectKind<PageAnnotation> annotation = new("annotation", "An annotation on a page, such as a note, a link or a highlight; form fields and pop-ups are not among them.");
        annotation.Add(new Row<PageAnnotation, AnnotationType>("type", "The kind of annotation.", ValueKinds.Enum<AnnotationType>(), a => a.Engine.AnnotationType));
        annotation.Add(new Row<PageAnnotation, Rectangle?>("rect", "The box around it on the page as displayed; that of a highlight over several lines holds these lines whole.", PdfValues.Rectangle, a => Pages.Displayed(a.Page, a.Engine.Rect)));
        annotation.Add(new Row<PageAnnotation, string>("contents", "The text it shows or holds.", ValueKinds.Text, a => a.Engine.Contents ?? "")
        {
            Set = (a, contents) => a.Engine.Contents = contents,
            Searchable = true,
        });
        annotation.Add(new Row<PageAnnotation, string>("author", "Who wrote it; only markup, such as a note or a highlight, has an author.", ValueKinds.Text, a => ((MarkupAnnotation)a.Engine).Title ?? "")
        {
            Set = (a, author) => ((MarkupAnnotation)a.Engine).Title = author,
            When = a => a.Engine is MarkupAnnotation,
        });
        annotation.Add(new Row<PageAnnotation, string>("uri", "The web address a link opens; only a link has one, and it is absent when the link opens none.", ValueKinds.Text, a => (((LinkAnnotation)a.Engine).Action as GoToURIAction)?.URI!)
        {
            When = a => a.Engine is LinkAnnotation,
        });

        table.Place(page, annotation, Locator(), Link());
    }

    /// <summary>Runs an engine call that may take annotations off a page; gives the ordinals, before the call, of those it took.</summary>
    public static IReadOnlyList<string> Removed(Page page, Action call)
    {
        List<PageAnnotation> before = Listed(page);
        call();
        PageAnnotation[] removed = [.. before.Where(a => !page.Annotations.Contains(a.Engine))];
        Gone.GetOrCreateValue(page).AddRange(removed.Select(static a => a.Index));
        return [.. removed.Select(static a => Ordinal(a.Index))];
    }

    private static Locator<Page, PageAnnotation> Locator() => new(
        "annotation",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (p, a) => [Key(a)],
        (p, key) => Listed(p).Skip(int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) ? number - 1 : int.MaxValue).Take(1))
    {
        List = Listed,
        Delete = (p, a) =>
        {
            PopupAnnotation? popup = (a.Engine as MarkupAnnotation)?.Popup;
            p.Annotations.Delete(a.Engine);
            // A pop-up only shows its annotation's text; left behind, it would belong to nothing.
            if (popup is not null)
            {
                p.Annotations.Delete(popup);
            }

            Gone.GetOrCreateValue(p).Add(a.Index);
        },
    };

    private static Adder<Page, PageAnnotation> Link() => new(
        "link",
        "Adds a link that opens a web address when its rectangle is clicked.",
        [
            Argument.Value("rect", "The area that is clicked, \"left bottom right top\" in points on the page as displayed, such as a search hit's rect.", PdfValues.Rectangle),
            Argument.Value("uri", "The web address.", ValueKinds.Text),
        ],
        (p, args) =>
        {
            p.Annotations.AddLinkAnnotation(Pages.Own(p, args.Get<Rectangle?>("rect")!), args.Get<string>("uri"));
            return Listed(p)[^1];
        });

    private static List<PageAnnotation> Listed(Page page)
    {
        int version = Gone.GetOrCreateValue(page).Count;
        return
        [
            .. page.Annotations.Where(static a => a.AnnotationType is not (AnnotationType.Widget or AnnotationType.Popup))
                .Select((a, index) => new PageAnnotation(page, index, version, a)),
        ];
    }

    private static string Key(PageAnnotation annotation) =>
        Gone.GetOrCreateValue(annotation.Page).Skip(annotation.Version).Any(index => index <= annotation.Index)
            ? throw new CliError(ErrorCode.OPS_INVALID,
                "a later operation of this batch removes an annotation ahead of the one this operation touched, which renumbers it; put that operation before the ones that touch annotations behind it")
            : Ordinal(annotation.Index);

    private static string Ordinal(int index) => (index + 1).ToString(CultureInfo.InvariantCulture);
}

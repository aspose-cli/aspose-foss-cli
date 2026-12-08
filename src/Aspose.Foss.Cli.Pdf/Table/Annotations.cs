using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>
/// The annotations of a page that stand on their own, such as notes, links and highlights, by position.
/// A form field's widget belongs to its field and a pop-up to its annotation, so neither is listed.
/// </summary>
internal static class Annotations
{
    public static void Place(DocumentTable<Document> table, ObjectKind<Page> page)
    {
        ObjectKind<Annotation> annotation = new("annotation", "An annotation on a page, such as a note, a link or a highlight; form fields and pop-ups are not among them.");
        annotation.Add(new Row<Annotation, AnnotationType>("type", "The kind of annotation.", ValueKinds.Enum<AnnotationType>(), a => a.AnnotationType));
        annotation.Add(new Row<Annotation, Rectangle?>("rect", "Where it is on the page.", PdfValues.Rectangle, a => a.Rect));
        annotation.Add(new Row<Annotation, string>("contents", "The text it shows or holds.", ValueKinds.Text, a => a.Contents ?? "")
        {
            Set = (a, contents) => a.Contents = contents,
            Searchable = true,
        });
        annotation.Add(new Row<MarkupAnnotation, string>("author", "Who wrote it.", ValueKinds.Text, a => a.Title ?? "")
        {
            Set = (a, author) => a.Title = author,
        });
        annotation.Add(new Row<LinkAnnotation, string>("uri", "The web address a link opens; absent when it opens none.", ValueKinds.Text, a => (a.Action as GoToURIAction)?.URI!));

        table.Place(page, annotation, Locator(), Link());
    }

    private static Locator<Page, Annotation> Locator() => new(
        "annotation",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (p, a) => [Ordinal(p, a)],
        (p, key) => Listed(p).Skip(int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) ? number - 1 : int.MaxValue).Take(1))
    {
        List = Listed,
        Delete = (p, a) =>
        {
            PopupAnnotation? popup = (a as MarkupAnnotation)?.Popup;
            p.Annotations.Delete(a);
            // A pop-up only shows its annotation's text; left behind, it would belong to nothing.
            if (popup is not null)
            {
                p.Annotations.Delete(popup);
            }
        },
    };

    private static Adder<Page, Annotation> Link() => new(
        "link",
        "Adds a link that opens a web address when its rectangle is clicked.",
        [
            Argument.Value("rect", "The area that is clicked, \"left bottom right top\" in points.", PdfValues.Rectangle),
            Argument.Value("uri", "The web address.", ValueKinds.Text),
        ],
        (p, args) =>
        {
            p.Annotations.AddLinkAnnotation(args.Get<Rectangle?>("rect")!, args.Get<string>("uri"));
            // Adding makes the page read its annotations anew, so the new one is the last of the fresh list.
            return p.Annotations[p.Annotations.Count];
        });

    private static IEnumerable<Annotation> Listed(Page page) =>
        page.Annotations.Where(static a => a.AnnotationType is not (AnnotationType.Widget or AnnotationType.Popup));

    /// <remarks>
    /// The engine reads a page's annotations anew, as new objects, after one is added or removed, so an
    /// annotation taken before that is no longer among them and has no position.
    /// </remarks>
    private static string Ordinal(Page page, Annotation annotation)
    {
        int index = Listed(page).TakeWhile(listed => !ReferenceEquals(listed, annotation)).Count();
        return index < Listed(page).Count()
            ? (index + 1).ToString(CultureInfo.InvariantCulture)
            : throw new CliError(ErrorCode.OPS_INVALID,
                "an annotation changed earlier in this batch cannot be found after annotations of its page were added, deleted, flattened or redacted; put those steps before the changes to its annotations");
    }
}

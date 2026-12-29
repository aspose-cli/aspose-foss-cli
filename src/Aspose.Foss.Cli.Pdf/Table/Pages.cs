using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>
/// The pages, addressed by position. Every position and rectangle the product reads or takes is on the page as
/// displayed, in one set of coordinates per page. The engine searches and writes text there by itself; annotations, fields, redactions and
/// signatures it keeps in the page's own coordinates, before its rotation.
/// </summary>
internal static class Pages
{
    public static ObjectKind<Page> Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<Page> page = new("page", "A page.");
        page.Add(new Row<Page, double>("width", "The width of its media box, after its rotation, in points; rect is the area render shows.", ValueKinds.Number, p => p.Width));
        page.Add(new Row<Page, double>("height", "The height of its media box, after its rotation, in points; rect is the area render shows.", ValueKinds.Number, p => p.Height));
        page.Add(new Row<Page, Rectangle?>("rect", "The area of the page that is shown, in the coordinates of every position on it; its lower left corner is not 0 0 on every page.", PdfValues.Rectangle, Shown));
        page.Add(new Row<Page, Rotation>("rotation", "The rotation of the page, clockwise. Setting it changes the page as displayed, so it also moves the positions that later operations name.", Rotations, Turn)
        {
            Set = (p, rotation) => p.Rotate = rotation,
        });
        page.Add(new Row<Page, string>("text", "The text the engine extracts from the page.", ValueKinds.Text, PageText.Extract)
        {
            SearchWith = PageText.Find,
        });

        table.Place(document, page, Locator(), AppendPage());
        return page;
    }

    /// <summary>The page's rect: the area render shows, the crop box within the media box, on the page as displayed.</summary>
    /// <remarks>
    /// The engine's GetPageRect reads only a crop box the page holds itself; CropBox and MediaBox also take one the page
    /// inherits from the page tree, and render shows that one.
    /// </remarks>
    public static Rectangle Shown(Page page) => page.RotationMatrix.Transform(page.CropBox.Intersect(page.MediaBox));

    /// <summary>A rectangle in the page's own coordinates, as it lies on the page as displayed.</summary>
    public static Rectangle? Displayed(Page page, Rectangle? own) => own is null ? null : page.RotationMatrix.Transform(own);

    /// <summary>A rectangle on the page as displayed, in the page's own coordinates.</summary>
    public static Rectangle Own(Page page, Rectangle displayed) => page.RotationMatrix.Inverse().Transform(displayed);

    /// <summary>
    /// Where the engine counts the position of a stamp from: 0 0 on an upright page, but on a turned one the lower left
    /// corner of the whole page, which is elsewhere when the page's own box does not start at 0 0.
    /// </summary>
    public static Point StampOrigin(Page page)
    {
        Rectangle whole = Displayed(page, page.MediaBox)!;
        return Turn(page) == Rotation.None ? new Point(0, 0) : new Point(whole.LLX, whole.LLY);
    }

    /// <summary>The member that a page's rotation means; a file may write it as -90 or 450, and the engine gives that number as it is.</summary>
    private static Rotation Turn(Page page) => (Rotation)((((int)page.Rotate % 360) + 360) % 360);

    /// <summary>The four rotations a page can have; the engine's enumeration also names a full turn, which it stores as none.</summary>
    private static ValueKind<Rotation> Rotations { get; } = ValueKinds.Enum(Rotation.None, Rotation.on90, Rotation.on180, Rotation.on270);

    private static Locator<Document, Page> Locator() => Locators.ByPosition<Document, Page>("page", d => d.Pages, (d, p) => d.Pages.IndexOf(p) - 1) with
    {
        // The engine's own index takes a page at once, where a walk of a long document would read every page before it.
        Find = (d, key) => Locators.Index(key[0]) is int index && index < d.Pages.Count ? [d.Pages[index + 1]] : [],
        Delete = (d, p) =>
        {
            int removed = d.Pages.IndexOf(p);
            d.Pages.Delete(removed);
            Bookmarks.OnPageDeleted(d, removed);
        },
    };

    private static Adder<Document, Page> AppendPage() => new(
        "page",
        "Appends a blank page. A size not given is that of the document's most frequent page; A4 in a document without pages.",
        [
            Argument.Value("width", "The width in points.", PdfValues.PositiveNumber, required: false),
            Argument.Value("height", "The height in points.", PdfValues.PositiveNumber, required: false),
        ],
        (d, args) =>
        {
            Page added = d.Pages.Add();
            if (!args.Has("width") && !args.Has("height"))
            {
                return added;
            }

            Rectangle size = added.Rect;
            added.Rect = new Rectangle(0, 0,
                args.Find<double?>("width") ?? size.Width,
                args.Find<double?>("height") ?? size.Height);
            return added;
        });
}

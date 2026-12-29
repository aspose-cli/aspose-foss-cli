using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>Text and images stamped onto a page as its content, such as a watermark.</summary>
internal static class Stamps
{
    public static IEnumerable<TableAction<Document>> All => [StampText(), StampImage()];

    private static TableAction<Document> StampText() => new(
        "stamp_text",
        "Stamps text onto a page as its content, upright on the page as displayed: at x and y, unless an alignment places it on the page.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("text", "The text.", ValueKinds.Text),
            .. Placing,
            // The engine's other members add nothing: None, Justify and FullJustify place the stamp as Left does, and the
            // vertical None moves it down from y, off the page's bottom edge when y is not given.
            Argument.Value("horizontalAlignment", "Left puts its left edge at x, as no alignment does; Center and Right place it at the middle or the right edge of the page's width counted from 0, and ignore x; when the page's rect is not 0 0 width height, give x instead.",
                ValueKinds.Enum(HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right), required: false),
            Argument.Value("verticalAlignment", "Bottom puts its bottom edge at y, as no alignment does; Top and Center place it at the top edge or the middle of the page's height counted from 0, and ignore y; when the page's rect is not 0 0 width height, give y instead.",
                ValueKinds.Enum(VerticalAlignment.Top, VerticalAlignment.Center, VerticalAlignment.Bottom), required: false),
            Argument.Value("fontSize", "The font size in points; 10 when not given.", ValueKinds.BoundedNumber(min: 0, exclusiveMin: true, asFloat: true), required: false),
            Argument.Value("color", "The text color; black when not given.", ValueKinds.RequiredColor, required: false),
        ],
        (document, args) =>
        {
            Page page = args.Get<Page>("page");
            var stamp = new TextStamp(args.Get<string>("text"));
            Point origin = Pages.StampOrigin(page);
            Optional(args, "x", (double x) => stamp.XIndent = x - origin.X);
            Optional(args, "y", (double y) => stamp.YIndent = y - origin.Y);
            Optional(args, "opacity", (double opacity) => stamp.Opacity = opacity);
            Optional(args, "background", (bool background) => stamp.Background = background);
            Optional(args, "horizontalAlignment", (HorizontalAlignment alignment) => stamp.HorizontalAlignment = alignment);
            Optional(args, "verticalAlignment", (VerticalAlignment alignment) => stamp.VerticalAlignment = alignment);
            Optional(args, "fontSize", (double size) => stamp.TextState.FontSize = (float)size);
            Optional(args, "color", (System.Drawing.Color color) => stamp.TextState.ForegroundColor = Color.FromRgb(color));
            page.AddStamp(stamp);
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}");
        });

    private static TableAction<Document> StampImage() => new(
        "stamp_image",
        "Stamps a PNG or JPEG image onto a page as its content, at its own size unless a width or height is given.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.File("image", "The image file.", PdfFormats.Png, PdfFormats.Jpeg),
            .. Placing,
            Argument.Value("width", "The width in points.", PdfValues.PositiveNumber, required: false),
            Argument.Value("height", "The height in points.", PdfValues.PositiveNumber, required: false),
        ],
        (document, args) =>
        {
            Page page = args.Get<Page>("page");
            ImageStamp stamp;
            try
            {
                stamp = new ImageStamp(new MemoryStream(args.Get<byte[]>("image")));
            }
            catch (ArgumentException)
            {
                throw new CliError(ErrorCode.FILE_CORRUPT, "The image file is not a valid PNG or JPEG image.");
            }
            Point origin = Pages.StampOrigin(page);
            Optional(args, "x", (double x) => stamp.XIndent = x - origin.X);
            Optional(args, "y", (double y) => stamp.YIndent = y - origin.Y);
            Optional(args, "opacity", (double opacity) => stamp.Opacity = opacity);
            Optional(args, "background", (bool background) => stamp.Background = background);
            Optional(args, "width", (double width) => stamp.Width = width);
            Optional(args, "height", (double height) => stamp.Height = height);
            page.AddStamp(stamp);
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}");
        });

    /// <summary>Where a stamp goes and how it lies over the page, each set only when given.</summary>
    private static readonly IReadOnlyList<Argument> Placing =
    [
        Argument.Value("x", "Its left edge on the page as displayed, in points, in the coordinates of the page's rect.", ValueKinds.Number, required: false),
        Argument.Value("y", "Its bottom edge on the page as displayed, in points, in the coordinates of the page's rect.", ValueKinds.Number, required: false),
        Argument.Value("opacity", "From 0, invisible, to 1, opaque; 1 when not given.", ValueKinds.BoundedNumber(min: 0, max: 1), required: false),
        Argument.Value("background", "Puts the stamp behind the page's content.", ValueKinds.Boolean, required: false),
    ];

    private static void Optional<V>(Args args, string name, Action<V> set)
    {
        if (args.Has(name))
        {
            set(args.Get<V>(name));
        }
    }
}

using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>Text and images stamped onto a page as its content, such as a watermark.</summary>
internal static class Stamps
{
    public static IEnumerable<TableAction<Document>> All => [StampText(), StampImage()];

    private static TableAction<Document> StampText() => new(
        "stamp_text",
        "Stamps text onto a page as its content, at x, y from the lower-left corner of the page as displayed or by alignment.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("text", "The text.", ValueKinds.Text),
            .. Placing,
            Argument.Value("horizontalAlignment", "Aligns the stamp across the page instead of by x.", ValueKinds.Enum<HorizontalAlignment>(), required: false),
            Argument.Value("verticalAlignment", "Aligns the stamp up and down the page instead of by y.", ValueKinds.Enum<VerticalAlignment>(), required: false),
            Argument.Value("fontSize", "The font size in points; 10 when not given.", ValueKinds.Number, required: false),
            Argument.Value("color", "The text color; black when not given.", ValueKinds.Color, required: false),

        ],
        (document, args) =>
        {
            var stamp = new TextStamp(args.Get<string>("text"));
            Place(stamp, args);
            Optional(args, "fontSize", (double size) => stamp.TextState.FontSize = (float)size);
            Optional(args, "color", (System.Drawing.Color color) => stamp.TextState.ForegroundColor = Color.FromRgb(color));

            Page page = args.Get<Page>("page");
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
            Argument.Value("width", "The width in points.", ValueKinds.Number, required: false),
            Argument.Value("height", "The height in points.", ValueKinds.Number, required: false),
        ],
        (document, args) =>
        {
            var stamp = new ImageStamp(new MemoryStream(args.Get<byte[]>("image")));
            Optional(args, "x", (double x) => stamp.XIndent = x);
            Optional(args, "y", (double y) => stamp.YIndent = y);
            Optional(args, "opacity", (double opacity) => stamp.Opacity = opacity);
            Optional(args, "background", (bool background) => stamp.Background = background);
            Optional(args, "width", (double width) => stamp.Width = width);
            Optional(args, "height", (double height) => stamp.Height = height);
            Page page = args.Get<Page>("page");
            page.AddStamp(stamp);
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}");
        });

    /// <summary>Where a stamp goes and how it lies over the page, each set only when given.</summary>
    private static readonly IReadOnlyList<Argument> Placing =
    [
        Argument.Value("x", "The distance from the left edge of the page as displayed, in points.", ValueKinds.Number, required: false),
        Argument.Value("y", "The distance from the bottom edge of the page as displayed, in points.", ValueKinds.Number, required: false),

        Argument.Value("opacity", "From 0, invisible, to 1, opaque; 1 when not given.", ValueKinds.Number, required: false),
        Argument.Value("background", "Puts the stamp behind the page's content.", ValueKinds.Boolean, required: false),
    ];

    private static void Place(Stamp stamp, Args args)
    {
        Optional(args, "x", (double x) => stamp.XIndent = x);
        Optional(args, "y", (double y) => stamp.YIndent = y);
        Optional(args, "horizontalAlignment", (HorizontalAlignment alignment) => stamp.HorizontalAlignment = alignment);
        Optional(args, "verticalAlignment", (VerticalAlignment alignment) => stamp.VerticalAlignment = alignment);
        Optional(args, "opacity", (double opacity) => stamp.Opacity = opacity);
        Optional(args, "background", (bool background) => stamp.Background = background);
    }

    private static void Optional<V>(Args args, string name, Action<V> set)
    {
        if (args.Has(name))
        {
            set(args.Get<V>(name));
        }
    }
}

using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>
/// The pictures of a presentation: the entries of <c>Presentation.Images</c> whose content type is an image,
/// in the engine's order. <c>image/&lt;ordinal&gt;</c> and <c>extract --what images</c> share this one sequence.
/// </summary>
internal static class ImageKinds
{
    /// <summary>The content types that count as an image, with the extension an extracted file takes.</summary>
    public static IReadOnlyDictionary<string, string> Extensions { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["image/png"] = ".png",
        ["image/jpeg"] = ".jpg",
        ["image/gif"] = ".gif",
        ["image/bmp"] = ".bmp",
        ["image/tiff"] = ".tiff",
        ["image/webp"] = ".webp",
        ["image/svg+xml"] = ".svg",
        ["image/x-wmf"] = ".wmf",
        ["image/x-emf"] = ".emf",
    };

    // The engine also lists the audio and video under ppt/media in this collection.
    public static List<IPPImage> All(IPresentation presentation) =>
        [.. presentation.Images.AsIEnumerable.Where(image => Extensions.ContainsKey(image.ContentType))];

    public static ObjectKind<IPPImage> Image()
    {
        ObjectKind<IPPImage> kind = new("image", "A picture the presentation holds, read only.");
        kind.Add(new Row<IPPImage, string>("contentType", "The picture's content type, such as image/png.", ValueKinds.Text, i => i.ContentType));
        kind.Add(new Row<IPPImage, int>("width", "The width in pixels; 0 when the engine cannot tell.", ValueKinds.Integer, i => i.Width));
        kind.Add(new Row<IPPImage, int>("height", "The height in pixels; 0 when the engine cannot tell.", ValueKinds.Integer, i => i.Height));
        kind.Add(new Row<IPPImage, int>("sizeBytes", "The size of the picture's bytes.", ValueKinds.Integer, i => i.BinaryData.Length));
        return kind;
    }

    public static Locator<Presentation, IPPImage> Images() => new(
        "image",
        [SlidesValues.Ordinal],
        (p, image) => [SlidesValues.Key(All(p).IndexOf(image))],
        (p, key) => SlidesValues.At(All(p), key[0]))
    {
        List = p => All(p),
    };

    /// <summary>The address of the picture a picture frame shows, or null.</summary>
    public static string? AddressOf(IPictureFrame frame)
    {
        // The collection is built on first use, and a frame finds its picture only in a built one.
        List<IPPImage> images = All(frame.AsISlideComponent.Presentation!);
        return frame.PictureFormat?.Picture.Image is { } image ? SlidesValues.Address("image", images.IndexOf(image)) : null;
    }
}

using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>An image of a presentation with its 0-based position among image entries.</summary>
internal sealed record PresentationImage(IPPImage Engine, int Index);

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

    public static ObjectKind<PresentationImage> Image()
    {
        ObjectKind<PresentationImage> kind = new("image", "A picture the presentation holds, read only.");
        kind.Add(new Row<PresentationImage, string>("contentType", "The picture's content type, such as image/png.", ValueKinds.Text, i => i.Engine.ContentType));
        kind.Add(new Row<PresentationImage, int>("width", "The width in pixels; 0 when the engine cannot tell.", ValueKinds.Integer, i => i.Engine.Width));
        kind.Add(new Row<PresentationImage, int>("height", "The height in pixels; 0 when the engine cannot tell.", ValueKinds.Integer, i => i.Engine.Height));
        kind.Add(new Row<PresentationImage, int>("sizeBytes", "The size of the picture's bytes.", ValueKinds.Integer, i => i.Engine.BinaryData.Length));
        return kind;
    }

    public static Locator<Presentation, PresentationImage> Images() =>
        Locators.ByPosition<Presentation, PresentationImage>("image", Listed, static (_, image) => image.Index);

    /// <summary>The address of the picture a picture frame shows, or null.</summary>
    public static string? AddressOf(IPictureFrame frame)
    {
        // The collection is built on first use, and a frame finds its picture only in a built one.
        IImageCollection images = frame.AsISlideComponent.Presentation!.Images;
        _ = images.Count;
        if (frame.PictureFormat?.Picture.Image is not { } target)
        {
            return null;
        }

        int index = 0;
        foreach (IPPImage image in images.AsIEnumerable)
        {
            if (!Extensions.ContainsKey(image.ContentType))
            {
                continue;
            }

            if (EqualityComparer<IPPImage>.Default.Equals(image, target))
            {
                return $"image/{Locators.Ordinal(index)}";
            }

            index++;
        }

        return null;
    }

    private static IEnumerable<PresentationImage> Listed(Presentation presentation)
    {
        int index = 0;
        foreach (IPPImage image in presentation.Images.AsIEnumerable)
        {
            if (Extensions.ContainsKey(image.ContentType))
            {
                yield return new PresentationImage(image, index++);
            }
        }
    }
}

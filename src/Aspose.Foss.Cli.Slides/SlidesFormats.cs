using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss.Export;

namespace Aspose.Foss.Cli.Slides;

internal static class SlidesFormats
{
    public static readonly Format Pptx = new("pptx", ".pptx");

    public static readonly Format Ppsx = new("ppsx", ".ppsx");

    public static readonly Format Potx = new("potx", ".potx");

    public static readonly IReadOnlyList<Format> All = [Pptx, Ppsx, Potx];

    public static SaveFormat SaveFormatOf(Format format) => format.Id switch
    {
        "ppsx" => SaveFormat.Ppsx,
        "potx" => SaveFormat.Potx,
        _ => SaveFormat.Pptx,
    };

    /// <summary>The engine reads all three as one format, so only the extension tells them apart.</summary>
    public static Format OfPath(string path)
    {
        string extension = Path.GetExtension(path);
        return All.First(format => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }
}

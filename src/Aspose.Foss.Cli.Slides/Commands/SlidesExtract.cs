using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.Slides.Table;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides;

internal static class SlidesExtract
{
    public static CommandSpec Spec { get; } = new CommandSpec<ExtractResult>(
        "extract",
        "Write the presentation's pictures as they are stored, one file image-<n><extension> each.",
        [
            new("file", "The presentation.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = SlidesFormats.All },
            new("what", "What to extract.", ParameterKind.Choice) { Required = true, Choices = ["images"] },
        ],
        OutputKind.Directory,
        Extract);

    private static ExtractResult Extract(Call call)
    {
        using Presentation presentation = SlidesDocuments.Load(call.Args.Get<string>("file"));
        List<IPPImage> images = ImageKinds.All(presentation);
        var items = new List<ExtractedItem>();
        for (int index = 0; index < images.Count; index++)
        {
            string ordinal = Locators.Ordinal(index);
            string file = $"image-{ordinal}{ImageKinds.Extensions[images[index].ContentType]}";
            File.WriteAllBytes(Path.Combine(call.Stage!, file), images[index].BinaryData);
            items.Add(new ExtractedItem(file, $"image/{ordinal}"));
        }

        return new ExtractResult("images", items);
    }
}

/// <param name="File">The file's name in the output directory.</param>
/// <param name="At">The address of the object it came from.</param>
internal sealed record ExtractedItem(string File, string At);

internal sealed record ExtractResult(string What, IReadOnlyList<ExtractedItem> Items);

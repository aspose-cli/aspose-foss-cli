using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Devices;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfRender
{
    public static CommandSpec Spec { get; } = new CommandSpec<RenderResult>(
        "render",
        "Render pages to images with the engine's managed renderer, one file page-<number>.<extension> per page.",
        [
            InputDocument.File,
            new("to", "The image format.", ParameterKind.Format) { Required = true, Formats = [PdfFormats.Png, PdfFormats.Jpeg] },
            new("dpi", "The resolution in dots per inch.", ParameterKind.Integer) { Min = 72, Max = 600, Default = 150 },
            new("pages", "The pages to render, such as 1-3,5, in ascending order, each page once; every page when not given.", ParameterKind.Text),
            InputDocument.Password,
        ],
        OutputKind.Directory,
        Render);

    private static RenderResult Render(Call call)
    {
        Format format = call.Args.Get<Format>("to");
        // A list that is not well formed is refused as such, whatever the file holds.
        PageList? list = call.Args.Has("pages") ? PageList.Parse(call.Args.Get<string>("pages")) : null;
        using Document document = InputDocument.Open(call.Args);
        int count = document.Pages.Count;
        IReadOnlyList<int> pages = list is null ? [.. Enumerable.Range(1, count)] : list.In(count);
        ImageDevice device = Device(format, new Resolution(call.Args.Get<int>("dpi")));
        foreach (int number in pages)
        {
            device.Process(document.Pages[number], Path.Combine(call.Stage!, $"page-{number}{format.Extensions[0]}"));
        }

        return new RenderResult(format.Id, pages);
    }

    // The managed renderer draws the same on every system; the engine's default on Windows is GDI+.
    private static ImageDevice Device(Format format, Resolution resolution) => format == PdfFormats.Png
        ? new PngDevice(new SoftwarePageRenderer(), resolution)
        : new JpegDevice(new SoftwarePageRenderer(), resolution);
}

/// <param name="Pages">The page numbers rendered, ascending.</param>
internal sealed record RenderResult(string Format, IReadOnlyList<int> Pages);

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
            new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf] },
            new("to", "The image format.", ParameterKind.Format) { Required = true, Formats = [PdfFormats.Png, PdfFormats.Jpeg] },
            new("dpi", "The resolution in dots per inch.", ParameterKind.Integer) { Min = 72, Max = 600, Default = 150 },
            new("pages", "The pages to render, such as 1-3,5; every page when not given.", ParameterKind.Text),
            new("password", "The password that opens the file.", ParameterKind.Secret),
        ],
        OutputKind.Directory,
        Render);

    private static RenderResult Render(Call call)
    {
        Format format = call.Args.Get<Format>("to");
        using Document document = PdfDocuments.Load(call.Args.Get<string>("file"), call.Args.Has("password") ? call.Args.Get<Secret>("password") : null);
        int count = document.Pages.Count;
        IReadOnlyList<int> pages = call.Args.Has("pages") ? PageList.Parse(call.Args.Get<string>("pages")).In(count) : [.. Enumerable.Range(1, count)];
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

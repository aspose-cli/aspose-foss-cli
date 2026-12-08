using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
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
        IReadOnlyList<int> pages = call.Args.Has("pages") ? Pages(call.Args.Get<string>("pages"), count) : [.. Enumerable.Range(1, count)];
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

    /// <summary>The pages a list such as 1-3,5 names, ascending, each once.</summary>
    private static IReadOnlyList<int> Pages(string written, int count)
    {
        // The whole list is read before any page is looked for: a list that is not well formed is refused as such.
        (BigInteger First, BigInteger Last)[] ranges = [.. written.Split(',').Select(part => Range(part, written))];
        var pages = new SortedSet<int>();
        foreach ((BigInteger first, BigInteger last) in ranges)
        {
            if (last > count)
            {
                throw PageNotFound(BigInteger.Max(first, count + 1), count);
            }

            pages.UnionWith(Enumerable.Range((int)first, (int)(last - first) + 1));
        }

        return [.. pages];
    }

    // A page number of any length is well formed; one past the document's pages is then a missing page, not a bad list.
    private static (BigInteger First, BigInteger Last) Range(string part, string written)
    {
        string[] ends = part.Split('-');
        if (ends.Length <= 2 && ends.All(IsPageNumber) && Number(ends[0]) <= Number(ends[^1]))
        {
            return (Number(ends[0]), Number(ends[^1]));
        }

        throw new CliError(ErrorCode.OPTION_INVALID, $"--pages expects page numbers and ranges such as 1-3,5, not '{written}'.",
            new JsonObject { ["requested"] = written });
    }

    private static bool IsPageNumber(string text) => text.Length > 0 && text[0] != '0' && text.All(char.IsAsciiDigit);

    private static BigInteger Number(string text) => BigInteger.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

    private static CliError PageNotFound(BigInteger page, int count) => new(
        ErrorCode.PAGE_NOT_FOUND,
        $"The document has no page {page}; it has {count} page(s).",
        new JsonObject { ["requested"] = page.ToString(CultureInfo.InvariantCulture), ["available"] = count == 0 ? "" : $"1-{count}" });
}

/// <param name="Pages">The page numbers rendered, ascending.</param>
internal sealed record RenderResult(string Format, IReadOnlyList<int> Pages);

using System.Text;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfExtract
{
    // Each kind writes its files in the document's order and returns them; the file names never come from the document.
    private static readonly IReadOnlyDictionary<string, Func<Document, string, IReadOnlyList<ExtractedItem>>> Kinds =
        new Dictionary<string, Func<Document, string, IReadOnlyList<ExtractedItem>>>
        {
            ["images"] = Images,
            ["attachments"] = Attachments,
            ["tables"] = Tables,
            ["form-json"] = (document, directory) => FormData(document, directory, "form.json", static (form, stream) => form.ExportJson(stream)),
            ["form-fdf"] = (document, directory) => FormData(document, directory, "form.fdf", static (form, stream) => form.ExportFdf(stream)),
            ["form-xfdf"] = (document, directory) => FormData(document, directory, "form.xfdf", static (form, stream) => form.ExportXfdf(stream)),
        };

    public static CommandSpec Spec { get; } = new CommandSpec<ExtractResult>(
        "extract",
        "Write what a document holds into a directory: page images as PNG, attachments as they are stored, the tables the engine recognises as CSV, or the form data as the engine exports it.",
        [
            new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf] },
            new("what", "What to extract.", ParameterKind.Choice) { Required = true, Choices = [.. Kinds.Keys] },
            new("password", "The password that opens the file.", ParameterKind.Secret),
        ],
        OutputKind.Directory,
        Extract);

    private static ExtractResult Extract(Call call)
    {
        string what = call.Args.Get<string>("what");
        using Document document = InputDocument.Open(call.Args);
        return new ExtractResult(what, Kinds[what](document, call.Stage!));
    }

    // Every placement is one picture: an image drawn twice is written twice.
    private static IReadOnlyList<ExtractedItem> Images(Document document, string directory)
    {
        var items = new List<ExtractedItem>();
        for (int page = 1; page <= document.Pages.Count; page++)
        {
            var absorber = new ImagePlacementAbsorber();
            absorber.Visit(document.Pages[page]);
            foreach (ImagePlacement placement in absorber.ImagePlacements)
            {
                string file = $"image-{items.Count + 1}.png";
                XImage image = placement.Image
                    ?? throw new CliError(ErrorCode.ENGINE_ERROR, $"The engine gives no image for picture {items.Count + 1} on page {page}.");
                using FileStream output = File.Create(Path.Combine(directory, file));
                image.Save(output, Aspose.Pdf.Drawing.ImageFormat.Png);
                items.Add(new ExtractedItem(file, $"page/{page}"));
            }
        }

        return items;
    }

    private static IReadOnlyList<ExtractedItem> Attachments(Document document, string directory)
    {
        var items = new List<ExtractedItem>();
        foreach (FileSpecification attachment in document.EmbeddedFiles)
        {
            int number = items.Count + 1;
            string file = $"attachment-{number}{Extension(attachment.UnicodeName ?? attachment.Name)}";
            using Stream contents = attachment.Contents
                ?? throw new CliError(ErrorCode.ENGINE_ERROR, $"The engine gives no contents for attachment {number}.");
            using FileStream output = File.Create(Path.Combine(directory, file));
            contents.CopyTo(output);
            items.Add(new ExtractedItem(file, $"attachment/{number}"));
        }

        return items;
    }

    // The name is the document's: only an extension of ASCII letters and digits is kept, never a path or anything else in it.
    private static string Extension(string? name)
    {
        int dot = name?.LastIndexOf('.') ?? -1;
        string extension = dot < 0 ? "" : name![(dot + 1)..];
        return extension.Length > 0 && extension.All(char.IsAsciiLetterOrDigit) ? "." + extension : "";
    }

    private static IReadOnlyList<ExtractedItem> Tables(Document document, string directory)
    {
        var items = new List<ExtractedItem>();
        for (int page = 1; page <= document.Pages.Count; page++)
        {
            var absorber = new TableAbsorber();
            absorber.Visit(document.Pages[page]);
            foreach (AbsorbedTable table in absorber.TableList)
            {
                string file = $"table-{items.Count + 1}.csv";
                File.WriteAllText(Path.Combine(directory, file), Csv(table), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                items.Add(new ExtractedItem(file, $"page/{page}"));
            }
        }

        return items;
    }

    // RFC 4180: a field with a quote, comma or line break is quoted, a quote inside is doubled, every row ends with CRLF.
    private static string Csv(AbsorbedTable table)
    {
        var csv = new StringBuilder();
        foreach (AbsorbedRow row in table.RowList)
        {
            csv.AppendJoin(',', row.CellList.Select(static cell => Field(string.Concat(cell.TextFragments.Select(static fragment => fragment.Text)))));
            csv.Append("\r\n");
        }

        return csv.ToString();
    }

    private static string Field(string text) =>
        text.AsSpan().IndexOfAny("\",\r\n") < 0 ? text : $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    // A document has form data when the engine names a field, an XFA-only form included.
    private static IReadOnlyList<ExtractedItem> FormData(Document document, string directory, string file, Action<Aspose.Pdf.Facades.Form, Stream> export)
    {
        var form = new Aspose.Pdf.Facades.Form(document);
        if (form.FieldNames.Length == 0)
        {
            return [];
        }

        using (FileStream output = File.Create(Path.Combine(directory, file)))
        {
            export(form, output);
        }

        return [new ExtractedItem(file, "document")];
    }
}

/// <param name="Items">The files written, in the document's order.</param>
internal sealed record ExtractResult(string What, IReadOnlyList<ExtractedItem> Items);

/// <param name="File">The file's name in the output directory.</param>
/// <param name="At">The address of the object it comes from.</param>
internal sealed record ExtractedItem(string File, string At);

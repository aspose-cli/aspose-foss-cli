using System.Text.Json.Nodes;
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
            ["form-json"] = (document, directory) => FormData(document, directory, "form.json", static (form, stream) => form.ExportJson(stream)),
            ["form-fdf"] = (document, directory) => FormData(document, directory, "form.fdf", Fdf),
            ["form-xfdf"] = (document, directory) => FormData(document, directory, "form.xfdf", static (form, stream) => form.ExportXfdf(stream)),
        };

    /// <summary>Longer than any extension in use; a document cannot make a file name too long to create.</summary>
    private const int MaxExtension = 10;

    public static CommandSpec Spec { get; } = new CommandSpec<ExtractResult>(
        "extract",
        "Write what a document holds into a directory: page images as PNG, attachments as they are stored, or the form data as the engine exports it.",
        [
            InputDocument.File,
            new("what", "What to extract.", ParameterKind.Choice) { Required = true, Choices = [.. Kinds.Keys] },
            InputDocument.Password,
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
            string file = $"attachment-{number}{Extension(attachment.GetFileName())}";
            using Stream contents = attachment.Contents
                ?? throw new CliError(ErrorCode.ENGINE_ERROR, $"The engine gives no contents for attachment {number}.");
            using FileStream output = File.Create(Path.Combine(directory, file));
            contents.CopyTo(output);
            items.Add(new ExtractedItem(file, $"attachment/{number}"));
        }

        return items;
    }

    // The name is the document's: only a short extension of ASCII letters and digits is kept, never a path or anything else in it.
    private static string Extension(string? name)
    {
        int dot = name?.LastIndexOf('.') ?? -1;
        string extension = dot < 0 ? "" : name![(dot + 1)..];
        return extension.Length is > 0 and <= MaxExtension && extension.All(char.IsAsciiLetterOrDigit) ? "." + extension : "";
    }

    // A document has form data when the engine names a field, an XFA-only form included.
    private static IReadOnlyList<ExtractedItem> FormData(Document document, string directory, string file, Action<Aspose.Pdf.Facades.Form, Stream> export)
    {
        using var form = new Aspose.Pdf.Facades.Form(document);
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

    private static void Fdf(Aspose.Pdf.Facades.Form form, Stream output)
    {
        string? field = form.FieldNames.FirstOrDefault(name => !KeptInFdf(name) || !KeptInFdf(form.GetField(name)));
        if (field is not null)
        {
            var details = new JsonObject();
            Undeclared.Describe(details, "form-fdf", ["form-json", "form-xfdf"]);
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"The name or the value of the field {field} holds a character an FDF does not keep: one above U+00FF, which the engine writes as ?, "
                + "or a control character other than tab, line feed and carriage return, U+007F to U+00A0 or U+00AD, which a reader takes as another character or none; "
                + "extract form-json or form-xfdf instead.",
                details);
        }

        form.ExportFdf(output);
    }

    // The engine writes each character of an FDF string as its Latin-1 byte, with no /Encoding, and any other as ?.
    // A reader takes that byte in PDFDocEncoding, which reads it as the same character only for these: elsewhere it reads
    // A0 as €, 18 to 1F and 80 to 9E as other characters, and the other control bytes, 7F, 9F and AD as none. A bare carriage
    // return comes back as a line feed, as a line break in any PDF string does, which is not counted as other text.
    private static bool KeptInFdf(string? text) => text is null || text.All(static character =>
        character is '\t' or '\n' or '\r' or (>= ' ' and <= '~') or (>= '\u00A1' and <= '\u00FF' and not '\u00AD'));
}

/// <param name="Items">The files written, in the document's order.</param>
internal sealed record ExtractResult(string What, IReadOnlyList<ExtractedItem> Items);

/// <param name="File">The file's name in the output directory.</param>
/// <param name="At">The address of the object it comes from.</param>
internal sealed record ExtractedItem(string File, string At);

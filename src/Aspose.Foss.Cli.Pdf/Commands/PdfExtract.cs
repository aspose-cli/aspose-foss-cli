using System.Text.Json.Nodes;
using System.Xml;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Forms;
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
            ["form-json"] = (document, directory) => FormData(document, directory, "form-json", "form.json", static (form, stream) => form.ExportJson(stream)),
            ["form-fdf"] = (document, directory) => FormData(document, directory, "form-fdf", "form.fdf", Fdf),
            ["form-xfdf"] = (document, directory) => FormData(document, directory, "form-xfdf", "form.xfdf", Xfdf),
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
    private static IReadOnlyList<ExtractedItem> FormData(Document document, string directory, string what, string file, Action<Aspose.Pdf.Facades.Form, Stream> export)
    {
        using var form = new Aspose.Pdf.Facades.Form(document);
        if (form.FieldNames.Length == 0)
        {
            return [];
        }

        // The engine writes an XFA form's FDF and XFDF by looking each value up by name, so repeated XFA nodes come out
        // wrong: in an FDF each one under the first one's name with the last one's value, in an XFDF once for every pair.
        if (document.Form.IsXfa && what != "form-json")
        {
            throw Unsupported(what, ["form-json"],
                "The form is an XFA form, whose FDF and XFDF the engine writes by looking each value up by name, so that repeated XFA nodes "
                + "come out under wrong names or values.");
        }

        // An XFA form's exports read its XFA data, which keeps a list's selection apart from the AcroForm value.
        if (!document.Form.IsXfa && FormFields.Of(document).OfType<ChoiceField>().FirstOrDefault(LosesSelection) is { } list)
        {
            throw Unsupported(what, [],
                $"The selection of the field {list.FullName} is stored as an array of options, which the engine reads as no value: "
                + "form-json, form-fdf and form-xfdf would all write it empty.");
        }

        using (FileStream output = File.Create(Path.Combine(directory, file)))
        {
            export(form, output);
        }

        return [new ExtractedItem(file, "document")];
    }

    // The engine takes a choice field's value only from one text. A selection held as an array, as a list allowing
    // several holds it, gives no value, though the engine still reports the values selected; an option whose value is
    // empty, such as "Please select", is kept. Its indices can miss an option written as an indirect object.
    private static bool LosesSelection(ChoiceField field) =>
        string.IsNullOrEmpty(field.Value) && field.SelectedValues.ToArray() is { Length: > 1 } or [{ Length: > 0 }];

    private static void Fdf(Aspose.Pdf.Facades.Form form, Stream output)
    {
        string? field = form.FieldNames.FirstOrDefault(name => !KeptInFdf(name) || !KeptInFdf(form.GetField(name)));
        if (field is not null)
        {
            bool xfdf = form.FieldNames.All(name => KeptInXml(name) && KeptInXml(form.GetField(name)));
            throw Unsupported("form-fdf", xfdf ? ["form-json", "form-xfdf"] : ["form-json"],
                $"The name or the value of the field {field} holds text an FDF does not keep: a character above U+00FF, which the engine writes as ?; "
                + "a control character other than tab, line feed and carriage return, U+007F to U+00A0 or U+00AD, which a reader takes as another character or none; "
                + "or þÿ, ÿþ or ï»¿ at its start, which a reader takes as the mark of UTF-16 or UTF-8 text.");
        }

        form.ExportFdf(output);
    }

    private static void Xfdf(Aspose.Pdf.Facades.Form form, Stream output)
    {
        string? field = form.FieldNames.FirstOrDefault(name => !KeptInXml(name) || !KeptInXml(form.GetField(name)));
        if (field is not null)
        {
            throw Unsupported("form-xfdf", ["form-json"],
                $"The name or the value of the field {field} holds a character XML 1.0 forbids (such as a control character other than tab, line feed and carriage return), "
                + "which XFDF cannot write.");
        }

        form.ExportXfdf(output);
    }

    // XFDF is XML 1.0: BMP characters must pass XmlConvert.IsXmlChar, and astral characters must be valid surrogate pairs.
    private static bool KeptInXml(string? text)
    {
        if (text is null)
        {
            return true;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (char.IsHighSurrogate(character))
            {
                if (i + 1 >= text.Length || !char.IsLowSurrogate(text[++i]))
                {
                    return false;
                }
            }
            else if (char.IsLowSurrogate(character) || !XmlConvert.IsXmlChar(character))
            {
                return false;
            }
        }

        return true;
    }

    // The engine writes each character of an FDF string as its Latin-1 byte, with no /Encoding, and any other as ?.
    // A reader takes that byte in PDFDocEncoding, which reads it as the same character only for these: elsewhere it reads
    // A0 as €, 18 to 1F and 80 to 9E as other characters, and the other control bytes, 7F, 9F and AD as none. A bare carriage
    // return comes back as a line feed, as a line break in any PDF string does, which is not counted as other text.
    // A reader takes a string that begins with one of the marks as UTF-16 or UTF-8 text, as the engine's own FDF import does.
    private static bool KeptInFdf(string? text) => text is null || (!Marks.Any(mark => text.StartsWith(mark, StringComparison.Ordinal)) && text.All(static character =>
        character is '\t' or '\n' or '\r' or (>= ' ' and <= '~') or (>= '\u00A1' and <= '\u00FF' and not '\u00AD')));

    /// <summary>The characters written as the bytes FE FF, FF FE and EF BB BF.</summary>
    private static readonly string[] Marks = ["\u00FE\u00FF", "\u00FF\u00FE", "\u00EF\u00BB\u00BF"];

    private static CliError Unsupported(string what, string[] available, string message)
    {
        var details = new JsonObject();
        Undeclared.Describe(details, what, available);
        string full = available.Length == 0 ? message : $"{message} Available: {Undeclared.FormatAvailable(available)}.";
        return new CliError(ErrorCode.FEATURE_UNSUPPORTED, full, details);
    }
}

/// <param name="Items">The files written, in the document's order.</param>
internal sealed record ExtractResult(string What, IReadOnlyList<ExtractedItem> Items);

/// <param name="File">The file's name in the output directory.</param>
/// <param name="At">The address of the object it comes from.</param>
internal sealed record ExtractedItem(string File, string At);

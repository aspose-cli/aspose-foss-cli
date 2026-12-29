using System.Text;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Devices;
using Aspose.Pdf.PdfToMarkdown;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfConvert
{
    // The engine writes a PDF for a save it does not know, so every target names the engine call that really writes it.
    private static readonly IReadOnlyList<Target> Targets =
    [
        new(PdfFormats.Pdf, Plain(Pdf)),
        new(PdfFormats.Html, Plain(Html)),
        new(PdfFormats.Txt, Plain(Text)),
        new(PdfFormats.Tiff, Plain(Tiff)),
        .. PdfArchive.Levels.Keys.Select(static level => new Target(new Format(level, ".pdf"), (document, call) => Archive(document, call, level))),
        new(PdfFormats.Markdown, Plain((document, call) => document.Save(Path.Combine(call.Stage!, "document.md"), new MarkdownSaveOptions()))),
        new(PdfFormats.Svg, Plain((document, call) => document.Save(Path.Combine(call.Stage!, "document.svg"), SaveFormat.Svg))),
    ];

    public static CommandSpec Spec { get; } = new CommandSpec<ConvertResult>(
        "convert",
        "Open a document and save it in another format with the engine. Only --to pdf keeps the input's password; every other output is not encrypted.",
        [
            InputDocument.File with { Help = "The document, or a text file to lay out as one.", Formats = [PdfFormats.Pdf, PdfFormats.Txt] },
            new("to", "The format to write; md and svg write a directory.", ParameterKind.Format) { Required = true, Formats = [.. Targets.Select(static target => target.Format)] },
            InputDocument.Password,
        ],
        OutputKind.File,
        Convert);

    private static ConvertResult Convert(Call call)
    {
        Format format = call.Args.Get<Format>("to");
        using Document document = Open(call);
        string? log = Targets.Single(target => target.Format == format).Write(document, call);
        return new ConvertResult(format.Id, log);
    }

    private static Document Open(Call call)
    {
        string file = call.Args.Get<string>("file");
        if (!PdfFormats.Txt.Matches(file))
        {
            return InputDocument.Open(call.Args);
        }

        // Decode with the host's strict UTF-8/BOM rule so legacy code-page files are refused instead of turning into '?' / U+FFFD.
        string text = call.Inputs.ReadText(file);
        using var utf8 = new MemoryStream(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text));
        return new Document(utf8, new TxtLoadOptions());
    }

    private static void Pdf(Document document, Call call)
    {
        PdfDocuments.WarnOfSignatures(PdfDocuments.Signatures(document), call.Warn);
        document.Save(call.OutputFile, SaveFormat.Pdf);
    }

    // Saved to a stream, the engine puts every part into the one file; saved to a path, it writes a folder beside it.
    private static void Html(Document document, Call call)
    {
        using FileStream output = File.Create(call.OutputFile);
        document.Save(output, new HtmlSaveOptions { PartsEmbeddingMode = HtmlSaveOptions.PartsEmbeddingModes.EmbedAllIntoHtml });
    }

    private static void Text(Document document, Call call)
    {
        var absorber = new TextAbsorber();
        document.Pages.Accept(absorber);
        File.WriteAllText(call.OutputFile, absorber.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    // The managed renderer draws the same on every system; the engine's default on Windows is GDI+.
    private static void Tiff(Document document, Call call)
    {
        if (document.Pages.Count == 0)
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, "Converting to TIFF requires at least one page.");
        }

        using FileStream output = File.Create(call.OutputFile);
        new TiffDevice(new SoftwarePageRenderer(), new Resolution(150)).Process(document, output);
    }

    // A file named for a PDF/A level has to be one: the saved file is reopened and must pass the engine's own check.
    private static string? Archive(Document document, Call call, string level)
    {
        PdfFormat format = PdfArchive.Levels[level];
        (bool converted, string log) = PdfArchive.Logged(stream => document.Convert(stream, format, ConvertErrorAction.Delete));
        if (!converted)
        {
            throw Failed($"The engine could not convert the document to {level}.", log);
        }

        document.Save(call.OutputFile, SaveFormat.Pdf);
        using var saved = new Document(call.OutputFile);
        (bool valid, string check) = PdfArchive.Logged(stream => saved.Validate(stream, format));
        if (!valid)
        {
            throw Failed($"The converted document does not pass the engine's {level} validation.", check);
        }

        return log.Length == 0 ? null : log;
    }

    private static CliError Failed(string message, string log) => new(ErrorCode.ENGINE_ERROR, message, new JsonObject { ["log"] = log });

    private static Func<Document, Call, string?> Plain(Action<Document, Call> write) => (document, call) =>
    {
        write(document, call);
        return null;
    };

    private sealed record Target(Format Format, Func<Document, Call, string?> Write);
}

/// <param name="Format">The format written.</param>
/// <param name="Log">For a PDF/A level, the engine's conversion log: what it changed.</param>
internal sealed record ConvertResult(string Format, string? Log);

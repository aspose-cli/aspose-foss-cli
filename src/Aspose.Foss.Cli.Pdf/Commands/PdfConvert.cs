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
        new(PdfFormats.PdfA1b, (document, call) => Archive(document, call, PdfFormats.PdfA1b)),
        new(PdfFormats.PdfA2b, (document, call) => Archive(document, call, PdfFormats.PdfA2b)),
        new(PdfFormats.PdfA3b, (document, call) => Archive(document, call, PdfFormats.PdfA3b)),
        new(PdfFormats.Markdown, Plain((document, call) => document.Save(Path.Combine(call.Stage!, "document.md"), new MarkdownSaveOptions()))),
        new(PdfFormats.Svg, Plain((document, call) => document.Save(Path.Combine(call.Stage!, "document.svg"), SaveFormat.Svg))),
    ];

    public static CommandSpec Spec { get; } = new CommandSpec<ConvertResult>(
        "convert",
        "Open a document and save it in another format with the engine. Only --to pdf keeps the input's password; every other output is not encrypted.",
        [
            new("file", "The document, or a text file to lay out as one.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf, PdfFormats.Txt] },
            new("to", "The format to write; md and svg write a directory.", ParameterKind.Format) { Required = true, Formats = [.. Targets.Select(static target => target.Format)] },
            new("password", "The password that opens the file.", ParameterKind.Secret),
        ],
        OutputKind.File,
        Convert);

    private static ConvertResult Convert(Call call)
    {
        Format format = call.Args.Get<Format>("to");
        using Document document = Open(call.Args);
        string? log = Targets.Single(target => target.Format == format).Write(document, call);
        return new ConvertResult(format.Id, log);
    }

    private static Document Open(Args args)
    {
        string file = args.Get<string>("file");
        return PdfFormats.Txt.Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
            ? new Document(file, new TxtLoadOptions())
            : InputDocument.Open(args);
    }

    private static string OutputFile(Call call) => Path.Combine(call.Stage!, call.FileName!);

    private static void Pdf(Document document, Call call)
    {
        PdfDocuments.WarnOfSignatures(PdfDocuments.Signatures(document), call.Warn);
        document.Save(OutputFile(call), SaveFormat.Pdf);
    }

    // Saved to a stream, the engine puts every part into the one file; saved to a path, it writes a folder beside it.
    private static void Html(Document document, Call call)
    {
        using FileStream output = File.Create(OutputFile(call));
        document.Save(output, new HtmlSaveOptions { PartsEmbeddingMode = HtmlSaveOptions.PartsEmbeddingModes.EmbedAllIntoHtml });
    }

    private static void Text(Document document, Call call)
    {
        var absorber = new TextAbsorber();
        document.Pages.Accept(absorber);
        File.WriteAllText(OutputFile(call), absorber.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    // The managed renderer draws the same on every system; the engine's default on Windows is GDI+.
    private static void Tiff(Document document, Call call)
    {
        using FileStream output = File.Create(OutputFile(call));
        new TiffDevice(new SoftwarePageRenderer(), new Resolution(150)).Process(document, output);
    }

    // A file named for a PDF/A level has to be one: the saved file is reopened and must pass the engine's own check.
    private static string? Archive(Document document, Call call, Format format)
    {
        PdfFormat level = PdfArchive.Levels[format.Id];
        (bool converted, string log) = PdfArchive.Logged(stream => document.Convert(stream, level, ConvertErrorAction.Delete));
        if (!converted)
        {
            throw Failed($"The engine could not convert the document to {format.Id}.", log);
        }

        document.Save(OutputFile(call), SaveFormat.Pdf);
        using var saved = new Document(OutputFile(call));
        (bool valid, string check) = PdfArchive.Logged(stream => saved.Validate(stream, level));
        if (!valid)
        {
            throw Failed($"The converted document does not pass the engine's {format.Id} validation.", check);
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

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfMerge
{
    public static CommandSpec Spec { get; } = new CommandSpec<MergeResult>(
        "merge",
        "Join documents into one, in the order given. The result is always saved anew by the engine, for one document too: a digital signature is not kept.",
        [
            new("file", "The documents, in order.", ParameterKind.InputFile)
            {
                Positional = true,
                Required = true,
                Repeatable = true,
                Formats = [PdfFormats.Pdf],
            },
        ],
        OutputKind.File,
        Merge) { Writes = [PdfFormats.Pdf] };

    private static MergeResult Merge(Call call)
    {
        string output = call.OutputFile;
        PdfDocuments.WarnOfSignatures(Join(call.Args.All<string>("file"), output), call.Warn);
        using Document merged = PdfDocuments.Load(output, null);
        return new MergeResult(merged.Pages.Count);
    }

    /// <returns>The number of signatures the documents held.</returns>
    /// <remarks>Every source stays open until the save, which may still read the pages it appended.</remarks>
    private static int Join(IReadOnlyList<string> files, string output)
    {
        var documents = new List<Document>();
        try
        {
            foreach (string file in files)
            {
                documents.Add(Open(file));
            }

            int signed = documents.Sum(PdfDocuments.Signatures);
            if (documents[0].IsEncrypted)
            {
                // Merge takes no password; decrypt an owner-password-only first input so output encryption never depends on input order.
                documents[0].Decrypt();
            }

            foreach (Document next in documents.Skip(1))
            {
                documents[0].Pages.Add(next.Pages);
            }

            documents[0].Save(output, SaveFormat.Pdf);
            return signed;
        }
        finally
        {
            documents.ForEach(static document => document.Dispose());
        }
    }

    // Of many inputs, the error has to say which one the engine could not open.
    private static Document Open(string file)
    {
        try
        {
            return PdfDocuments.Load(file, null);
        }
        catch (Exception unopened) when (unopened is not CliError)
        {
            CliError error = PdfDocuments.Translate(unopened) ?? CliError.FromEngine(unopened);
            JsonObject details = error.Details ?? new JsonObject();
            details["path"] = file;
            throw new CliError(error.Code, $"{file}: {error.Message}", details);
        }
    }
}

/// <param name="PageCount">The pages of the written document, as it reads back.</param>
internal sealed record MergeResult(int PageCount);

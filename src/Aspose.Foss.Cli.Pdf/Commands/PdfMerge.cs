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
        Merge) { Writes = PdfFormats.Pdf };

    private static MergeResult Merge(Call call)
    {
        string output = Path.Combine(call.Stage!, call.FileName!);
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
                documents.Add(PdfDocuments.Load(file, null));
            }

            int signed = documents.Sum(PdfDocuments.Signatures);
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
}

/// <param name="PageCount">The pages of the written document, as it reads back.</param>
internal sealed record MergeResult(int PageCount);

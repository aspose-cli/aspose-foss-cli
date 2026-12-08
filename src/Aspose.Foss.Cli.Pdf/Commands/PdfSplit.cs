using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Optimization;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfSplit
{
    public static CommandSpec Spec { get; } = new CommandSpec<SplitResult>(
        "split",
        "Write one document part-<n>.pdf for each page list, in the order given. A part shows only its pages and keeps the input's password and restrictions; it can still hold an image of another page where pages share their resources, so it is no way to remove content.",
        [
            new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf] },
            new("pages", "The pages of one part, such as 1-3,5; give it once for each part.", ParameterKind.Text) { Required = true, Repeatable = true },
            new("password", "The password that opens the file.", ParameterKind.Secret),
        ],
        OutputKind.Directory,
        Split);

    private static SplitResult Split(Call call)
    {
        PageList[] lists = [.. call.Args.All<string>("pages").Select(PageList.Parse)];
        using Document source = InputDocument.Open(call.Args);
        PdfDocuments.WarnOfSignatures(PdfDocuments.Signatures(source), call.Warn);
        var parts = new List<Part>();
        foreach (PageList list in lists)
        {
            IReadOnlyList<int> pages = list.In(source.Pages.Count);
            string file = $"part-{parts.Count + 1}.pdf";
            Write(source, pages, InputDocument.Password(call.Args), Path.Combine(call.Stage!, file));
            parts.Add(new Part(file, pages));
        }

        return new SplitResult(parts);
    }

    private static void Write(Document source, IReadOnlyList<int> pages, Secret? password, string path)
    {
        using var copied = new MemoryStream();
        using (var part = new Document())
        {
            part.Pages.Add([.. pages.Select(number => source.Pages[number])]);
            part.Save(copied, SaveFormat.Pdf);
        }

        // A copied page can share one resource dictionary with every page of the source and so keep their images reachable.
        // The engine prunes what the part's content never names only in a saved file, so the copy is read again first.
        copied.Position = 0;
        using var pruned = new Document(copied);
        pruned.OptimizeResources(new OptimizationOptions { RemoveUnusedObjects = true, RemoveUnusedStreams = true, LinkDuplicateStreams = false });
        if (source.IsEncrypted)
        {
            // The owner password cannot be read from the source: the engine gives each part one that no one knows.
            pruned.Encrypt(password?.Reveal() ?? "", "", (Permissions)source.Permissions, source.CryptoAlgorithm!.Value);
        }

        pruned.Save(path, SaveFormat.Pdf);
    }
}

/// <param name="Parts">One for each page list, in the order given.</param>
internal sealed record SplitResult(IReadOnlyList<Part> Parts);

/// <param name="File">The part's name in the output directory.</param>
/// <param name="Pages">The pages of the source it holds, ascending.</param>
internal sealed record Part(string File, IReadOnlyList<int> Pages);

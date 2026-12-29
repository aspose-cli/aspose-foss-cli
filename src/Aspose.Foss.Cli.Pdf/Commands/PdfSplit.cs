using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfSplit
{
    public static CommandSpec Spec { get; } = new CommandSpec<SplitResult>(
        "split",
        "Write one document part-<n>.pdf for each page list, in the order given. A part shows only its pages and keeps the input's password and restrictions; it can still hold the text, images and drawings of other pages where pages share their resources, so it is no way to remove content.",
        [
            InputDocument.File,
            new("pages", "The pages of one part, such as 1-3,5, written in ascending order, each page once; give it once for each part.", ParameterKind.Text) { Required = true, Repeatable = true },
            InputDocument.Password,
        ],
        OutputKind.Directory,
        Split);

    private static SplitResult Split(Call call)
    {
        PageList[] lists = [.. call.Args.All<string>("pages").Select(PageList.Parse)];
        using Document source = InputDocument.Open(call.Args);
        // A part with a page the document lacks refuses the command before any part is written.
        IReadOnlyList<int>[] selected = [.. lists.Select(list => list.In(source.Pages.Count))];
        PdfDocuments.WarnOfSignatures(PdfDocuments.Signatures(source), call.Warn);
        string userPassword = UserPassword(call.Args, source);
        var parts = new List<Part>();
        foreach (IReadOnlyList<int> pages in selected)
        {
            string file = $"part-{parts.Count + 1}.pdf";
            Write(source, pages, userPassword, Path.Combine(call.Stage!, file));
            parts.Add(new Part(file, pages));
        }

        return new SplitResult(parts);
    }

    // The part is saved as copied. The engine's pruning of unused streams also drops resources a page still
    // draws, such as a pattern or a soft mask named only in a shared resource dictionary, and the page loses them.
    private static void Write(Document source, IReadOnlyList<int> pages, string userPassword, string path)
    {
        using var part = new Document();
        part.Pages.Add([.. pages.Select(number => source.Pages[number])]);
        if (source.IsEncrypted)
        {
            if (source.CryptoAlgorithm is not { } algorithm)
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    "The engine does not report the document's encryption algorithm, so split cannot preserve its encryption.");
            }

            // The owner password cannot be read from the source: the engine gives each part one that no one knows.
            part.Encrypt(userPassword, "", (Permissions)source.Permissions, algorithm);
        }

        part.Save(path, SaveFormat.Pdf);
    }

    // The engine's EncryptionInfo.HasUserPassword is always false, so probe whether the input opens without a password
    // to avoid turning an owner-password-only document into one locked by a user password.
    private static string UserPassword(Args args, Document source)
    {
        if (!source.IsEncrypted)
        {
            return "";
        }

        Secret? password = InputDocument.PasswordOf(args);
        if (password is null || OpensWithoutPassword(args.Get<string>("file")))
        {
            return "";
        }

        return password.Reveal();
    }

    private static bool OpensWithoutPassword(string file)
    {
        try
        {
            using var probe = new Document(file);
            return true;
        }
        catch (InvalidPasswordException)
        {
            return false;
        }
    }
}

/// <param name="Parts">One for each page list, in the order given.</param>
internal sealed record SplitResult(IReadOnlyList<Part> Parts);

/// <param name="File">The part's name in the output directory.</param>
/// <param name="Pages">The pages of the source it holds, ascending.</param>
internal sealed record Part(string File, IReadOnlyList<int> Pages);

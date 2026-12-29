using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfActions
{
    public static IEnumerable<TableAction<Document>> All => [AddText(), InsertPages(), Encrypt(), Decrypt()];

    private static TableAction<Document> AddText() => new(
        "add_text",
        "Writes one line of text on a page at x, y, upright on the page as displayed.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("text", "The text.", ValueKinds.Text),
            Argument.Value("x", "Where it starts on the page as displayed, in points, in the coordinates of the page's rect.", ValueKinds.Number),
            Argument.Value("y", "The height of the line on the page as displayed, in points, in the coordinates of the page's rect.", ValueKinds.Number),
        ],
        (document, args) =>
        {
            Page page = args.Get<Page>("page");
            var fragment = new TextFragment(args.Get<string>("text")) { Position = new Position(args.Get<double>("x"), args.Get<double>("y")) };
            new TextBuilder(page).AppendText(fragment);
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}");
        });

    private static TableAction<Document> InsertPages() => new(
        "insert_pages",
        "Appends every page of another document; returns how many pages were added.",
        [Argument.Document("source", "The document whose pages are appended.", password: "sourcePasswordEnv")],
        (document, args) =>
        {
            int before = document.Pages.Count;
            Document source = args.Get<Document>("source");
            PdfDocuments.CountSourceSignatures(document, source);
            document.Pages.Add(source.Pages);
            return new Effect(Returned: JsonValue.Create(document.Pages.Count - before));
        });

    private static TableAction<Document> Encrypt() => new(
        "encrypt",
        "Encrypts the document with a password when it is saved.",
        [Argument.Password("passwordEnv", "The environment variable that holds the password.")],
        (document, args) =>
        {
            Secret password = args.Get<Secret>("passwordEnv");
            // The caller holds one password, so it is the owner password too; the engine would otherwise make up one nobody knows.
            // AES-256 (PDF 2.0/R6) keeps UTF-8 passwords and avoids AES-128's 32-byte truncation and Latin-1 '?' collapse.
            document.Encrypt(password.Reveal(), password.Reveal(), algorithm: CryptoAlgorithm.AESx256);
            return new Effect { PasswordChanged = true, Password = password };
        });

    private static TableAction<Document> Decrypt() => new(
        "decrypt",
        "Saves the document without encryption.",
        [],
        (document, args) =>
        {
            document.Decrypt();
            return new Effect { PasswordChanged = true };
        });
}

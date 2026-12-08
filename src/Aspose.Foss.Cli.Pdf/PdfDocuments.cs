using System.Runtime.CompilerServices;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Forms;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfDocuments
{
    public static DocumentAccess<Document> Access { get; } = new(PdfTable.Build, [PdfFormats.Pdf], Passwords: true, Open, Create, Save);

    private static readonly ConditionalWeakTable<Document, object> SignedWhenOpened = [];

    public static string EngineVersion() => typeof(Document).Assembly.GetName().Version!.ToString(3);

    public static Document Load(string path, Secret? password) =>
        password is null ? new Document(path) : new Document(path, password.Reveal());

    public static CliError? Translate(Exception exception) => exception switch
    {
        // The engine throws one type for a missing and a wrong password; only its message tells them apart.
        InvalidPasswordException wrong when wrong.Message.StartsWith("Incorrect password", StringComparison.Ordinal)
            => new CliError(ErrorCode.PASSWORD_INVALID, "The password does not open the document."),
        InvalidPasswordException => new CliError(ErrorCode.PASSWORD_REQUIRED, "The document is encrypted, and no password was given for it."),
        InvalidPdfFileFormatException notPdf => new CliError(ErrorCode.FILE_CORRUPT, $"The file is not a PDF the engine can read: {notPdf.Message}"),
        _ => null,
    };

    private static ILease<Document> Open(OpenRequest request)
    {
        Document document = Load(request.Path, request.Password);
        SignedWhenOpened.Add(document, Signatures(document));
        return new Lease(document, document.IsEncrypted);
    }

    private static ILease<Document> Create(Format format) => new Lease(new Document(), encrypted: false);

    // The password is the document's own: a plain save keeps the encryption it was opened with, and encrypt and decrypt change it.
    private static void Save(Document document, SaveRequest request)
    {
        // The count is the opened document's: an operation may have taken the signed fields away since.
        if (SignedWhenOpened.TryGetValue(document, out object? signed))
        {
            WarnOfSignatures((int)signed, request.Warn);
        }

        document.Save(request.Path, SaveFormat.Pdf);
    }

    public static int Signatures(Document document) =>
        document.Form.Fields.OfType<SignatureField>().Count(static field => field.Signature is not null);

    /// <summary>
    /// For every command that writes a PDF from others: the engine writes the whole file anew, so a
    /// signature over the bytes as they were cannot verify in the output.
    /// </summary>
    public static void WarnOfSignatures(int signed, Action<Warning> warn)
    {
        if (signed > 0)
        {
            warn(new Warning("SIGNATURES_INVALIDATED", $"The input held {signed} signature(s). The engine writes the whole file anew, so they do not verify in the output."));
        }
    }

    /// <summary>Every document the engine opens is a PDF; anything else it refuses to open.</summary>
    private sealed class Lease(Document document, bool encrypted) : ILease<Document>
    {
        public Document Document { get; } = document;

        public Format Format => PdfFormats.Pdf;

        public bool Encrypted { get; } = encrypted;

        public void Dispose() => Document.Dispose();
    }
}

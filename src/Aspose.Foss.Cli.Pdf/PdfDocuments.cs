using System.Runtime.CompilerServices;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Forms;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfDocuments
{
    public static DocumentAccess<Document> Access { get; } = new(PdfTable.Build, [PdfFormats.Pdf], Passwords: true, Open, Create, Save);

    /// <summary>Signatures held by a writable document and any sources inserted into it, captured before mutations can remove them.</summary>
    private static readonly ConditionalWeakTable<Document, SignatureBaseline> Signed = [];

    public static string EngineVersion() => typeof(Document).Assembly.GetName().Version!.ToString(3);

    public static Document Load(string path, Secret? password) =>
        password is null ? new Document(path) : new Document(path, password.Reveal());

    public static CliError? Translate(Exception exception) => exception switch
    {
        // The engine throws one type for a missing and a wrong password; only its message tells them apart.
        InvalidPasswordException wrong when wrong.Message.StartsWith("Incorrect password", StringComparison.Ordinal)
            => new CliError(ErrorCode.PASSWORD_INVALID, "The password does not open the document."),
        InvalidPasswordException => new CliError(ErrorCode.PASSWORD_REQUIRED, "The document is encrypted, and no password was given for it."),
        InvalidPdfFileFormatException notPdf => new CliError(ErrorCode.FILE_CORRUPT,
            $"The file is not a PDF the engine can read. It may be damaged, or a file of another format, such as a Word document, with this extension. The engine says: {notPdf.Message}"),
        _ => null,
    };

    private static Lease<Document> Open(OpenRequest request)
    {
        Document document = Load(request.Path, request.Password);
        if (request.ForWrite)
        {
            // Capture the input's own signatures once up front; read/search must not touch Form.Fields,
            // so a corrupt self-referencing form cannot break page reads.
            Signed.Add(document, new SignatureBaseline { Own = Signatures(document) });
        }

        return new Lease<Document>(document, document.IsEncrypted);
    }

    private static Lease<Document> Create(Format format) => new(new Document());

    // The password is the document's own: a plain save keeps the encryption it was opened with, and encrypt and decrypt change it.
    private static void Save(Document document, SaveRequest request)
    {
        if (Signed.TryGetValue(document, out SignatureBaseline? baseline))
        {
            WarnOfSignatures(baseline.Own + baseline.Sources, request.Warn);
        }

        document.Save(request.Path, SaveFormat.Pdf);
    }

    /// <summary>Adds the source's signatures before its pages are copied into the target document.</summary>
    public static void CountSourceSignatures(Document document, Document source) => Signed.GetOrCreateValue(document).Sources += Signatures(source);

    private sealed class SignatureBaseline
    {
        public int Own;
        public int Sources;
    }

    // Count every signed field, even one without a /T name, so SIGNATURES_INVALIDATED is never missed.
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
}

using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Facades;
using Aspose.Pdf.Forms;
using Aspose.Pdf.Security;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The signatures of the document, by the full name of the field that holds each; only signed fields.</summary>
internal static class Signatures
{
    public static void Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<Signed> signature = new("signature", "A digital signature, verified when it is read.");
        signature.Add(new Row<Signed, bool>("valid", "Whether the signed bytes are intact, checked offline without revocation data; a forgery reads false.", ValueKinds.Boolean, Verify));
        signature.Add(new Row<Signed, string>("signer", "The name of who signed.", ValueKinds.Text, s => s.Signature.Authority));
        signature.Add(new Row<Signed, DateTime>("date", "When it was signed, as the signature states it.", PdfValues.Moment, s => s.Signature.Date));
        signature.Add(new Row<Signed, string>("reason", "The reason given for signing.", ValueKinds.Text, s => s.Signature.Reason));
        signature.Add(new Row<Signed, string>("location", "Where it was signed.", ValueKinds.Text, s => s.Signature.Location));
        signature.Add(new Row<Signed, string>("contact", "How to reach who signed.", ValueKinds.Text, s => s.Signature.ContactInfo));

        table.Place(document, signature, Locator());
    }

    /// <summary>A signed field and its document, which verifying needs: only the document knows its password.</summary>
    internal sealed record Signed(Document Document, SignatureField Field)
    {
        public Signature Signature => Field.Signature!;
    }

    /// <summary>Every named signature field that holds a signature, without collapsing duplicate field names.</summary>
    internal static IEnumerable<SignatureField> SignedFields(Document document) =>
        document.Form.Fields.OfType<SignatureField>().Where(static f => f.Signature is not null && !string.IsNullOrEmpty(f.FullName));

    private static Locator<Document, Signed> Locator() => Locators.ByName<Document, Signed>("signature", All, static s => s.Field.FullName!);

    private static IEnumerable<Signed> All(Document document) =>
        SignedFields(document).Select(f => new Signed(document, f));

    /// <remarks>
    /// The engine's non-throwing, offline check: a forgery it detects is a verdict, not an exception. It goes
    /// through the document because the field's own check reads an encrypted file without its password.
    /// </remarks>
    private static bool Verify(Signed signed)
    {
        using var facade = new PdfFileSignature(signed.Document);
        SignatureName name = facade.GetSignatureNames().First(name => name.FullName == signed.Field.FullName);
        return facade.TryVerifySignature(name, out VerificationResult result) && result.State == VerificationState.Valid;
    }
}

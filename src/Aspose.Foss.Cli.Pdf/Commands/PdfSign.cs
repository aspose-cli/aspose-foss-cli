using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Facades;
using Aspose.Pdf.Forms;
using DrawingRectangle = System.Drawing.Rectangle;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfSign
{
    /// <summary>The error .NET reports on every system for a PKCS #12 password that does not open the file, the Win32 error 86.</summary>
    private const int WrongPassword = unchecked((int)0x80070056);

    public static CommandSpec Spec { get; } = new CommandSpec<SignResult>(
        "sign",
        "Add a PKCS#7 signature as a new revision, so the signatures already there stay valid. It is visible only when --rect is given; no time stamp is requested.",
        [
            InputDocument.File,
            new("certificate", "The PKCS #12 file with the certificate and its private key.", ParameterKind.InputFile) { Required = true, Formats = [PdfFormats.Certificate] },
            new("certificate-password", "The password of the certificate file; leave it out when the file has none.", ParameterKind.Secret),
            new("page", "The page the signature is placed on.", ParameterKind.Integer) { Min = 1, Default = 1 },
            new("rect", "Where the visible signature is drawn on the page as displayed, in points: \"<left> <bottom> <right> <top>\" as whole numbers, wholly within the page's rect. Its text stands upright, except on a page that inherits its rotation from the page tree, which read and render do not show: there it is turned.", ParameterKind.Text),
            new("reason", "Why the document is signed.", ParameterKind.Text),
            new("location", "Where it is signed.", ParameterKind.Text),
            new("contact", "How to reach the signer.", ParameterKind.Text),
            InputDocument.Password with { Help = "The password that opens the file; the signed file keeps it." },
        ],
        OutputKind.File,
        Sign) { Writes = [PdfFormats.Pdf] };

    private static SignResult Sign(Call call)
    {
        Rectangle? rect = call.Args.Has("rect") ? Rect(call.Args.Get<string>("rect")) : null;
        PKCS7Detached signature = Certificate(call.Args);
        signature.Reason = call.Args.Find<string>("reason") ?? "";
        signature.Location = call.Args.Find<string>("location") ?? "";
        signature.ContactInfo = call.Args.Find<string>("contact") ?? "";
        int page = call.Args.Get<int>("page");
        string output = call.OutputFile;

        string sigName;
        Document? document = InputDocument.Open(call.Args);
        try
        {
            if (page > document.Pages.Count)
            {
                throw PageList.PageNotFound(page, document.Pages.Count);
            }

            DrawingRectangle? placed = null;
            if (rect is not null)
            {
                Page target = document.Pages[page];
                RefuseBeside(target, page, rect, call.Args.Get<string>("rect"));
                Rectangle own = Pages.Own(target, rect);
                bool swapped;
                if (target.Rotate != Rotation.None)
                {
                    swapped = IsSwapped(target.Rotate);
                }
                else
                {
                    // The signer also sees a rotation the page inherits from the page tree, which only a copy of the page shows.
                    // Copying mutates its source document, so probe and dispose this instance before opening a clean one for signing.
                    swapped = InheritedSwap(target);
                    document.Dispose();
                    document = null;
                    document = InputDocument.Open(call.Args);
                }

                placed = swapped ? Whole(own.LLY, own.LLX, own.URY, own.URX) : Whole(own.LLX, own.LLY, own.URX, own.URY);
            }

            sigName = NextSignatureName(document);
            // Bound to the document, the facade appends the signature to the file as it was read.
            using var facade = new PdfFileSignature(document);
            Apply(facade, page, sigName, placed, signature);
            facade.Save(output);
        }
        finally
        {
            document?.Dispose();
        }

        VerifySigned(output, InputDocument.PasswordOf(call.Args), sigName);
        return new SignResult(Locators.Address("signature", sigName));
    }

    // The engine signs a box beside the page as well, and no viewer shows it.
    private static void RefuseBeside(Page page, int number, Rectangle rect, string written)
    {
        Rectangle shown = Pages.Shown(page);
        if (rect.LLX < shown.LLX || rect.LLY < shown.LLY || rect.URX > shown.URX || rect.URY > shown.URY)
        {
            throw new CliError(ErrorCode.OPTION_INVALID,
                $"--rect '{written}' does not lie wholly within page {number}, whose rect is '{PdfValues.Corners(shown)}'.",
                new JsonObject { ["requested"] = written });
        }
    }

    private static bool InheritedSwap(Page target)
    {
        using var copies = new Document();
        return IsSwapped(copies.Pages.Add(target).Rotate);
    }

    private static bool IsSwapped(Rotation rotate) => (int)rotate % 360 is 90 or -270;

    /// <remarks>The engine reads Left, Top, Right and Bottom of this rectangle as the PDF corners left, bottom, right and top.</remarks>
    private static DrawingRectangle Whole(double left, double bottom, double right, double top) =>
        DrawingRectangle.FromLTRB((int)Math.Round(left), (int)Math.Round(bottom), (int)Math.Round(right), (int)Math.Round(top));

    /// <summary>Picks the first unused Signature&lt;N&gt; name across all form fields so blank signature placeholders are never collided with.</summary>
    private static string NextSignatureName(Document document)
    {
        HashSet<string> existing = [.. document.Form.Fields
            .Where(static field => !string.IsNullOrEmpty(field.FullName))
            .Select(static field => field.FullName!)];
        int number = 1;
        while (existing.Contains($"Signature{number}"))
        {
            number++;
        }

        return $"Signature{number}";
    }

    private static void Apply(PdfFileSignature facade, int page, string sigName, DrawingRectangle? rect, PKCS7Detached signature)
    {
        try
        {
            facade.Sign(page, sigName, signature.Reason, signature.ContactInfo, signature.Location, rect is not null, rect ?? default, signature);
        }
        catch (PdfException certified) when (certified.Message.StartsWith("You cannot change this document because it is certified", StringComparison.Ordinal))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, "The document is certified and its certification permits no further signature.");
        }
    }

    // The new signature must be present and verify, offline, before the saved file is published.
    private static void VerifySigned(string output, Secret? password, string sigName)
    {
        using Document signed = PdfDocuments.Load(output, password);
        using var facade = new PdfFileSignature(signed);
        if (!facade.GetSignNames(onlyActive: false).Contains(sigName, StringComparer.Ordinal))
        {
            throw new CliError(ErrorCode.ENGINE_ERROR, "The saved document holds no new signature.");
        }

        if (!facade.VerifySignature(sigName))
        {
            throw new CliError(ErrorCode.ENGINE_ERROR, $"The new signature '{sigName}' does not verify in the saved document.");
        }
    }

    private static PKCS7Detached Certificate(Args args)
    {
        using FileStream pfx = File.OpenRead(args.Get<string>("certificate"));
        Secret? password = args.Find<Secret>("certificate-password");
        try
        {
            return new PKCS7Detached(pfx, password?.Reveal() ?? "");
        }
        catch (CryptographicException wrong) when (wrong.HResult == WrongPassword)
        {
            throw password is null
                ? new CliError(ErrorCode.PASSWORD_REQUIRED, "The certificate file has a password, and none was given for it with --certificate-password-env.")
                : new CliError(ErrorCode.PASSWORD_INVALID, "The certificate password does not open the certificate file.");
        }
        catch (CryptographicException unreadable)
        {
            throw new CliError(ErrorCode.FILE_CORRUPT, $"The certificate file is not a PKCS #12 file the engine can read: {unreadable.Message}");
        }
    }

    private static Rectangle Rect(string written)
    {
        int?[] numbers = [.. written.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Integer)];
        if (numbers is [int left, int bottom, int right, int top] && right > left && top > bottom
            && (long)right - left <= int.MaxValue && (long)top - bottom <= int.MaxValue)
        {
            return new Rectangle(left, bottom, right, top);
        }

        throw new CliError(ErrorCode.OPTION_INVALID,
            $"--rect expects four whole numbers \"<left> <bottom> <right> <top>\" with right greater than left and top greater than bottom, not '{written}'.",
            new JsonObject { ["requested"] = written });
    }

    private static int? Integer(string text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : null;
}

/// <param name="At">The address of the new signature in the signed document.</param>
internal sealed record SignResult(string At);

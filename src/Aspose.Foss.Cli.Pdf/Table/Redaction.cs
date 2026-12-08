using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>Removing what a page shows in an area, for good.</summary>
internal static class Redaction
{
    public static IEnumerable<TableAction<Document>> All => [RedactArea()];

    private static TableAction<Document> RedactArea() => new(
        "redact_area",
        "Removes the text, images, drawings and annotations of a page under a rectangle and paints the area over; refused while the document has form fields: flatten the form first.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("rect", "The area, \"left bottom right top\" in points, such as a search hit's rect.", PdfValues.Rectangle),
            Argument.Value("color", "The color the area is painted; black when not given.", ValueKinds.Color, required: false),
        ],
        (document, args) =>
        {
            // The engine's redaction removes, keeps or unregisters form fields unreliably, beyond the area too.
            if (HasFormFields(document))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    "the engine's redaction removes, keeps or unregisters form fields unreliably, so a document with form fields is not redacted; flatten the form first (flatten_form), then redact");
            }

            Page page = args.Get<Page>("page");
            var redaction = new RedactionAnnotation(page, args.Get<Rectangle?>("rect")!);
            if (args.Has("color"))
            {
                redaction.FillColor = Color.FromRgb(args.Get<System.Drawing.Color>("color"));
            }

            page.Annotations.Add(redaction);
            redaction.Redact();
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}");
        });

    /// <summary>
    /// Any field the engine knows of in any way: named or not, with a control or not, a field of an XFA form,
    /// which only the form facade names, and any widget on a page that no field owns any more.
    /// </summary>
    private static bool HasFormFields(Document document)
    {
        using var facade = new Aspose.Pdf.Facades.Form(document);
        return document.Form.Count > 0 || document.Form.Fields.Length > 0 || facade.FieldNames.Length > 0
            || document.Pages.Any(static page => page.Annotations.Any(static annotation => annotation.AnnotationType == AnnotationType.Widget));
    }
}
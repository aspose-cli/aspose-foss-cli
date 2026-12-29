using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>Taking what a page shows in an area off the page. The engine can leave it elsewhere in the file.</summary>
internal static class Redaction
{
    public static IEnumerable<TableAction<Document>> All => [RedactArea()];

    private static TableAction<Document> RedactArea() => new(
        "redact_area",
        "Takes the text, images, drawings and annotations under a rectangle off a page and paints the area over. A letter goes when its middle is under the rectangle, whatever it belongs to: the page's text in the result shows what is left. The saved file can still hold what was taken off, and extract can give a picture back; only a new PDF made from the rendered pages is free of it. Refused while the document has a form (fields, controls, or any XFA form, even an empty one): flatten the form first.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("rect", "The area, \"left bottom right top\" in points on the page as displayed, such as a search hit's rect.", PdfValues.Rectangle),
            Argument.Value("color", "The color the area is painted; black when not given.", ValueKinds.RequiredColor, required: false),
        ],
        (document, args) =>
        {
            // The engine's redaction removes, keeps or unregisters form fields unreliably, beyond the area too.
            if (HasFormFields(document))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    "the engine's redaction removes, keeps or unregisters form fields unreliably, so a document with a form (fields, controls or an XFA form) is not redacted; flatten the form first (flatten_form), then redact");
            }

            Page page = args.Get<Page>("page");
            var redaction = new RedactionAnnotation(page, Pages.Own(page, args.Get<Rectangle?>("rect")!));
            if (args.Has("color"))
            {
                redaction.FillColor = Color.FromRgb(args.Get<System.Drawing.Color>("color"));
            }

            // The mark redacts without being on the page. Added to it, the mark stays in the engine's list when no
            // annotation lies under the area, and a later delete on the page saves it.
            string at = $"page/{document.Pages.IndexOf(page)}";
            return new Effect(At: at) { Deleted = [.. Annotations.Removed(page, redaction.Redact).Select(ordinal => $"{at}/annotation/{ordinal}")] };
        });

    /// <summary>
    /// Any field the engine knows of, named or not, with a control or not; any widget on a page that no field
    /// owns any more; and any XFA form at all, since the engine cannot always name an XFA form's fields.
    /// </summary>
    private static bool HasFormFields(Document document) =>
        document.Form.IsXfa || document.Form.Count > 0 || document.Form.Fields.Length > 0
        || document.Pages.Any(static page => page.Annotations.Any(static annotation => annotation.AnnotationType == AnnotationType.Widget));
}
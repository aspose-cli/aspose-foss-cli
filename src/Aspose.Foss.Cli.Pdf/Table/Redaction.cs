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
        "Removes the text, images and drawings of a page under a rectangle, and form fields there, and paints the area over.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("rect", "The area, \"left bottom right top\" in points, such as a search hit's rect.", PdfValues.Rectangle),
            Argument.Value("color", "The color the area is painted; black when not given.", ValueKinds.Color, required: false),
        ],
        (document, args) =>
        {
            Page page = args.Get<Page>("page");
            var redaction = new RedactionAnnotation(page, args.Get<Rectangle?>("rect")!);
            if (args.Has("color"))
            {
                redaction.FillColor = Color.FromRgb(args.Get<System.Drawing.Color>("color"));
            }

            IReadOnlyList<string> removed = FormFields.Removed(document, () =>
            {
                page.Annotations.Add(redaction);
                redaction.Redact();
            });
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}") { Deleted = removed };
        });
}

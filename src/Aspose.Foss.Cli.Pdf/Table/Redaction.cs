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
        "Removes the text, images, drawings, annotations and form fields of a page under a rectangle and paints the area over; refused when the engine would also remove fields elsewhere.",
        [
            Argument.Address("page", "The page.", "page"),
            Argument.Value("rect", "The area, \"left bottom right top\" in points, such as a search hit's rect.", PdfValues.Rectangle),
            Argument.Value("color", "The color the area is painted; black when not given.", ValueKinds.Color, required: false),
        ],
        (document, args) =>
        {
            Page page = args.Get<Page>("page");
            Rectangle area = args.Get<Rectangle?>("rect")!;
            var redaction = new RedactionAnnotation(page, area);
            if (args.Has("color"))
            {
                redaction.FillColor = Color.FromRgb(args.Get<System.Drawing.Color>("color"));
            }

            HashSet<string> under = FormFields.Under(document, page, area);
            (string Name, string Top)[] fields = [.. FormFields.Of(document).Select(static f => (f.FullName!, FormFields.Top(f)))];
            HashSet<string> topsBefore = FormFields.Tops(document);
            IReadOnlyList<string> removed = FormFields.Removed(document, () =>
            {
                page.Annotations.Add(redaction);
                redaction.Redact();
            });
            Refuse(fields, under, topsBefore, FormFields.Tops(document));
            return new Effect(At: $"page/{document.Pages.IndexOf(page)}") { Deleted = removed };
        });

    /// <summary>
    /// The engine's redaction takes whole top-level fields out of the form, also those whose control on another
    /// page lies where the area is, and rebuilds the form's top level when it splits a parent. A redaction that
    /// changes the form beyond the fields under the area is refused: the caller named only the area.
    /// </summary>
    private static void Refuse((string Name, string Top)[] fields, HashSet<string> under, HashSet<string> before, HashSet<string> after)
    {
        bool rebuilt = after.Except(before).Any();
        HashSet<string> touched = [.. before.Except(after), .. rebuilt ? fields.Where(f => under.Contains(FormFields.Address(f.Name))).Select(static f => f.Top) : []];
        string[] beyond = [.. fields.Where(f => touched.Contains(f.Top) && !under.Contains(FormFields.Address(f.Name))).Select(static f => f.Name)];
        if (beyond.Length == 0 && !rebuilt)
        {
            return;
        }

        string which = beyond.Length == 0 ? "fields that are not under the area" : string.Join(", ", beyond.Take(5)) + (beyond.Length > 5 ? $" and {beyond.Length - 5} more" : "");
        throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, $"the engine's redaction would also remove {which}; nothing was redacted");
    }
}

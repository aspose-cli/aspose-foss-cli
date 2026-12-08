using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document and its pages, addressed by position.</summary>
internal static class PdfTable
{
    public static DocumentTable<Document> Build()
    {
        ObjectKind<Document> document = new("document", "The PDF document.");
        document.Add(new Row<Document, int>("pageCount", "The number of pages.", ValueKinds.Integer, d => d.Pages.Count));
        // The engine saves every new document with empty entries, so a missing entry and an empty one mean the same.
        document.Add(new Row<Document, string>("title", "The title in the document information.", ValueKinds.Text, d => d.Info.Title ?? "")
        {
            Set = (d, title) => d.Info.Title = title,
        });
        document.Add(new Row<Document, string>("author", "The author in the document information.", ValueKinds.Text, d => d.Info.Author ?? "")
        {
            Set = (d, author) => d.Info.Author = author,
        });

        ObjectKind<Page> page = new("page", "A page.");
        page.Add(new Row<Page, double>("width", "The width as the page is shown, after its rotation, in points.", ValueKinds.Number, p => p.Width));
        page.Add(new Row<Page, double>("height", "The height as the page is shown, after its rotation, in points.", ValueKinds.Number, p => p.Height));
        page.Add(new Row<Page, Rotation>("rotation", "The rotation of the page, clockwise.", Rotations, p => p.Rotate)
        {
            Set = (p, rotation) => p.Rotate = rotation,
        });
        page.Add(new Row<Page, string>("text", "The text the engine extracts from the page.", ValueKinds.Text, PageText.Extract)
        {
            SearchWith = PageText.Find,
        });

        DocumentTable<Document> table = new(document);
        table.Place(document, page, Pages(), AppendPage());
        foreach (TableAction<Document> action in PdfActions.All)
        {
            table.Action(action);
        }

        return table;
    }

    /// <summary>The four rotations a page can have; the engine's enumeration also names a full turn, which it stores as none.</summary>
    private static ValueKind<Rotation> Rotations { get; } = RotationKind(Rotation.None, Rotation.on90, Rotation.on180, Rotation.on270);

    private static ValueKind<Rotation> RotationKind(params Rotation[] rotations)
    {
        string[] names = [.. rotations.Select(static rotation => rotation.ToString())];
        return new(
            new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(static name => (JsonNode)name)]) },
            written => written.ValueKind == JsonValueKind.String && names.Contains(written.GetString(), StringComparer.Ordinal)
                ? Enum.Parse<Rotation>(written.GetString()!)
                : throw new FormatException($"{written.GetRawText()} is not one of {string.Join(", ", names)}"),
            static rotation => rotation.ToString());
    }

    private static Locator<Document, Page> Pages() => new(
        "page",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (d, p) => [d.Pages.IndexOf(p).ToString(CultureInfo.InvariantCulture)],
        (d, key) => int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) && number <= d.Pages.Count ? [d.Pages[number]] : [])
    {
        List = d => d.Pages,
        Delete = (d, p) => d.Pages.Delete(d.Pages.IndexOf(p)),
    };

    private static Adder<Document, Page> AppendPage() => new(
        "page",
        "Appends a blank page. A size not given is that of the document's most frequent page; A4 in a document without pages.",
        [
            Argument.Value("width", "The width in points.", ValueKinds.Number, required: false),
            Argument.Value("height", "The height in points.", ValueKinds.Number, required: false),
        ],
        (d, args) =>
        {
            Page added = d.Pages.Add();
            if (!args.Has("width") && !args.Has("height"))
            {
                return added;
            }

            Rectangle size = added.Rect;
            added.Rect = new Rectangle(0, 0,
                args.Has("width") ? args.Get<double>("width") : size.Width,
                args.Has("height") ? args.Get<double>("height") : size.Height);
            return added;
        });
}

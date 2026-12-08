using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document and what it holds.</summary>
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

        DocumentTable<Document> table = new(document);
        Pages.Place(table, document);
        foreach (TableAction<Document> action in PdfActions.All)
        {
            table.Action(action);
        }

        return table;
    }
}

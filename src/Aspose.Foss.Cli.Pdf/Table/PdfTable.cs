using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document and what it holds; a reader lists what is below the document in this order.</summary>
internal static class PdfTable
{
    public static DocumentTable<Document> Build()
    {
        ObjectKind<Document> document = new("document", "The PDF document.");
        document.Add(new Row<Document, int>("pageCount", "The number of pages.", ValueKinds.Integer, d => d.Pages.Count));
        document.Add(Info("title", "The title in the document information.", d => d.Info.Title, (d, value) => d.Info.Title = value));
        document.Add(Info("author", "The author in the document information.", d => d.Info.Author, (d, value) => d.Info.Author = value));
        document.Add(Info("subject", "The subject in the document information.", d => d.Info.Subject, (d, value) => d.Info.Subject = value));
        document.Add(Info("keywords", "The keywords in the document information.", d => d.Info.Keywords, (d, value) => d.Info.Keywords = value));
        document.Add(Info("creator", "The application that made the original document, in the document information.", d => d.Info.Creator, (d, value) => d.Info.Creator = value));

        DocumentTable<Document> table = new(document);
        ObjectKind<Page> page = Pages.Place(table, document);
        Annotations.Place(table, page);
        FormFields.Place(table, document);
        Signatures.Place(table, document);
        Bookmarks.Place(table, document);
        Attachments.Place(table, document);
        foreach (TableAction<Document> action in (IEnumerable<TableAction<Document>>)[.. PdfActions.All, .. FormFields.Actions, .. Stamps.All, .. Redaction.All])
        {
            table.Action(action);
        }

        return table;
    }

    /// <summary>An entry of the document information. The engine saves every new document with empty entries, so a missing entry and an empty one mean the same.</summary>
    private static Row<Document, string> Info(string name, string help, Func<Document, string?> get, Action<Document, string> set) =>
        new(name, help, ValueKinds.Text, d => get(d) ?? "") { Set = set, Searchable = true };
}

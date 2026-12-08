using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>
/// The files embedded in the document itself, in the order of its embedded files, from 1; files carried by
/// annotations on pages are not among them. They are only read: the engine deletes an embedded file by its
/// name, which may remove another file of the same name, and lists a file it adds in another place than
/// the saved document does.
/// </summary>
internal static class Attachments
{
    public static void Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<FileSpecification> attachment = new("attachment", "A file embedded in the document; extract --what attachments writes its bytes.");
        attachment.Add(new Row<FileSpecification, string>("name", "The file's name as the document gives it.", ValueKinds.Text, f => f.GetFileName())
        {
            Searchable = true,
        });
        attachment.Add(new Row<FileSpecification, string>("description", "The description the document gives the file.", ValueKinds.Text, f => f.Description ?? "")
        {
            Searchable = true,
        });
        attachment.Add(new Row<FileSpecification, string>("mimeType", "The file's media type; absent when the document states none.", ValueKinds.Text, f => f.MIMEType!));
        attachment.Add(new Row<FileSpecification, int?>("size", "The size the document records for the file, in bytes; absent when it records none.", PdfValues.OptionalInteger, f => f.Params?.Size));

        table.Place(document, attachment, Locator());
    }

    private static Locator<Document, FileSpecification> Locator() => new(
        "attachment",
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (d, f) => [(d.EmbeddedFiles.TakeWhile(listed => !ReferenceEquals(listed, f)).Count() + 1).ToString(CultureInfo.InvariantCulture)],
        (d, key) => d.EmbeddedFiles.Skip(int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) ? number - 1 : int.MaxValue).Take(1))
    {
        List = d => d.EmbeddedFiles,
    };
}

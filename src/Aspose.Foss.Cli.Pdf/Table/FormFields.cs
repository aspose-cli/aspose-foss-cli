using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Forms;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The fields of the document's form, by full name.</summary>
internal static class FormFields
{
    public static void Place(DocumentTable<Document> table, ObjectKind<Document> document)
    {
        ObjectKind<Field> field = new("field", "A form field; a group of radio buttons is one field.");
        field.Add(new Row<Field, string>("type", "The engine's type of the field, such as TextBoxField, CheckboxField or ComboBoxField.", ValueKinds.Text, f => f.GetType().Name));
        field.Add(new Row<Field, string>("value", "The value; for a radio group, the option chosen.", ValueKinds.Text, f => f.Value ?? "")
        {
            Set = (f, value) => f.Value = value,
            Searchable = true,
            // A signature field's value is its signature, read at signature/<name>; a list's is its selection.
            When = f => f is not (SignatureField or ComboBoxField or ListBoxField),
        });
        // The engine draws the selection of a list in Latin-1 only, so a chosen 华东二区 would show as ????; it is not set.
        field.Add(new Row<ChoiceField, string>("selection", "The option chosen in a list or drop-down.", ValueKinds.Text, f => f.Value ?? "")
        {
            Searchable = true,
            When = f => f is ComboBoxField or ListBoxField,
        });
        field.Add(new Row<Field, bool>("readOnly", "Whether the value cannot be changed in a viewer.", ValueKinds.Boolean, f => f.ReadOnly)
        {
            Set = (f, readOnly) => f.ReadOnly = readOnly,
        });
        field.Add(new Row<Field, bool>("required", "Whether the form needs a value before it is submitted.", ValueKinds.Boolean, f => f.IsRequired));
        field.Add(new Row<Field, int>("page", "The page its first control is on.", ValueKinds.Integer, f => f.PageIndex));
        field.Add(new Row<Field, Rectangle?>("rect", "Where its first control is on the page.", PdfValues.Rectangle, f => f.Rect));
        field.Add(new Row<CheckboxField, bool>("checked", "Whether the box is checked.", ValueKinds.Boolean, f => f.Checked)
        {
            Set = (f, isChecked) => f.Checked = isChecked,
        });
        field.Add(new Row<ChoiceField, IReadOnlyList<string>>("options", "The values it can take.", PdfValues.Texts, f => [.. f.Options.Select(static option => option.Value)]));

        table.Place(document, field, Locator());
    }

    private static Locator<Document, Field> Locator() => new(
        "field",
        [ValueKinds.Key("name", ".+")],
        (d, f) => [f.FullName!],
        (d, key) => d.Form.Fields.Where(f => f.FullName == key[0]))
    {
        List = d => d.Form.Fields,
    };
}

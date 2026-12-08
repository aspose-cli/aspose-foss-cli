using System.Text.Json.Nodes;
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
        field.Add(new Row<Field, string>("value",
            "The value; for a radio group, list or drop-down, one of its options. Signature fields have none. A list or drop-down takes only an option, and only text in Latin-1, which the engine can draw.",
            ValueKinds.Text, f => f.Value ?? "")
        {
            Set = SetValue,
            Searchable = true,
            // A signature field's value is its signature, read at signature/<name>.
            When = f => f is not SignatureField,
        });
        field.Add(new Row<Field, bool>("readOnly", "Whether the value cannot be changed in a viewer.", ValueKinds.Boolean, f => f.ReadOnly)
        {
            Set = (f, readOnly) => f.ReadOnly = readOnly,
        });
        field.Add(new Row<Field, bool>("required", "Whether the form needs a value before it is submitted.", ValueKinds.Boolean, f => f.IsRequired));
        field.Add(new Row<Field, int?>("page", "The page its first control is on; absent when that control is on no page.", PdfValues.OptionalInteger, f => f.PageIndex > 0 ? f.PageIndex : null));
        field.Add(new Row<Field, Rectangle?>("rect", "Where its first control is on the page.", PdfValues.Rectangle, f => f.Rect));
        field.Add(new Row<CheckboxField, bool>("checked", "Whether the box is checked.", ValueKinds.Boolean, f => f.Checked)
        {
            Set = (f, isChecked) => f.Checked = isChecked,
        });
        field.Add(new Row<ChoiceField, IReadOnlyList<string>>("options", "The values it can take.", PdfValues.Texts, f => [.. f.Options.Select(static option => option.Value)]));

        table.Place(document, field, Locator());
    }

    private static void SetValue(Field field, string value)
    {
        if (field is ComboBoxField or ListBoxField)
        {
            Choose((ChoiceField)field, value);
        }

        field.Value = value;
    }

    /// <summary>Refuses a choice the engine would store but cannot show or the field cannot hold.</summary>
    private static void Choose(ChoiceField field, string value)
    {
        string[] options = [.. field.Options.Select(static option => option.Value)];
        bool freeText = field is ComboBoxField { Editable: true };
        if (!freeText && !options.Contains(value, StringComparer.Ordinal))
        {
            throw new CliError(ErrorCode.OPS_INVALID, $"\"{value}\" is not one of the options of {field.FullName}",
                new JsonObject { ["requested"] = value, ["available"] = new JsonArray([.. options.Select(static option => (JsonNode)option)]) });
        }

        // The engine draws a list's choice in Latin-1 (Forms/Field/Appearance.cs:170), so any other character would show as ?.
        if (value.Any(static character => character > 'ÿ'))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the engine would draw \"{value}\" in {field.FullName} as {new string('?', value.Length)}: a list or drop-down takes only Latin-1 text");
        }
    }

    public static IEnumerable<TableAction<Document>> Actions => [FlattenForm(), FlattenField()];

    private static TableAction<Document> FlattenForm() => new(
        "flatten_form",
        "Turns every field into page content showing its value; the fields are gone.",
        [],
        (document, args) => Removing(document, () => document.Form.Flatten()));

    private static TableAction<Document> FlattenField() => new(
        "flatten_field",
        "Turns one field into page content showing its value; the field is gone.",
        [Argument.Address("field", "The field.", "field")],
        (document, args) => Removing(document, () => args.Get<Field>("field").Flatten()));

    /// <summary>Runs a flatten and names the fields, and the signatures among them, it took away.</summary>
    private static Effect Removing(Document document, Action flatten)
    {
        Field[] before = document.Form.Fields;
        flatten();
        HashSet<string?> left = [.. document.Form.Fields.Select(static f => f.FullName)];
        Field[] removed = [.. before.Where(f => !left.Contains(f.FullName))];
        return new Effect
        {
            Deleted =
            [
                .. removed.Select(static f => $"field/{Key(f.FullName!)}"),
                .. removed.OfType<SignatureField>().Where(static f => f.Signature is not null).Select(static f => $"signature/{Key(f.FullName!)}"),
            ],
        };
    }

    /// <summary>A field name as an address key: a slash or backslash in it is escaped.</summary>
    private static string Key(string name) => name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("/", "\\/", StringComparison.Ordinal);

    private static Locator<Document, Field> Locator() => new(
        "field",
        [ValueKinds.Key("name", ".+")],
        (d, f) => [f.FullName!],
        (d, key) => d.Form.Fields.Where(f => f.FullName == key[0]))
    {
        List = d => d.Form.Fields,
    };
}

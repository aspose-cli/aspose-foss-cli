using System.Runtime.CompilerServices;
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
        ObjectKind<Field> field = new("field", "A form field, by its full name; a group of radio buttons is one field. A field without a name cannot be addressed and is not listed.");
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
            var details = new JsonObject();
            Undeclared.Describe(details, value, options);
            throw new CliError(ErrorCode.OPS_INVALID, $"\"{value}\" is not one of the options of {field.FullName}", details);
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
        (document, args) => new Effect { Deleted = Removed(document, () => document.Form.Flatten()) });

    private static TableAction<Document> FlattenField() => new(
        "flatten_field",
        "Turns one field into page content showing its value; the field is gone.",
        [Argument.Address("field", "The field.", "field")],
        (document, args) =>
        {
            Field field = args.Get<Field>("field");
            // The engine stamps a field below another one but leaves it in its parent, a field without a control.
            if (field.FullName != field.PartialName)
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"the engine cannot flatten {field.FullName} alone, a field inside another one: it would leave the field behind without its control; flatten the form instead");
            }

            return new Effect { Deleted = Removed(document, field.Flatten) };
        });

    /// <summary>
    /// Runs a change that can take fields away, such as a flatten or a redaction, and gives the addresses the
    /// fields it took, and the signatures among them, had before it. Names are taken before the change: a
    /// field it detaches from its parent no longer reads its full name.
    /// </summary>
    public static IReadOnlyList<string> Removed(Document document, Action change)
    {
        (Field Field, bool Placed)[] fields = [.. Of(document).Select(f => (f, OnPage(document, f)))];
        (string Name, bool Signed)[] before = [.. fields.Select(static f => (f.Field.FullName!, f.Field is SignatureField { Signature: not null }))];
        change();
        Stripped.GetOrCreateValue(document).UnionWith(fields.Where(f => f.Placed && !OnPage(document, f.Field)).Select(static f => f.Field.FullName!));
        HashSet<string> left = [.. Of(document).Select(static f => f.FullName!)];
        (string Name, bool Signed)[] removed = [.. before.Where(f => !left.Contains(f.Name))];
        return
        [
            .. removed.Select(static f => $"field/{Key(f.Name)}"),
            .. removed.Where(static f => f.Signed).Select(static f => $"signature/{Key(f.Name)}"),
        ];
    }

    /// <summary>
    /// The fields of the document as the table lists, finds and reports them: each named field once, a radio
    /// group as one field, less those a change of this batch stripped. A redaction takes fields out of the
    /// form's dictionary without the engine's own list noticing, so the fields it took are remembered here.
    /// </summary>
    public static IEnumerable<Field> Of(Document document)
    {
        HashSet<string> stripped = Stripped.GetOrCreateValue(document);
        return document.Form.Fields.Where(f => !string.IsNullOrEmpty(f.FullName) && !stripped.Contains(f.FullName))
            .GroupBy(static f => f.FullName!, StringComparer.Ordinal)
            .Select(same => same.Skip(1).Any() ? document.Form.FindByName(same.Key) ?? same.First() : same.First());
    }

    private static readonly ConditionalWeakTable<Document, HashSet<string>> Stripped = [];

    /// <summary>Whether one of a field's controls, the field itself or one of its kids, is on a page.</summary>
    private static bool OnPage(Document document, Field field) =>
        (field.Count == 0 ? [field] : Enumerable.Range(1, field.Count).Select(index => field[index]))
            .Any(control => document.Pages.Any(page => page.Annotations.Contains(control)));
    /// <summary>A field name as an address key: a slash or backslash in it is escaped.</summary>
    private static string Key(string name) => name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("/", "\\/", StringComparison.Ordinal);

    private static Locator<Document, Field> Locator() => new(
        "field",
        [ValueKinds.Key("name", ".+")],
        (d, f) => [f.FullName!],
        (d, key) => Of(d).Where(f => f.FullName == key[0]))
    {
        List = Of,
    };
}

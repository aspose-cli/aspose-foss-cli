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
            "The value; for a radio group, list or drop-down, one of its options. Signature fields have none; set checked on a check box instead. A radio group, list or drop-down takes only an option, and only text in Latin-1, which the engine can draw.",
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
        field.Add(new Row<Field, Rectangle?>("rect", "Where it is on the page as displayed; absent when it has several controls, which can be on different pages.", PdfValues.Rectangle, Displayed));
        field.Add(new Row<CheckboxField, bool>("checked", "Whether the box is checked.", ValueKinds.Boolean, f => f.Checked)
        {
            Set = (f, isChecked) => f.Checked = isChecked,
        });
        field.Add(new Row<ChoiceField, IReadOnlyList<string>>("options", "The values it can take.", PdfValues.Texts, f => [.. f.Options.Select(static option => option.Value)]));
        field.Add(new Row<ChoiceField, IReadOnlyList<string>>(
            "selectedValues",
            "The selected values; empty when nothing is selected. Shows selections stored as an array too, where value is empty.",
            PdfValues.Texts,
            static f => f.SelectedValues)
        {
            Searchable = true,
        });

        table.Place(document, field, Locator());
    }

    private static Rectangle? Displayed(Field field)
    {
        if (field.Count > 1)
        {
            return null;
        }

        // A field can keep its one control apart; the control is then on the page, the field is not.
        Page? page = field.Page ?? field.Select(static control => control.Page).FirstOrDefault();
        return page is null ? field.Rect : Pages.Displayed(page, field.Rect);
    }

    private static void SetValue(Field field, string value)
    {
        if (field is CheckboxField)
        {
            var details = new JsonObject { ["at"] = Locators.Address("field", field.FullName!) };
            Undeclared.Describe(details, "value", ["checked", "readOnly"]);
            throw new CliError(ErrorCode.OPS_INVALID,
                $"a check box does not take 'value'; set 'checked' on {field.FullName} instead", details);
        }

        if (field is ChoiceField choice)
        {
            Choose(choice, value);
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
            var details = new JsonObject { ["at"] = Locators.Address("field", field.FullName!) };
            Undeclared.Describe(details, value, options);
            throw new CliError(ErrorCode.OPS_INVALID, $"\"{value}\" is not one of the options of {field.FullName}", details);
        }

        // The engine draws a choice field's value in Latin-1 (Forms/Field/Appearance.cs:170), so any other character would show as ?.
        if (value.Any(static character => character > 'ÿ'))
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                $"the engine would draw \"{value}\" in {field.FullName} as {new string('?', value.Length)}: a radio group, list or drop-down takes only Latin-1 text");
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

            string name = field.FullName!;
            IReadOnlyList<string> removed = Removed(document, field.Flatten);
            if (Of(document).Any(f => f.FullName == name))
            {
                throw new CliError(ErrorCode.FEATURE_UNSUPPORTED,
                    $"the engine left {name} in place instead of flattening it; flatten the form instead");
            }

            return new Effect { Deleted = removed };
        });

    /// <summary>
    /// Runs a flatten and gives the addresses the fields it took, and the signatures among them, had before
    /// it. Names are taken before: a field the flatten detaches from its parent no longer reads its full name.
    /// </summary>
    private static IReadOnlyList<string> Removed(Document document, Action flatten)
    {
        string[] fieldsBefore = [.. Of(document).Select(static f => f.FullName!)];
        string[] signaturesBefore = [.. Signatures.SignedFields(document).Select(static f => f.FullName!).Distinct(StringComparer.Ordinal)];
        flatten();
        HashSet<string> fieldsLeft = [.. Of(document).Select(static f => f.FullName!)];
        HashSet<string> signaturesLeft = [.. Signatures.SignedFields(document).Select(static f => f.FullName!)];
        return
        [
            .. fieldsBefore.Where(name => !fieldsLeft.Contains(name)).Select(static name => Locators.Address("field", name)),
            .. signaturesBefore.Where(name => !signaturesLeft.Contains(name)).Select(static name => Locators.Address("signature", name)),
        ];
    }

    /// <summary>The fields an address can name: each named field once; the engine lists each button of a radio group, and the group is the field.</summary>
    public static IEnumerable<Field> Of(Document document) =>
        document.Form.Fields.Where(static f => !string.IsNullOrEmpty(f.FullName))
            .GroupBy(static f => f.FullName!, StringComparer.Ordinal)
            .Select(same => same.Skip(1).Any() ? document.Form.FindByName(same.Key) ?? same.First() : same.First());

    private static Locator<Document, Field> Locator() => Locators.ByName<Document, Field>("field", Of, static f => f.FullName!);
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Forms;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class FormTests
{
    [Fact]
    public void A_filled_value_and_a_checked_box_are_in_the_saved_form()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Edit(input, output, """
            {"ops": [{"set": "field/name", "props": {"value": "Zed Zulu"}}, {"set": "field/agree", "props": {"checked": true}}]}
            """);

        using Document saved = Engine.Open(output);
        Assert.Equal("Zed Zulu", saved.Form.FindByName("name")!.Value);
        Assert.True(Assert.IsType<CheckboxField>(saved.Form.FindByName("agree")).IsChecked);
        Assert.Equal("Green", saved.Form.FindByName("color")!.Value);
    }

    [Fact]
    public void Setting_a_drop_down_to_one_of_its_options_selects_it_and_its_control_shows_it()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """{"ops": [{"set": "field/color", "props": {"value": "Blue"}}]}""")["ops"]));

        Assert.Equal("Blue", (string?)report["now"]!["value"]);
        using Document saved = Engine.Open(output);
        Assert.Equal("Blue", saved.Form.FindByName("color")!.Value);
        // Flattening draws each control's appearance as page content, so the page text is what it shows.
        saved.Form.Flatten();
        var absorber = new TextAbsorber();
        saved.Pages[1].Accept(absorber);
        Assert.Contains("Blue", absorber.Text);
        Assert.DoesNotContain("Green", absorber.Text);
    }

    [Fact]
    public void A_value_that_is_not_one_of_a_drop_downs_options_is_OPS_INVALID_naming_them_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "field/color", "props": {"value": "Purple"}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal("Purple", (string?)error["details"]!["requested"]);
        Assert.Equal(["Red", "Green", "Blue"], Cli.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void An_editable_drop_down_takes_any_text()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha")], also: document =>
            document.Form.Add(DropDown(document.Pages[1], "size", editable: true, "Small", "Large"), 1));
        string output = workspace.PathOf("out.pdf");

        Edit(input, output, """{"ops": [{"set": "field/size", "props": {"value": "Medium"}}]}""");

        using Document saved = Engine.Open(output);
        Assert.Equal("Medium", saved.Form.FindByName("size")!.Value);
    }

    [Fact]
    public void An_option_that_Latin_1_cannot_write_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Samples.CityDropDown(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        JsonObject city = Cli.Success(Cli.Run("pdf", "read", input, "--at", "field/city"))["objects"]![0]!["props"]!.AsObject();
        Assert.Equal(["Paris", "東京"], Cli.Strings(city["options"]));

        Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "field/city", "props": {"value": "東京"}}]}""", "--out", output),
            "FEATURE_UNSUPPORTED",
            6);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_field_whose_control_is_on_no_page_reads_without_a_page()
    {
        using var workspace = new Workspace();
        // The engine's FormFieldBuilder leaves the control where the engine finds no page for it.
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha")], also: document =>
            new FormFieldBuilder(document).AddTextField(document.Pages[1], "loose", new Rectangle(72, 500, 272, 520), "x"));
        using (Document document = Engine.Open(input))
        {
            Assert.Equal(-1, document.Form.FindByName("loose")!.PageIndex);
        }

        JsonObject props = Cli.Success(Cli.Run("pdf", "read", input, "--at", "field/loose"))["objects"]![0]!["props"]!.AsObject();

        Assert.False(props.ContainsKey("page"), props.ToJsonString());
        Assert.Equal("x", (string?)props["value"]);
    }

    [Fact]
    public void Fields_without_a_name_are_left_out_and_harm_nothing_and_a_radio_group_is_listed_once()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] fields = Cli.Objects(Cli.Success(Cli.Run("pdf", "read", input, "--kind", "field"))["objects"]);
        JsonObject[] hits = Cli.Objects(Cli.Success(Cli.Run("pdf", "search", input, "--pattern", "Ann"))["hits"]);
        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [{"set": "field/name", "props": {"value": "Zed Zulu"}}, {"do": "flatten_form"}]}
            """)["ops"]);

        Assert.Equal(["field/bare", "field/loose", "field/name", "field/parent.child", "field/size"], fields.Select(field => (string)field["at"]!).Order(StringComparer.Ordinal));
        Assert.Contains(hits, hit => (string?)hit["at"] == "field/name");
        Assert.Equal("field/name", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
        Assert.Contains("Zed Zulu", Engine.PageTexts(output)[0]);
    }

    [Fact]
    public void Flatten_form_reports_a_filled_field_inside_another_by_its_full_name_and_shows_its_value()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [{"set": "field/parent.child", "props": {"value": "Inner value"}}, {"do": "flatten_form"}]}
            """)["ops"]);

        Assert.Equal("field/parent.child", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
        Assert.Contains("Inner value", Engine.PageTexts(output)[0]);
        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]));
    }

    [Fact]
    public void A_field_on_no_page_is_listed_without_a_page_and_flatten_form_reports_its_earlier_set_as_deleted()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject loose = Cli.Success(Cli.Run("pdf", "read", input, "--at", "field/loose"))["objects"]![0]!["props"]!.AsObject();
        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [{"set": "field/loose", "props": {"value": "Floating"}}, {"do": "flatten_form"}]}
            """)["ops"]);

        Assert.False(loose.ContainsKey("page"), loose.ToJsonString());
        Assert.Equal("field/loose", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
    }

    [Fact]
    public void A_field_a_redaction_removed_is_ADDRESS_NOT_FOUND_later_in_the_batch_and_nothing_is_written()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");
        const string Redact = """{"do": "redact_area", "args": {"page": "page/1", "rect": "70 698 274 722"}}""";

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{{{Redact}}}, {"set": "field/name", "props": {"value": "Bo"}}]}""", "--out", output),
            "ADDRESS_NOT_FOUND",
            4);
        Assert.Equal((1, "field/name"), ((int)error["details"]!["index"]!, (string?)error["details"]!["at"]));
        Assert.False(File.Exists(output));

        JsonObject[] reports = Cli.Objects(Edit(input, output, $$$"""
            {"ops": [{{{Redact}}}, {"set": "field/parent.child", "props": {"value": "Inner"}}, {"set": "field/loose", "props": {"value": "Floating"}}]}
            """)["ops"]);

        Assert.Equal(("Inner", "Floating"), ((string?)reports[1]["now"]!["value"], (string?)reports[2]["now"]!["value"]));
        Assert.DoesNotContain("name", Engine.FieldNames(output));
    }

    [Fact]
    public void Flatten_field_on_a_field_with_no_control_at_all_is_FEATURE_UNSUPPORTED_and_flatten_form_removes_it()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"do": "flatten_field", "args": {"field": "field/bare"}}]}""", "--out", output),
            "FEATURE_UNSUPPORTED",
            6);
        Assert.False(File.Exists(output));

        Edit(input, output, """{"ops": [{"do": "flatten_form"}]}""");

        Assert.DoesNotContain("bare", Engine.FieldNames(output));
    }

    [Fact]
    public void Flatten_field_on_a_field_whose_control_is_on_no_page_removes_it()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Edit(input, output, """{"ops": [{"do": "flatten_field", "args": {"field": "field/loose"}}]}""");

        string[] fields = Engine.FieldNames(output);
        Assert.DoesNotContain("loose", fields);
        Assert.Contains("name", fields);
    }

    [Fact]
    public void Flatten_field_on_a_field_inside_another_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Samples.Fields(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"do": "flatten_field", "args": {"field": "field/parent.child"}}]}""", "--out", output),
            "FEATURE_UNSUPPORTED",
            6);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Redacting_over_a_field_removes_it_and_reports_an_earlier_set_of_it_as_deleted()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [{"set": "field/name", "props": {"value": "Bo"}}, {"do": "redact_area", "args": {"page": "page/1", "rect": "70 498 274 522"}}]}
            """)["ops"]);

        Assert.Equal("field/name", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
        Assert.Equal(["agree", "color"], Engine.FieldNames(output));
    }

    [Fact]
    public void A_value_outside_more_than_50_options_lists_50_and_counts_them_all()
    {
        using var workspace = new Workspace();
        string[] options = [.. Enumerable.Range(1, 60).Select(number => $"Option {number}")];
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha")], also: document =>
            document.Form.Add(DropDown(document.Pages[1], "many", editable: false, options), 1));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "field/many", "props": {"value": "Nope"}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal(options[..50], Cli.Strings(error["details"]!["available"]));
        Assert.Equal(60, (int)error["details"]!["availableCount"]!);
        Assert.False(File.Exists(output));
    }

    private static ComboBoxField DropDown(Page page, string name, bool editable, params string[] options)
    {
        var field = new ComboBoxField(page, new Rectangle(72, 420, 272, 440)) { PartialName = name, Editable = editable };
        foreach (string option in options)
        {
            field.AddOption(option);
        }

        return field;
    }

    [Fact]
    public void Checked_belongs_to_check_boxes_so_setting_it_on_a_text_box_is_OPS_INVALID()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "field/name", "props": {"checked": true}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal(("field/name", "checked"), ((string?)error["details"]!["at"], (string?)error["details"]!["requested"]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    [Covers("do flatten_form")]
    public void Flatten_form_after_filling_in_one_batch_removes_every_field_and_shows_the_values_on_the_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [
              {"set": "field/name", "props": {"value": "Zed Zulu"}},
              {"set": "field/agree", "props": {"checked": true}},
              {"do": "flatten_form"}
            ]}
            """)["ops"]);

        Assert.Empty(Engine.FieldNames(output));
        Assert.Contains("Zed Zulu", Engine.PageTexts(output)[0]);
        Assert.Contains("Green", Engine.PageTexts(output)[0]);
        Assert.Equal(["field/name", "field/agree"], reports[..2].Select(report => (string?)report["at"]));
        Assert.All(reports[..2], report => Assert.False(report.ContainsKey("now"), report.ToJsonString()));
        Assert.Empty(Cli.Objects(Cli.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]));
    }

    [Fact]
    [Covers("do flatten_field")]
    public void Flatten_field_after_filling_it_removes_that_field_only_and_shows_its_value_on_the_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Edit(input, output, """
            {"ops": [
              {"set": "field/name", "props": {"value": "Zed Zulu"}},
              {"set": "field/agree", "props": {"checked": true}},
              {"do": "flatten_field", "args": {"field": "field/name"}}
            ]}
            """)["ops"]);

        Assert.Equal(["agree", "color"], Engine.FieldNames(output));
        Assert.Contains("Zed Zulu", Engine.PageTexts(output)[0]);
        using (Document saved = Engine.Open(output))
        {
            Assert.True(Assert.IsType<CheckboxField>(saved.Form.FindByName("agree")).IsChecked);
        }

        Assert.Equal("field/name", (string?)reports[0]["at"]);
        Assert.False(reports[0].ContainsKey("now"));
        Assert.Equal("field/agree", (string?)reports[1]["at"]);
        Assert.True((bool)reports[1]["now"]!["checked"]!);
    }

    private static JsonObject Edit(string input, string output, string ops) =>
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output));
}

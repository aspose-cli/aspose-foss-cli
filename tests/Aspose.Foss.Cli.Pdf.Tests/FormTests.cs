using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Forms;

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
    public void Setting_the_value_of_a_drop_down_selects_that_option()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """{"ops": [{"set": "field/color", "props": {"value": "Blue"}}]}""")["ops"]));

        using Document saved = Engine.Open(output);
        Assert.Equal("Blue", saved.Form.FindByName("color")!.Value);
        Assert.Equal("Blue", (string?)report["now"]!["selection"]);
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

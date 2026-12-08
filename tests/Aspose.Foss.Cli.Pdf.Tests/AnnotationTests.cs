using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class AnnotationTests
{
    [Fact]
    [Covers("add link")]
    public void Add_link_puts_a_link_to_the_address_on_the_page_after_its_annotations()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """
            {"ops": [{"add": "link", "in": "page/2", "args": {"rect": "100 100 250 130", "uri": "https://example.invalid/new"}}]}
            """)["ops"]));

        using Document saved = Engine.Open(output);
        Annotation[] second = Listed(saved.Pages[2]);
        Assert.Equal(2, second.Length);
        Assert.IsType<HighlightAnnotation>(second[0]);
        var link = Assert.IsType<LinkAnnotation>(second[1]);
        Assert.Equal("https://example.invalid/new", Assert.IsType<GoToURIAction>(link.Action).URI);
        Assert.Equal((100.0, 100.0, 250.0, 130.0), (link.Rect!.LLX, link.Rect.LLY, link.Rect.URX, link.Rect.URY));
        Assert.Equal(2, Listed(saved.Pages[1]).Length);
        Assert.Equal("page/2/annotation/2", (string?)report["at"]);
        Assert.Equal("https://example.invalid/new", (string?)report["now"]!["uri"]);
    }

    [Fact]
    [Covers("delete annotation")]
    public void Delete_annotation_removes_it_and_leaves_the_others_of_the_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """{"ops": [{"delete": "page/1/annotation/1"}]}""")["ops"]));

        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(Listed(saved.Pages[1])));
        Assert.Equal(["name", "agree", "color"], saved.Form.Fields.Select(field => field.FullName));
        Assert.IsType<HighlightAnnotation>(Assert.Single(Listed(saved.Pages[2])));
        Assert.Equal("page/1/annotation/1", (string?)report["at"]);
        Assert.False(report.ContainsKey("now"));
    }

    [Theory]
    [InlineData("""{"add": "link", "in": "page/1", "args": {"rect": "10 10 50 50", "uri": "https://example.invalid/x"}}""")]
    [InlineData("""{"delete": "page/1/annotation/2"}""")]
    public void A_change_to_an_annotation_before_an_add_or_delete_on_its_page_is_OPS_INVALID_and_writes_nothing(string rebuild)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"set": "page/1/annotation/1", "props": {"contents": "Changed"}}, {{{rebuild}}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.False(File.Exists(output));
        Assert.Empty(Cli.Stages(workspace.Root));
        Assert.Contains("annotation", (string?)error["message"]);
    }

    [Theory]
    [InlineData("""{"add": "link", "in": "page/1", "args": {"rect": "10 10 50 50", "uri": "https://example.invalid/x"}}""", "page/1/annotation/3")]
    [InlineData("""{"delete": "page/1/annotation/2"}""", "page/1/annotation/2")]
    public void An_add_or_delete_before_a_change_on_the_same_page_succeeds_and_the_change_lands_on_the_object_it_named(string rebuild, string reported)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Edit(input, output, $$$"""{"ops": [{{{rebuild}}}, {"set": "page/1/annotation/1", "props": {"contents": "Changed"}}]}""")["ops"]);

        using Document saved = Engine.Open(output);
        var note = Assert.IsType<TextAnnotation>(Listed(saved.Pages[1])[0]);
        Assert.Equal(("Changed", "Reviewer"), (note.Contents, note.Title));
        Assert.Equal(reported, (string?)reports[0]["at"]);
        Assert.Equal("page/1/annotation/1", (string?)reports[1]["at"]);
        Assert.Equal("Text", (string?)reports[1]["now"]!["type"]);
    }

    [Fact]
    public void Deleting_a_note_removes_its_pop_up_with_it()
    {
        using var workspace = new Workspace();
        string input = Samples.NoteWithPopup(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Edit(input, output, """{"ops": [{"delete": "page/1/annotation/1"}]}""");

        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(saved.Pages[1].Annotations));
    }

    [Fact]
    public void A_change_to_an_annotation_on_another_page_does_not_order_an_add()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Edit(input, output, """
            {"ops": [{"set": "page/2/annotation/1", "props": {"contents": "Marked"}}, {"add": "link", "in": "page/1", "args": {"rect": "10 10 50 50", "uri": "https://example.invalid/x"}}]}
            """);

        using Document saved = Engine.Open(output);
        Assert.Equal("Marked", Listed(saved.Pages[2])[0].Contents);
        Assert.IsType<LinkAnnotation>(Listed(saved.Pages[1])[2]);
    }

    [Fact]
    public void Author_belongs_to_markup_annotations_so_setting_it_on_a_link_is_OPS_INVALID_naming_the_links_rows()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Cli.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "page/1/annotation/2", "props": {"author": "x"}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        JsonNode details = error["details"]!;
        Assert.Equal(("page/1/annotation/2", "author"), ((string?)details["at"], (string?)details["requested"]));
        Assert.Contains("uri", Cli.Strings(details["available"]));
        Assert.DoesNotContain("author", Cli.Strings(details["available"]));
        Assert.False(File.Exists(output));
    }

    /// <summary>The annotations the table lists on a page: form widgets and pop-ups are not among them.</summary>
    private static Annotation[] Listed(Page page) => [.. page.Annotations.Where(annotation => annotation is not WidgetAnnotation and not PopupAnnotation)];

    private static JsonObject Edit(string input, string output, string ops) =>
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output));
}

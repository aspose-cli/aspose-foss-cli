using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class AnnotationTests
{
    [Fact]
    [Covers("add link in page")]
    public void Add_link_puts_a_link_to_the_address_on_the_page_after_its_annotations()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """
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

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """{"ops": [{"delete": "page/1/annotation/1"}]}""")["ops"]));

        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(Listed(saved.Pages[1])));
        Assert.Equal(["name", "agree", "color"], saved.Form.Fields.Select(field => field.FullName));
        Assert.IsType<HighlightAnnotation>(Assert.Single(Listed(saved.Pages[2])));
        Assert.Equal("page/1/annotation/1", (string?)report["at"]);
        Assert.False(report.ContainsKey("now"));
    }

    [Fact]
    public void Three_links_added_to_one_page_in_one_batch_are_each_reported_at_their_own_place_with_their_own_rows()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Cli.Edit(input, output, """
            {"ops": [
              {"add": "link", "in": "page/1", "args": {"rect": "10 100 50 120", "uri": "https://example.invalid/a"}},
              {"add": "link", "in": "page/1", "args": {"rect": "10 200 50 220", "uri": "https://example.invalid/b"}},
              {"add": "link", "in": "page/1", "args": {"rect": "10 300 50 320", "uri": "https://example.invalid/c"}}
            ]}
            """)["ops"]);

        Assert.Equal(
            [
                ("page/1/annotation/3", "10 100 50 120", "https://example.invalid/a"),
                ("page/1/annotation/4", "10 200 50 220", "https://example.invalid/b"),
                ("page/1/annotation/5", "10 300 50 320", "https://example.invalid/c"),
            ],
            reports.Select(report => ((string)report["at"]!, (string)report["now"]!["rect"]!, (string)report["now"]!["uri"]!)));
        using Document saved = Engine.Open(output);
        Annotation[] first = Listed(saved.Pages[1]);
        Assert.IsType<TextAnnotation>(first[0]);
        Assert.Equal(
            ["https://example.invalid/page", "https://example.invalid/a", "https://example.invalid/b", "https://example.invalid/c"],
            first[1..].Select(link => Assert.IsType<GoToURIAction>(Assert.IsType<LinkAnnotation>(link).Action).URI));
    }

    [Theory]
    [InlineData("""{"add": "link", "in": "page/1", "args": {"rect": "10 10 50 50", "uri": "https://example.invalid/x"}}""", "page/1/annotation/3")]
    [InlineData("""{"delete": "page/1/annotation/2"}""", "page/1/annotation/2")]
    public void A_change_to_an_annotation_before_an_add_or_the_delete_of_a_later_one_is_saved_and_reported_with_its_own_rows(string next, string reported)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Cli.Edit(input, output, $$$"""{"ops": [{"set": "page/1/annotation/1", "props": {"contents": "Changed"}}, {{{next}}}]}""")["ops"]);

        using Document saved = Engine.Open(output);
        Assert.Equal("Changed", Assert.IsType<TextAnnotation>(Listed(saved.Pages[1])[0]).Contents);
        Assert.Equal(["page/1/annotation/1", reported], reports.Select(report => (string)report["at"]!));
        JsonNode expected = JsonNode.Parse("""{"type": "Text", "rect": "400 700 420 720", "contents": "Changed", "author": "Reviewer"}""")!;
        Assert.True(JsonNode.DeepEquals(expected, reports[0]["now"]), reports[0].ToJsonString());
    }

    // The area lies over the note, which is annotation 1.
    [Theory]
    [InlineData("""{"delete": "page/1/annotation/1"}""")]
    [InlineData("""{"do": "redact_area", "args": {"page": "page/1", "rect": "70 298 94 322"}}""")]
    public void A_change_to_an_annotation_before_the_removal_of_one_in_front_of_it_is_OPS_INVALID_naming_the_change_and_writes_nothing(string removal)
    {
        using var workspace = new Workspace();
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"set": "page/1/annotation/2", "props": {"contents": "Changed"}}, {{{removal}}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.Contains("annotation", (string?)error["message"]);
        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    // An action looks up every earlier object before it runs, so here the third op is the first to find
    // the moved link; the refusal still names the op that touched it, which is the one to move.
    [Fact]
    public void A_change_to_an_annotation_that_a_later_delete_moves_and_a_third_op_finds_is_OPS_INVALID_naming_the_change()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Links page")], also: document =>
        {
            document.Pages[1].Annotations.AddLinkAnnotation(new Rectangle(72, 600, 200, 620), "https://example.invalid/one");
            document.Pages[1].Annotations.AddLinkAnnotation(new Rectangle(72, 500, 200, 520), "https://example.invalid/two");
        });
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """
                {"ops": [{"set": "page/1/annotation/2", "props": {"contents": "Changed"}}, {"delete": "page/1/annotation/1"}, {"do": "decrypt"}]}
                """, "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.StartsWith("ops[0]: ", (string?)error["message"]);
        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("""{"delete": "page/1/annotation/1"}""")]
    [InlineData("""{"do": "redact_area", "args": {"page": "page/1", "rect": "70 298 94 322"}}""")]
    public void A_changed_annotation_that_a_later_op_removes_is_reported_as_deleted(string removal)
    {
        using var workspace = new Workspace();
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Cli.Edit(input, output, $$$"""{"ops": [{"set": "page/1/annotation/1", "props": {"contents": "Changed"}}, {{{removal}}}]}""")["ops"]);

        Assert.Equal("""{"at":"page/1/annotation/1"}""", reports[0].ToJsonString());
        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(Listed(saved.Pages[1])));
    }

    [Theory]
    [InlineData("""{"add": "link", "in": "page/1", "args": {"rect": "10 10 50 50", "uri": "https://example.invalid/x"}}""", "page/1/annotation/3")]
    [InlineData("""{"delete": "page/1/annotation/2"}""", "page/1/annotation/2")]
    public void An_add_or_delete_before_a_change_on_the_same_page_succeeds_and_the_change_lands_on_the_object_it_named(string rebuild, string reported)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject[] reports = Cli.Objects(Cli.Edit(input, output, $$$"""{"ops": [{{{rebuild}}}, {"set": "page/1/annotation/1", "props": {"contents": "Changed"}}]}""")["ops"]);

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

        Cli.Edit(input, output, """{"ops": [{"delete": "page/1/annotation/1"}]}""");

        using Document saved = Engine.Open(output);
        Assert.IsType<LinkAnnotation>(Assert.Single(saved.Pages[1].Annotations));
    }

    [Fact]
    public void A_change_to_an_annotation_may_come_before_the_delete_of_one_on_another_page()
    {
        using var workspace = new Workspace();
        string input = Samples.NotesAndLinks(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Edit(input, output, """{"ops": [{"set": "page/2/annotation/2", "props": {"contents": "Marked"}}, {"delete": "page/1/annotation/1"}]}""");

        using Document saved = Engine.Open(output);
        Assert.Equal("Marked", Listed(saved.Pages[2])[1].Contents);
        Assert.IsType<LinkAnnotation>(Assert.Single(Listed(saved.Pages[1])));
    }

    [Fact]
    public void Author_belongs_to_markup_annotations_so_setting_it_on_a_link_is_OPS_INVALID_naming_the_rows_a_link_can_set()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "page/1/annotation/2", "props": {"author": "x"}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        JsonNode details = error["details"]!;
        Assert.Equal(("page/1/annotation/2", "author"), ((string?)details["at"], (string?)details["requested"]));
        Assert.Equal(["contents"], Expect.Strings(details["available"]));
        Assert.False(File.Exists(output));
    }

    /// <summary>The annotations the table lists on a page: form widgets and pop-ups are not among them.</summary>
    private static Annotation[] Listed(Page page) => [.. page.Annotations.Where(annotation => annotation is not WidgetAnnotation and not PopupAnnotation)];
}

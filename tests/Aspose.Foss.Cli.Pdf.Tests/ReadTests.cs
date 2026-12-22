using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ReadTests
{
    [Fact]
    public void Read_lists_the_document_then_each_page_in_order()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Expect.Success(Cli.Run("pdf", "read", file));

        Assert.Equal("pdf", (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
        Assert.Equal(
            [("document", "document"), ("page/1", "page"), ("page/2", "page")],
            Cli.Objects(result["objects"]).Select(item => ((string)item["at"]!, (string)item["kind"]!)));
        Assert.Null(result["next"]);
    }

    [Fact]
    public void Every_kind_reads_the_values_the_document_was_made_with_in_document_order()
    {
        using var workspace = new Workspace();
        string file = Engine.Rich(workspace.PathOf("rich.pdf"));

        JsonObject[] objects = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", file))["objects"]);

        JsonObject[] expected = Cli.Objects(JsonNode.Parse("""
            [
              {"at": "document", "kind": "document", "props": {"pageCount": 2, "title": "Rich title", "author": "Ann Lee", "subject": "Rich subject", "keywords": "one, two", "creator": "Test maker"}},
              {"at": "page/1", "kind": "page", "props": {"width": 612, "height": 792, "rect": "0 0 612 792", "rotation": "None", "text": "Alpha page"}},
              {"at": "page/1/annotation/1", "kind": "annotation", "props": {"type": "Text", "rect": "400 700 420 720", "contents": "Note one", "author": "Reviewer"}},
              {"at": "page/1/annotation/2", "kind": "annotation", "props": {"type": "Link", "rect": "72 600 200 620", "contents": "", "uri": "https://example.invalid/page"}},
              {"at": "page/2", "kind": "page", "props": {"width": 612, "height": 792, "rect": "0 0 612 792", "rotation": "None", "text": "Beta page"}},
              {"at": "page/2/annotation/1", "kind": "annotation", "props": {"type": "Highlight", "rect": "72 680 200 700", "contents": "", "author": ""}},
              {"at": "field/name", "kind": "field", "props": {"type": "TextBoxField", "value": "Ann", "readOnly": false, "required": false, "page": 1, "rect": "72 500 272 520"}},
              {"at": "field/agree", "kind": "field", "props": {"type": "CheckboxField", "value": "", "readOnly": false, "required": false, "page": 1, "rect": "72 460 92 480", "checked": false}},
              {"at": "field/color", "kind": "field", "props": {"type": "ComboBoxField", "value": "Green", "readOnly": false, "required": false, "page": 1, "rect": "72 420 272 440", "options": ["Red", "Green", "Blue"], "selectedValues": ["Green"]}},
              {"at": "bookmark/1", "kind": "bookmark", "props": {"title": "Chapter 1", "page": 1}},
              {"at": "bookmark/1/bookmark/1", "kind": "bookmark", "props": {"title": "Section 1.1", "page": 2}},
              {"at": "bookmark/2", "kind": "bookmark", "props": {"title": "Chapter 2", "page": 2}},
              {"at": "attachment/1", "kind": "attachment", "props": {"name": "notes.txt", "description": "Meeting notes", "size": 15}}
            ]
            """));
        Assert.Equal(expected.Select(item => (string)item["at"]!), objects.Select(item => (string)item["at"]!));
        Assert.All(expected.Zip(objects), pair => Assert.True(JsonNode.DeepEquals(pair.First, pair.Second), $"expected {pair.First.ToJsonString()}{Environment.NewLine}read     {pair.Second.ToJsonString()}"));
    }

    [Fact]
    public void A_new_document_reads_title_and_author_as_empty_strings()
    {
        using var workspace = new Workspace();
        string file = workspace.PathOf("new.pdf");
        Expect.Success(Cli.Run("pdf", "create", "--out", file));

        JsonObject props = Props(Expect.Success(Cli.Run("pdf", "read", file, "--at", "document")), "document");

        Assert.Equal("", (string?)props["title"]);
        Assert.Equal("", (string?)props["author"]);
    }

    [Fact]
    public void A_page_has_width_height_rect_rotation_and_text_in_their_stated_forms()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha", 595, 842), new PageSpec("Beta")], also: document =>
            document.Pages[2].Rotate = Rotation.on90);

        JsonObject result = Expect.Success(Cli.Run("pdf", "read", file, "--kind", "page"));

        JsonObject first = Props(result, "page/1");
        Assert.Equal(["width", "height", "rect", "rotation", "text"], first.Select(pair => pair.Key));
        Assert.Equal(595.0, (double)first["width"]!);
        Assert.Equal(842.0, (double)first["height"]!);
        Assert.Equal("0 0 595 842", (string?)first["rect"]);
        Assert.Equal("None", (string?)first["rotation"]);
        Assert.Contains("Alpha", (string?)first["text"]);
        JsonObject turned = Props(result, "page/2");
        Assert.Equal(("0 0 792 612", "on90"), ((string?)turned["rect"], (string?)turned["rotation"]));
    }

    [Fact]
    public void Read_at_a_page_gives_that_page_alone()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "Gamma");

        JsonObject result = Expect.Success(Cli.Run("pdf", "read", file, "--at", "page/2"));

        JsonObject only = Assert.Single(Cli.Objects(result["objects"]));
        Assert.Equal("page/2", (string?)only["at"]);
        Assert.Contains("Beta", (string?)only["props"]!["text"]);
    }

    [Fact]
    public void Read_kind_keeps_only_the_named_kind()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Expect.Success(Cli.Run("pdf", "read", file, "--kind", "document"));

        Assert.Equal(["document"], Cli.Objects(result["objects"]).Select(item => (string)item["at"]!));
    }

    [Fact]
    public void Read_kind_that_the_table_lacks_is_OPTION_INVALID_naming_the_kinds_it_has()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "read", file, "--kind", "image"), "OPTION_INVALID", 2);

        Assert.Equal("image", (string?)error["details"]!["requested"]);
        Assert.Equal(
            ["annotation", "attachment", "bookmark", "document", "field", "page", "signature"],
            Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Read_in_windows_gives_next_and_continues_from_it_to_the_end()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "Gamma");

        JsonObject first = Expect.Success(Cli.Run("pdf", "read", file, "--limit", "2"));
        JsonObject second = Expect.Success(Cli.Run("pdf", "read", file, "--limit", "2", "--from", (string)first["next"]!));

        Assert.Equal(["document", "page/1"], Cli.Objects(first["objects"]).Select(item => (string)item["at"]!));
        Assert.Equal("page/2", (string?)first["next"]);
        Assert.Equal(["page/2", "page/3"], Cli.Objects(second["objects"]).Select(item => (string)item["at"]!));
        Assert.Null(second["next"]);
    }

    [Fact]
    public void Read_at_a_page_that_does_not_exist_is_ADDRESS_NOT_FOUND()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        Expect.Failure(Cli.Run("pdf", "read", file, "--at", "page/3"), "ADDRESS_NOT_FOUND", 4);
    }

    private static JsonObject Props(JsonObject result, string at) =>
        Assert.Single(Cli.Objects(result["objects"]), item => (string?)item["at"] == at)["props"]!.AsObject();
}

using System.Text.Json;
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

        JsonObject result = Cli.Success(Cli.Run("pdf", "read", file));

        Assert.Equal("pdf", (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
        Assert.Equal(
            [("document", "document"), ("page/1", "page"), ("page/2", "page")],
            Cli.Objects(result["objects"]).Select(item => ((string)item["at"]!, (string)item["kind"]!)));
        Assert.Null(result["next"]);
    }

    [Fact]
    public void The_document_has_pageCount_title_and_author_in_their_stated_forms()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha"), new PageSpec("Beta")], also: document =>
        {
            document.Info.Title = "Quarterly";
            document.Info.Author = "Ann Lee";
        });

        JsonObject props = Props(Cli.Success(Cli.Run("pdf", "read", file, "--at", "document")), "document");

        Assert.Equal(["author", "pageCount", "title"], props.Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.Equal(JsonValueKind.Number, props["pageCount"]!.GetValueKind());
        Assert.Equal(2, (int)props["pageCount"]!);
        Assert.Equal("Quarterly", (string?)props["title"]);
        Assert.Equal("Ann Lee", (string?)props["author"]);
    }

    [Fact]
    public void A_new_document_reads_title_and_author_as_empty_strings()
    {
        using var workspace = new Workspace();
        string file = workspace.PathOf("new.pdf");
        Cli.Success(Cli.Run("pdf", "create", "--out", file));

        JsonObject props = Props(Cli.Success(Cli.Run("pdf", "read", file, "--at", "document")), "document");

        Assert.Equal("", (string?)props["title"]);
        Assert.Equal("", (string?)props["author"]);
    }

    [Fact]
    public void A_page_has_width_height_rotation_and_text_in_their_stated_forms()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha", 300, 400), new PageSpec("Beta")], also: document =>
            document.Pages[2].Rotate = Rotation.on90);

        JsonObject result = Cli.Success(Cli.Run("pdf", "read", file, "--kind", "page"));

        JsonObject first = Props(result, "page/1");
        Assert.Equal(["height", "rotation", "text", "width"], first.Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.Equal(300.0, (double)first["width"]!);
        Assert.Equal(400.0, (double)first["height"]!);
        Assert.Equal("None", (string?)first["rotation"]);
        Assert.Contains("Alpha", (string?)first["text"]);
        Assert.Equal("on90", (string?)Props(result, "page/2")["rotation"]);
    }

    [Fact]
    public void Read_at_a_page_gives_that_page_alone()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "Gamma");

        JsonObject result = Cli.Success(Cli.Run("pdf", "read", file, "--at", "page/2"));

        JsonObject only = Assert.Single(Cli.Objects(result["objects"]));
        Assert.Equal("page/2", (string?)only["at"]);
        Assert.Contains("Beta", (string?)only["props"]!["text"]);
    }

    [Fact]
    public void Read_kind_keeps_only_the_named_kind()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");

        JsonObject result = Cli.Success(Cli.Run("pdf", "read", file, "--kind", "document"));

        Assert.Equal(["document"], Cli.Objects(result["objects"]).Select(item => (string)item["at"]!));
    }

    [Fact]
    public void Read_kind_that_the_table_lacks_is_OPTION_INVALID_naming_document_and_page()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");

        JsonObject error = Cli.Failure(Cli.Run("pdf", "read", file, "--kind", "annotation"), "OPTION_INVALID", 2);

        Assert.Equal("annotation", (string?)error["details"]!["requested"]);
        Assert.Equal(["document", "page"], Cli.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Read_in_windows_gives_next_and_continues_from_it_to_the_end()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "Gamma");

        JsonObject first = Cli.Success(Cli.Run("pdf", "read", file, "--limit", "2"));
        JsonObject second = Cli.Success(Cli.Run("pdf", "read", file, "--limit", "2", "--from", (string)first["next"]!));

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

        Cli.Failure(Cli.Run("pdf", "read", file, "--at", "page/3"), "ADDRESS_NOT_FOUND", 4);
    }

    private static JsonObject Props(JsonObject result, string at) =>
        Assert.Single(Cli.Objects(result["objects"]), item => (string?)item["at"] == at)["props"]!.AsObject();
}

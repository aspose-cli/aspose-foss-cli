using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class BookmarkTests
{
    [Fact]
    [Covers("add bookmark in document")]
    public void Add_bookmark_in_the_document_appends_a_top_level_bookmark_to_the_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """
            {"ops": [{"add": "bookmark", "in": "document", "args": {"title": "Appendix", "page": "page/2"}}]}
            """)["ops"]));

        Assert.Equal(["Chapter 1 -> 1 [Section 1.1 -> 2]", "Chapter 2 -> 2", "Appendix -> 2"], Outline(output));
        Assert.Equal("bookmark/3", (string?)report["at"]);
        Assert.Equal(2, (int)report["now"]!["page"]!);
    }

    [Fact]
    [Covers("add bookmark in bookmark")]
    public void Add_bookmark_in_a_bookmark_appends_a_child_after_its_children()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """
            {"ops": [{"add": "bookmark", "in": "bookmark/1", "args": {"title": "Section 1.2", "page": "page/1"}}]}
            """)["ops"]));

        Assert.Equal(["Chapter 1 -> 1 [Section 1.1 -> 2, Section 1.2 -> 1]", "Chapter 2 -> 2"], Outline(output));
        Assert.Equal("bookmark/1/bookmark/2", (string?)report["at"]);
    }

    [Fact]
    [Covers("delete bookmark")]
    public void Delete_bookmark_removes_it_with_its_children_and_keeps_the_rest()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """{"ops": [{"delete": "bookmark/1"}]}""")["ops"]));

        Assert.Equal(["Chapter 2 -> 2"], Outline(output));
        Assert.Equal(2, Engine.PageTexts(output).Length);
        Assert.Equal("bookmark/1", (string?)report["at"]);
        Assert.False(report.ContainsKey("now"));
    }

    [Theory]
    [InlineData("page/2", "page/2", null)]
    [InlineData("page/1", "page/1", null)]
    [InlineData("page/2", "page/1", 1)]
    public void Bookmark_added_and_page_deleted_in_same_batch_updates_or_omits_target_page(string bookmarkPage, string deletedPage, int? expectedPage)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject edit = Cli.Edit(input, output, $$$"""
            {"ops": [
                {"add": "bookmark", "in": "document", "args": {"title": "Target", "page": "{{{bookmarkPage}}}"}},
                {"delete": "{{{deletedPage}}}"}
            ]}
            """);

        JsonObject addNow = Cli.Objects(edit["ops"])[0]["now"]!.AsObject();
        AssertBookmarkPage(addNow, expectedPage);

        JsonObject[] objects = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output))["objects"]);
        JsonObject docProps = objects.Single(item => (string?)item["at"] == "document")["props"]!.AsObject();
        Assert.Equal(1, (int)docProps["pageCount"]!);
        JsonObject bookmarkProps = objects.Single(item => (string?)item["at"] == "bookmark/1")["props"]!.AsObject();
        Assert.Equal("Target", (string?)bookmarkProps["title"]);
        AssertBookmarkPage(bookmarkProps, expectedPage);
    }

    [Fact]
    public void Nested_bookmark_targeting_a_page_deleted_in_same_batch_has_no_page_after_save()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject edit = Cli.Edit(input, output, """
            {"ops": [
                {"add": "bookmark", "in": "document", "args": {"title": "Parent", "page": "page/1"}},
                {"add": "bookmark", "in": "bookmark/1", "args": {"title": "Child", "page": "page/2"}},
                {"delete": "page/2"}
            ]}
            """);

        JsonObject[] reports = Cli.Objects(edit["ops"]);
        AssertBookmarkPage(reports[0]["now"]!.AsObject(), 1);
        Assert.Equal("bookmark/1/bookmark/1", (string?)reports[1]["at"]);
        AssertBookmarkPage(reports[1]["now"]!.AsObject(), null);

        JsonObject[] objects = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output))["objects"]);
        AssertBookmarkPage(objects.Single(item => (string?)item["at"] == "bookmark/1")["props"]!.AsObject(), 1);
        JsonObject childProps = objects.Single(item => (string?)item["at"] == "bookmark/1/bookmark/1")["props"]!.AsObject();
        Assert.Equal("Child", (string?)childProps["title"]);
        AssertBookmarkPage(childProps, null);
    }

    private static void AssertBookmarkPage(JsonObject props, int? expectedPage)
    {
        if (expectedPage is int page)
        {
            Assert.Equal(page, (int)props["page"]!);
        }
        else
        {
            Assert.False(props.ContainsKey("page"), props.ToJsonString());
        }
    }

    /// <summary>Each top-level bookmark as "title -> page", with its children in brackets.</summary>
    private static string[] Outline(string path)
    {
        using Document document = Engine.Open(path);
        return [.. document.Outlines.Cast<OutlineItemCollection>().Select(Describe)];
    }

    private static string Describe(OutlineItemCollection item) =>
        $"{item.Title} -> {item.DestinationPageNumber}" + (item.Count == 0 ? "" : $" [{string.Join(", ", Enumerable.Select<OutlineItemCollection, string>(item, Describe))}]");
}

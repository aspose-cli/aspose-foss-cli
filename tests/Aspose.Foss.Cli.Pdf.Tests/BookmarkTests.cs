using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class BookmarkTests
{
    [Fact]
    [Covers("add bookmark")]
    public void Add_bookmark_in_the_document_appends_a_top_level_bookmark_to_the_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """
            {"ops": [{"add": "bookmark", "in": "document", "args": {"title": "Appendix", "page": "page/2"}}]}
            """)["ops"]));

        Assert.Equal(["Chapter 1 -> 1 [Section 1.1 -> 2]", "Chapter 2 -> 2", "Appendix -> 2"], Outline(output));
        Assert.Equal("bookmark/3", (string?)report["at"]);
        Assert.Equal(2, (int)report["now"]!["page"]!);
    }

    [Fact]
    [Covers("add bookmark")]
    public void Add_bookmark_in_a_bookmark_appends_a_child_after_its_children()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """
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

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """{"ops": [{"delete": "bookmark/1"}]}""")["ops"]));

        Assert.Equal(["Chapter 2 -> 2"], Outline(output));
        Assert.Equal(2, Engine.PageTexts(output).Length);
        Assert.Equal("bookmark/1", (string?)report["at"]);
        Assert.False(report.ContainsKey("now"));
    }

    /// <summary>Each top-level bookmark as "title -> page", with its children in brackets.</summary>
    private static string[] Outline(string path)
    {
        using Document document = Engine.Open(path);
        return [.. document.Outlines.Cast<OutlineItemCollection>().Select(Describe)];
    }

    private static string Describe(OutlineItemCollection item) =>
        $"{item.Title} -> {item.DestinationPageNumber}" + (item.Count == 0 ? "" : $" [{string.Join(", ", Enumerable.Select<OutlineItemCollection, string>(item, Describe))}]");

    private static JsonObject Edit(string input, string output, string ops) =>
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output));
}

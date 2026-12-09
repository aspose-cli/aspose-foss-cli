using System.IO.Compression;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// The engine pairs the Nth slide with commentN.xml instead of following the relationship, so in a
// deck PowerPoint made it reads comments off the wrong slide and any change writes a file PowerPoint
// cannot open. Comments and their authors are withdrawn from the table until the engine is fixed.
public class UndeclaredCommentTests
{
    private static readonly string[] Withdrawn = ["author", "comment"];

    [Fact]
    public void The_ops_document_declares_no_comment_or_author()
    {
        JsonObject ops = Expect.Success(Slides.Run("schema", "slides/ops"));

        Assert.DoesNotContain(ops["kinds"]!.AsArray(), kind => Withdrawn.Contains((string?)kind!["name"]));
        Assert.DoesNotContain(ops["adds"]!.AsArray(), add => Withdrawn.Contains((string?)add!["name"]) || Withdrawn.Contains((string?)add!["makes"]));
    }

    [Theory]
    [InlineData("""{"add": "comment", "in": "slide/1", "args": {"author": "author/1", "text": "Please check"}}""", "comment")]
    [InlineData("""{"add": "author", "in": "presentation", "args": {"name": "Carol", "initials": "C"}}""", "author")]
    [InlineData("""{"set": "slide/2/comment/1", "props": {"text": "Changed"}}""", "comment")]
    [InlineData("""{"delete": "slide/2/comment/1"}""", "comment")]
    [InlineData("""{"set": "author/1", "props": {"name": "Zed"}}""", "author")]
    public void Adding_changing_or_deleting_a_comment_or_an_author_is_refused_as_undeclared(string op, string requested)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        JsonNode details = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$"""{"ops": [{{op}}]}""", "OPS_INVALID", 4)["details"]!;

        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal(requested, (string?)details["requested"]);
        Assert.DoesNotContain(Expect.Strings(details["available"]), Withdrawn.Contains);
    }

    [Theory]
    [InlineData("--kind", "comment", "comment")]
    [InlineData("--kind", "author", "author")]
    [InlineData("--at", "slide/2/comment/1", "comment")]
    [InlineData("--at", "author/1", "author")]
    public void Reading_a_comment_or_an_author_is_refused_as_undeclared(string option, string value, string requested)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        JsonNode details = Expect.Failure(Slides.Run("slides", "read", deck, option, value), "OPTION_INVALID", 2)["details"]!;

        Assert.Equal(requested, (string?)details["requested"]);
        Assert.DoesNotContain(Expect.Strings(details["available"]), Withdrawn.Contains);
    }

    [Fact]
    public void A_deck_that_has_comments_reads_and_searches_without_them()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeCommented(workspace.PathOf("deck.pptx"));
        using (ZipArchive package = ZipFile.OpenRead(deck))
        {
            Assert.Contains(package.Entries, entry => entry.FullName.StartsWith("ppt/comments/", StringComparison.Ordinal)
                && new StreamReader(entry.Open()).ReadToEnd().Contains("Agreed", StringComparison.Ordinal));
        }

        Dictionary<string, JsonObject> objects = Slides.ReadAll(deck);
        JsonObject hits = Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "Agreed"));

        Assert.DoesNotContain(objects.Values, item => Withdrawn.Contains((string?)item["kind"]));
        Assert.Empty(hits["hits"]!.AsArray());
    }
}

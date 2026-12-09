using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

// The rich deck's Data slide holds "Agreed" by Ann, then "Numbers?" by Bob: the engine orders a
// slide's comments author by author.
public class CommentTests
{
    [Fact]
    [Covers("add author in presentation")]
    [Covers("add comment in slide")]
    public void An_author_and_a_comment_by_that_author_can_be_added_in_one_batch()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "author", "in": "presentation", "args": {"name": "Carol", "initials": "C"}},
                     {"add": "comment", "in": "slide/2", "args": {"author": "author/1", "text": "Please check"}}]}
            """);

        Assert.Equal("author/1", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal("slide/2/comment/1", (string?)Slides.Op(result, 1)["at"]);
        JsonObject comment = Slides.Now(result, 1);
        Assert.Equal(("Please check", "author/1"), ((string?)comment["text"], (string?)comment["author"]));
        Assert.True(DateTime.TryParse((string?)comment["createdTime"], System.Globalization.CultureInfo.InvariantCulture, out _));
        using Presentation saved = Deck.Open(output);
        ICommentAuthor author = Assert.Single(saved.CommentAuthors.ToArray());
        Assert.Equal(("Carol", "C"), (author.Name, author.Initials));
        IComment added = Assert.Single(author.Comments.ToArray());
        Assert.Equal("Please check", added.Text);
        Assert.Equal(["Please check"], saved.Slides[1].GetSlideComments(author).Select(comment => comment.Text));
    }

    [Fact]
    public void A_comment_s_author_is_the_address_of_that_author()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        JsonObject[] comments = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--kind", "comment")));

        Assert.Equal(
            [("slide/1/comment/1", "Check this", "author/1"), ("slide/2/comment/1", "Agreed", "author/1"), ("slide/2/comment/2", "Numbers?", "author/2")],
            comments.Select(item => ((string?)item["at"], (string?)item["props"]!["text"], (string?)item["props"]!["author"])));
        Assert.Equal(["Ann", "Bob"], new[] { "author/1", "author/2" }.Select(at => (string?)Slides.Props(deck, at)["name"]));
    }

    [Fact]
    [Covers("delete comment")]
    public void Deleting_a_comment_removes_only_that_comment()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "slide/2/comment/1"}]}""");

        Assert.Equal("slide/2/comment/1", (string?)Slides.Op(result, 0)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Check this", "Numbers?"], saved.CommentAuthors.ToArray().SelectMany(author => author.Comments.ToArray()).Select(comment => comment.Text).Order(StringComparer.Ordinal));
        Assert.Equal(["Ann", "Bob"], saved.CommentAuthors.ToArray().Select(author => author.Name));
    }

    // A comment by Ann on Data goes before Bob's, so it renumbers "Numbers?" from 2 to 3; a delete renumbers the comments after it.
    [Theory]
    [InlineData("""{"add": "comment", "in": "slide/2", "args": {"author": "author/1", "text": "Late"}}""", "slide/2/comment/3")]
    [InlineData("""{"delete": "slide/2/comment/1"}""", "slide/2/comment/1")]
    public void A_comment_changed_before_an_add_or_delete_that_renumbers_it_reports_its_final_address_and_its_own_rows(string renumber, string final)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"set": "slide/2/comment/2", "props": {"text": "Changed"}}, {{{renumber}}}]}""");

        Assert.Equal(final, (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal(("Changed", "author/2"), ((string?)Slides.Now(result, 0)["text"], (string?)Slides.Now(result, 0)["author"]));
        Assert.Equal("Changed", (string?)Slides.Props(output, final)["text"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Changed"], saved.Slides[1].GetSlideComments(saved.CommentAuthors[1]).Select(comment => comment.Text));
    }

    [Fact]
    public void A_comment_changed_before_a_delete_of_an_earlier_comment_by_the_same_author_is_refused_naming_the_change()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            ISlide slide = Deck.AddSlide(presentation, "Only");
            ICommentAuthor ann = presentation.CommentAuthors.AddAuthor("Ann", "A");
            ann.Comments.AddComment("First", slide, new Aspose.Slides.Foss.Drawing.PointF(1, 1), new DateTime(2026, 1, 1));
            ann.Comments.AddComment("Second", slide, new Aspose.Slides.Foss.Drawing.PointF(2, 2), new DateTime(2026, 1, 2));
        });

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"),
            """{"ops": [{"set": "slide/1/comment/2", "props": {"text": "Changed"}}, {"delete": "slide/1/comment/1"}]}""", "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Comments_added_for_two_authors_of_the_same_name_and_initials_each_report_their_own_text_and_author()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            Deck.AddSlide(presentation, "Only");
            presentation.CommentAuthors.AddAuthor("Sam", "S");
            presentation.CommentAuthors.AddAuthor("Sam", "S");
        });
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "comment", "in": "slide/1", "args": {"author": "author/2", "text": "From two"}},
                     {"add": "comment", "in": "slide/1", "args": {"author": "author/1", "text": "From one"}}]}
            """);

        Assert.Equal([("From two", "author/2"), ("From one", "author/1")],
            new[] { 0, 1 }.Select(i => ((string?)Slides.Now(result, i)["text"], (string?)Slides.Now(result, i)["author"])));
        using Presentation saved = Deck.Open(output);
        Assert.Equal([["From one"], ["From two"]], saved.CommentAuthors.ToArray().Select(author => author.Comments.ToArray().Select(comment => comment.Text).ToArray()));
    }

    [Fact]
    public void A_comment_a_later_delete_leaves_in_place_is_changed_and_reported_deleted_when_deleted_too()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"set": "slide/2/comment/1", "props": {"text": "Changed"}}, {"delete": "slide/2/comment/2"}, {"delete": "slide/2/comment/1"}]}
            """);

        Assert.Equal("slide/2/comment/1", (string?)Slides.Op(result, 0)["at"]);
        Assert.False(Slides.Op(result, 0).ContainsKey("now"));
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Check this"], saved.CommentAuthors.ToArray().SelectMany(author => author.Comments.ToArray()).Select(comment => comment.Text));
    }

    [Fact]
    public void A_comment_changed_after_the_add_and_delete_that_renumber_it_is_the_comment_at_that_position_then()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"delete": "slide/2/comment/1"},
                     {"add": "comment", "in": "slide/2", "args": {"author": "author/1", "text": "Late"}},
                     {"set": "slide/2/comment/2", "props": {"text": "Changed"}}]}
            """);

        Assert.Equal(("slide/2/comment/2", "author/2"), ((string?)Slides.Op(result, 2)["at"], (string?)Slides.Now(result, 2)["author"]));
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Late"], saved.Slides[1].GetSlideComments(saved.CommentAuthors[0]).Select(comment => comment.Text));
        Assert.Equal(["Changed"], saved.CommentAuthors[1].Comments.ToArray().Select(comment => comment.Text));
    }
}

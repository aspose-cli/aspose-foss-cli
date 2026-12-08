using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class SlideTests
{
    [Fact]
    [Covers("delete slide")]
    public void Deleting_a_slide_with_notes_and_a_comment_leaves_a_deck_that_reads_completely()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        // Intro is the first section's only slide, which may not be deleted while the section stands; this deck has none.
        using (Presentation presentation = Deck.Open(deck))
        {
            presentation.Sections.Clear();
            presentation.Save(deck, Aspose.Slides.Foss.Export.SaveFormat.Pptx);
        }

        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "slide/1"}]}""");

        Assert.Equal("slide/1", (string?)Slides.Op(result, 0)["at"]);
        Assert.Null(Slides.Op(result, 0)["now"]);
        Assert.Empty(Deck.DanglingRelationships(output));
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Data", "End"], saved.Slides.Select(slide => slide.Name));
        Assert.All(saved.Slides, slide => Assert.Null(slide.NotesSlideManager.NotesSlide));
        Assert.Equal(["Agreed", "Numbers?"], saved.CommentAuthors.ToArray().SelectMany(author => author.Comments.ToArray()).Select(comment => comment.Text));
        Assert.All(saved.CommentAuthors.ToArray().SelectMany(author => author.Comments.ToArray()), comment => Assert.Equal("Data", comment.Slide.Name));
        Assert.Equal(["Grid", "Oval", "Photo", "Closing"], saved.Slides.SelectMany(Deck.Shapes).Select(shape => shape.Name));
        Assert.Equal(Deck.PhotoBytes, ((IPictureFrame)Deck.Named(saved.Slides[0], "Photo")).PictureFormat!.Picture.Image!.BinaryData);
        // The CLI reads every object of what is left.
        Assert.Contains("slide/2/shape/2", Slides.ReadAll(output).Keys);
    }
}

using System.Text.Json.Nodes;
using System.Xml.Linq;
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

    // Sections A (S1 to S3), B (S4, S5) and C (S6): S4 starts a later section, S6 is C's only slide;
    // and a deck whose first section holds only S1.
    [Theory]
    [InlineData("1 4 6", "slide/4")]
    [InlineData("1 4 6", "slide/6")]
    [InlineData("1 2", "slide/1")]
    public void Deleting_a_slide_that_starts_a_later_section_or_is_the_first_section_s_only_slide_is_unsupported(string starts, string slide)
    {
        using var workspace = new Workspace();
        string deck = MakeSectioned(workspace.PathOf("deck.pptx"), starts);

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"delete": "{{{slide}}}"}]}""", "FEATURE_UNSUPPORTED", 6);

        Assert.Contains("section", (string?)error["message"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"delete": "slide/1"}""", "A: S2 S3 | B: S4 S5 | C: S6")]
    [InlineData("""{"delete": "slide/2"}""", "A: S1 S3 | B: S4 S5 | C: S6")]
    [InlineData("""{"delete": "slide/5"}""", "A: S1 S2 S3 | B: S4 | C: S6")]
    [InlineData("""{"delete": "section/2"}, {"delete": "slide/4"}""", "A: S1 S2 S3 S5 | C: S6")]
    public void Deleting_any_other_slide_keeps_every_section_on_the_slides_that_remain(string ops, string sections)
    {
        using var workspace = new Workspace();
        string deck = MakeSectioned(workspace.PathOf("deck.pptx"), "1 4 6");
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, $$$"""{"ops": [{{{ops}}}]}""");

        using (Presentation saved = Deck.Open(output))
        {
            Assert.Equal(sections, string.Join(" | ", saved.Sections.Select(section =>
                $"{section.Name}: {string.Join(' ', section.GetSlidesListOfSection().Select(slide => slide.Name))}")));
            string[] names = [.. saved.Slides.Select(slide => slide.Name)];
            Assert.Equal(
                saved.Sections.Select(section => (Array.IndexOf(names, section.StartedFromSlide!.Name) + 1, section.GetSlidesListOfSection().Count)),
                Slides.Objects(Slides.Success(Slides.Run("slides", "read", output, "--kind", "section")))
                    .Select(item => (int.Parse(((string)item["props"]!["firstSlide"]!)["slide/".Length..], System.Globalization.CultureInfo.InvariantCulture), (int)item["props"]!["slideCount"]!)));
        }

        XElement presentation = Deck.ReadPart(output, "ppt/presentation.xml").Root!;
        string[] held = [.. presentation.Element(Deck.P + "sldIdLst")!.Elements(Deck.P + "sldId").Select(id => (string)id.Attribute("id")!)];
        string[] named = [.. presentation.Descendants().Where(element => element.Name.LocalName == "sldId" && element.Name.Namespace != Deck.P).Select(id => (string)id.Attribute("id")!)];
        Assert.Equal(held.Order(StringComparer.Ordinal), named.Order(StringComparer.Ordinal));
    }

    /// <summary>Slides S1 to S6 (or as many as the last start needs, at least 2), a section from each of the starts, named A, B, C.</summary>
    private static string MakeSectioned(string path, string starts) => Deck.Build(path, presentation =>
    {
        int[] first = [.. starts.Split(' ').Select(start => int.Parse(start, System.Globalization.CultureInfo.InvariantCulture))];
        ISlide[] slides = [.. Enumerable.Range(1, first[^1] == 2 ? 3 : 6).Select(n => Deck.AddSlide(presentation, $"S{n}"))];
        for (int i = 0; i < first.Length; i++)
        {
            presentation.Sections.AddSection(((char)('A' + i)).ToString(), slides[first[i] - 1]);
        }
    });
}

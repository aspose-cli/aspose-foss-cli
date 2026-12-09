using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class SectionTests
{
    [Fact]
    [Covers("add section in presentation")]
    public void Sections_added_in_order_hold_the_slides_from_their_start_to_the_next_section()
    {
        using var workspace = new Workspace();
        string deck = MakeFour(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "section", "in": "presentation", "args": {"name": "Start", "slide": "slide/1"}},
                     {"add": "section", "in": "presentation", "args": {"name": "Middle", "slide": "slide/3"}}]}
            """);

        Assert.Equal(["section/1", "section/2"], Slides.Ats(result));
        Assert.Equal(("slide/3", 2), ((string?)Slides.Now(result, 1)["firstSlide"], (int)Slides.Now(result, 1)["slideCount"]!));
        Assert.Equal([("Start", "S1 S2"), ("Middle", "S3 S4")], SectionsOf(output));
    }

    // The first section can only start at slide 1; a later one only after every start there is, the same start included.
    [Theory]
    [InlineData(null, "slide/3")]
    [InlineData("slide/3", "slide/2")]
    [InlineData("slide/3", "slide/3")]
    [InlineData("slide/3", "slide/1")]
    public void A_section_that_would_not_start_after_every_existing_start_is_unsupported_and_writes_nothing(string? existing, string start)
    {
        using var workspace = new Workspace();
        string deck = MakeFour(workspace.PathOf("deck.pptx"), existing);

        Slides.Refused(deck, workspace.PathOf("out.pptx"),
            $$$"""{"ops": [{"add": "section", "in": "presentation", "args": {"name": "Early", "slide": "{{{start}}}"}}]}""", "FEATURE_UNSUPPORTED", 6);
    }

    [Fact]
    [Covers("delete section")]
    public void Deleting_a_section_keeps_its_slides_in_the_section_before()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "section/2"}]}""");

        Assert.Equal("section/2", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal([("Opening", "Intro Data End")], SectionsOf(output));
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Intro", "Data", "End"], saved.Slides.Select(slide => slide.Name));
    }

    /// <summary>Four slides S1 to S4; with a start, sections "First" from S1 and "Existing" from that slide.</summary>
    private static string MakeFour(string path, string? start = null) => Deck.Build(path, presentation =>
    {
        ISlide[] slides = [.. new[] { "S1", "S2", "S3", "S4" }.Select(name => Deck.AddSlide(presentation, name))];
        if (start is not null)
        {
            presentation.Sections.AddSection("First", slides[0]);
            presentation.Sections.AddSection("Existing", slides[int.Parse(start.Split('/')[1], System.Globalization.CultureInfo.InvariantCulture) - 1]);
        }
    });

    private static (string, string)[] SectionsOf(string path)
    {
        using Presentation saved = Deck.Open(path);
        return [.. saved.Sections.Select(section => (section.Name, string.Join(' ', section.GetSlidesListOfSection().Select(slide => slide.Name))))];
    }
}

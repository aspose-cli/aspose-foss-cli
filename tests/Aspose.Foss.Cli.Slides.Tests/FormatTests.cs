using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class FormatTests
{
    [Theory]
    [MemberData(nameof(CreateTests.Formats), MemberType = typeof(CreateTests))]
    public void An_edit_writes_the_format_of_its_input(string format, string contentType)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck." + format));
        string output = workspace.PathOf("out." + format);

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"set": "slide/1", "props": {"name": "Edited"}}]}""");

        Assert.Equal(format, (string?)result["format"]);
        Assert.Equal(contentType, Deck.MainContentType(output));
        using Presentation saved = Deck.Open(output);
        Assert.Equal("Edited", saved.Slides[0].Name);
    }

    [Fact]
    public void An_out_with_another_format_s_extension_is_refused_and_nothing_is_written()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.ppsx");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", """{"ops": [{"set": "slide/1", "props": {"name": "Edited"}}]}""", "--out", output);

        Slides.Failure(run, "FORMAT_UNSUPPORTED", 6);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_file_that_is_not_a_presentation_is_file_corrupt()
    {
        using var workspace = new Workspace();
        string file = workspace.Write("notes.pptx", "These are plain notes, not a presentation.");

        Slides.Failure(Slides.Run("slides", "read", file), "FILE_CORRUPT", 3);
    }
}

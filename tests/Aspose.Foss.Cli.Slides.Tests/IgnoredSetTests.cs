using System.Text.Json.Nodes;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

// Holder is a placeholder whose position the engine reads from the layout and whose x it does not
// take: setting it leaves 72, in memory and in the file.
public class IgnoredSetTests
{
    [Fact]
    public void A_set_the_engine_ignores_is_an_engine_error_naming_the_operation_and_row_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeInheritedPlaceholder(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int holder = Deck.IdOf(deck, 0, "Holder");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", Ops(holder, 200), "--out", output);

        JsonNode details = Expect.Failure(run, "ENGINE_ERROR", 6)["details"]!;
        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal($"slide/1/shape/{holder}", (string?)details["at"]);
        Assert.Equal("x", (string?)details["requested"]);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_set_the_engine_ignores_leaves_an_existing_out_target_byte_identical()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeInheritedPlaceholder(workspace.PathOf("deck.pptx"));
        string target = Deck.Make(workspace.PathOf("target.pptx"), new SlideSpec("Existing"));
        byte[] before = File.ReadAllBytes(target);
        int holder = Deck.IdOf(deck, 0, "Holder");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", Ops(holder, 200), "--out", target, "--overwrite");

        Expect.Failure(run, "ENGINE_ERROR", 6);
        Assert.Equal(before, File.ReadAllBytes(target));
    }

    [Fact]
    public void Setting_a_row_the_engine_ignores_to_the_value_it_already_has_succeeds()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeInheritedPlaceholder(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int holder = Deck.IdOf(deck, 0, "Holder");

        JsonObject result = Slides.Edit(deck, output, Ops(holder, 72));

        Assert.Equal(72.0, (double)Slides.Op(result, 0)["now"]!["x"]!);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(72f, Deck.Shape(saved.Slides[0], holder).X);
    }

    [Fact]
    public void An_ordinary_shape_beside_the_placeholder_takes_a_new_x()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeInheritedPlaceholder(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int free = Deck.IdOf(deck, 0, "Free");

        JsonObject result = Slides.Edit(deck, output, Ops(free, 200));

        Assert.Equal(200.0, (double)Slides.Op(result, 0)["now"]!["x"]!);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(200f, Deck.Shape(saved.Slides[0], free).X);
    }

    [Theory]
    [InlineData("slide/1/notes")]
    [InlineData("slide/1/notes/paragraph/1/run/1")]
    public void Editing_notes_text_without_a_body_placeholder_is_ENGINE_ERROR_and_writes_nothing(string target)
    {
        using var workspace = new Workspace();
        string deck = MakeNotesWithoutBodyPlaceholder(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject error = Slides.Refused(deck, output,
            $$$"""{"ops": [{"set": "{{{target}}}", "props": {"text": "Updated note"}}]}""",
            "ENGINE_ERROR",
            6);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    private static string MakeNotesWithoutBodyPlaceholder(string path)
    {
        Deck.Build(path, presentation =>
        {
            Deck.AddSlide(presentation, "Intro").NotesSlideManager.AddNotesSlide().NotesTextFrame.Text = "Speaker note";
        });
        Deck.ChangePart(path, "ppt/notesSlides/notesSlide1.xml", part =>
        {
            foreach (XElement shape in part.Descendants(Deck.P + "sp")
                .Where(sp => (string?)sp.Descendants(Deck.P + "ph").FirstOrDefault()?.Attribute("type") != "sldImg")
                .ToArray())
            {
                shape.Remove();
            }
        });
        return path;
    }

    private static string Ops(int id, int x) => $$$"""{"ops": [{"set": "slide/1/shape/{{{id}}}", "props": {"x": {{{x}}}}}]}""";
}

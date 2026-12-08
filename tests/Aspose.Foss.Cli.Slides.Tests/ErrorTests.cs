using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ErrorTests
{
    [Fact]
    public void An_address_that_finds_nothing_is_refused_with_the_operation_and_the_address()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops",
            """{"ops": [{"set": "slide/1", "props": {"name": "Fine"}}, {"set": "slide/1/shape/999", "props": {"name": "Lost"}}]}""",
            "--out", output);

        JsonObject error = Slides.Failure(run, "ADDRESS_NOT_FOUND", 4);
        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Equal("slide/1/shape/999", (string?)error["details"]!["at"]);
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("Link")]
    [InlineData("Bare")]
    public void Setting_text_on_a_shape_without_a_text_frame_is_refused_when_the_operation_runs(string shapeName)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeFrameless(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int id = Deck.IdOf(deck, 0, shapeName);

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", $$$"""{"ops": [{"set": "slide/1/shape/{{{id}}}", "props": {"text": "Label"}}]}""", "--out", output);

        JsonNode details = Slides.Failure(run, "OPS_INVALID", 4)["details"]!;
        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal($"slide/1/shape/{id}", (string?)details["at"]);
        Assert.Equal("text", (string?)details["requested"]);
        Assert.Equal(["height", "name", "width", "x", "y"], Slides.Strings(details["available"]).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("""{"ops": [{"set": "slide/1", "props": {"color": "red"}}]}""", "color", new[] { "hidden", "name" })]
    [InlineData("""{"ops": [{"add": "slide", "in": "presentation"}]}""", "slide", new[] { "shape" })]
    [InlineData("""{"ops": [{"do": "clone", "args": {}}]}""", "clone", new string[0])]
    public void An_unknown_row_add_or_action_is_refused_with_what_is_available(string ops, string requested, string[] available)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", ops, "--out", output);

        JsonNode details = Slides.Failure(run, "OPS_INVALID", 4)["details"]!;
        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal(requested, (string?)details["requested"]);
        Assert.Equal(available, Slides.Strings(details["available"]).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void An_edit_that_fails_leaves_an_existing_out_target_byte_identical()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string target = Deck.Make(workspace.PathOf("target.pptx"), new SlideSpec("Existing"));
        byte[] before = File.ReadAllBytes(target);

        CliRun run = Slides.Run("slides", "edit", deck, "--ops",
            """{"ops": [{"delete": "slide/1"}, {"set": "slide/9", "props": {"name": "Lost"}}]}""",
            "--out", target, "--overwrite");

        Slides.Failure(run, "ADDRESS_NOT_FOUND", 4);
        Assert.Equal(before, File.ReadAllBytes(target));
    }
}

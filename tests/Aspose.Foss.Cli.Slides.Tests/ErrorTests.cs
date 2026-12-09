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

        JsonObject error = Expect.Failure(run, "ADDRESS_NOT_FOUND", 4);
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

        JsonNode details = Expect.Failure(run, "OPS_INVALID", 4)["details"]!;
        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal($"slide/1/shape/{id}", (string?)details["at"]);
        Assert.Equal("text", (string?)details["requested"]);
        Assert.Equal(TextTests.SettableGeometry.Order(StringComparer.Ordinal), Expect.Strings(details["available"]).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(output));
    }

    private static readonly string[] Adds = ["author", "autoShape", "column", "comment", "notes", "paragraph", "pictureFrame", "row", "section", "shape", "table", "textBox"];
    private static readonly string[] Roots = ["author", "image", "presentation", "section", "slide"];

    // What is not offered is refused as undeclared: no add slide, no add run, no layout or master kind.
    [Theory]
    [InlineData("""{"ops": [{"set": "slide/1", "props": {"color": "red"}}]}""", "color", new[] { "hidden", "name" })]
    [InlineData("""{"ops": [{"add": "slide", "in": "presentation"}]}""", "slide", null)]
    [InlineData("""{"ops": [{"add": "run", "in": "slide/1/shape/2/paragraph/1", "args": {"text": "x"}}]}""", "run", null)]
    [InlineData("""{"ops": [{"set": "layout/1", "props": {"name": "x"}}]}""", "layout", new[] { "author", "image", "presentation", "section", "slide" })]
    [InlineData("""{"ops": [{"set": "master/1", "props": {"name": "x"}}]}""", "master", new[] { "author", "image", "presentation", "section", "slide" })]
    [InlineData("""{"ops": [{"do": "clone", "args": {}}]}""", "clone", new[] { "merge_cells" })]
    public void What_is_not_declared_is_refused_with_what_is_available(string ops, string requested, string[]? available)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonNode details = Slides.Refused(deck, workspace.PathOf("out.pptx"), ops, "OPS_INVALID", 4)["details"]!;

        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal(requested, (string?)details["requested"]);
        Assert.Equal(available ?? Adds, Expect.Strings(details["available"]).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("--kind", "layout")]
    [InlineData("--kind", "master")]
    [InlineData("--at", "layout/1")]
    [InlineData("--at", "master/1")]
    public void Reading_a_layout_or_a_master_is_refused_as_undeclared(string option, string value)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonNode details = Expect.Failure(Slides.Run("slides", "read", deck, option, value), "OPTION_INVALID", 2)["details"]!;

        Assert.Equal(value.Split('/')[0], (string?)details["requested"]);
        Assert.DoesNotContain(value.Split('/')[0], Expect.Strings(details["available"]));
        if (option == "--at")
        {
            Assert.Equal(Roots, Expect.Strings(details["available"]).Order(StringComparer.Ordinal));
        }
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

        Expect.Failure(run, "ADDRESS_NOT_FOUND", 4);
        Assert.Equal(before, File.ReadAllBytes(target));
    }
}

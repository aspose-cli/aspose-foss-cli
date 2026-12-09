using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class AddressTests
{
    [Fact]
    public void After_a_slide_is_deleted_the_slides_behind_it_move_up()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        Slides.Edit(deck, output, """{"ops": [{"delete": "slide/1"}]}""");

        JsonObject result = Expect.Success(Slides.Run("slides", "read", output, "--kind", "slide"));

        Assert.Equal(
            [("slide/1", "Second"), ("slide/2", "Third")],
            Slides.Objects(result).Select(item => ((string?)item["at"], (string?)item["props"]!["name"])));
    }

    [Fact]
    public void In_a_batch_each_address_is_resolved_as_its_operation_finds_the_document_and_reported_as_it_ends()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"set": "slide/2", "props": {"name": "Changed"}}, {"delete": "slide/1"}]}
            """);

        JsonObject set = Slides.Op(result, 0);
        Assert.Equal("slide/1", (string?)set["at"]);
        Assert.Equal("Changed", (string?)set["now"]!["name"]);
        Assert.Equal("slide/1", (string?)Slides.Op(result, 1)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Changed", "Third"], saved.Slides.Select(slide => slide.Name));
    }

    [Fact]
    public void An_object_deleted_later_in_the_batch_reports_now_null_even_when_another_took_its_position()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"set": "slide/1", "props": {"name": "Doomed"}}, {"delete": "slide/1"}]}
            """);

        JsonObject set = Slides.Op(result, 0);
        Assert.Equal("slide/1", (string?)set["at"]);
        Assert.Null(set["now"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Second", "Third"], saved.Slides.Select(slide => slide.Name));
    }

    [Fact]
    public void A_shape_is_addressed_by_the_engine_s_id_which_an_edit_and_its_save_keep()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int title = Deck.IdOf(deck, 0, "Title");
        int plain = Deck.IdOf(deck, 0, "Plain");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"delete": "slide/1/shape/{{{title}}}"}, {"set": "slide/1/shape/{{{plain}}}", "props": {"name": "Kept"}}]}""");

        Assert.Equal($"slide/1/shape/{plain}", (string?)Slides.Op(result, 1)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal([(plain, "Kept")], Deck.Shapes(saved.Slides[0]).Select(shape => (shape.UniqueId, shape.Name)));
    }

    [Fact]
    public void A_shape_added_in_one_edit_is_addressed_in_the_next_by_the_at_the_first_reported()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string first = workspace.PathOf("first.pptx");
        string second = workspace.PathOf("second.pptx");
        JsonObject added = Slides.Edit(deck, first, """
            {"ops": [{"add": "shape", "in": "slide/1", "args": {"x": 10, "y": 10, "width": 50, "height": 50, "text": "Added"}}]}
            """);
        string at = (string)Slides.Op(added, 0)["at"]!;

        JsonObject result = Slides.Edit(first, second, $$$"""{"ops": [{"set": "{{{at}}}", "props": {"text": "Edited"}}]}""");

        Assert.Equal(at, (string?)Slides.Op(result, 0)["at"]);
        using Presentation saved = Deck.Open(second);
        int id = int.Parse(at.Split('/')[^1], CultureInfo.InvariantCulture);
        Assert.Equal("Edited", Deck.TextOf(Deck.Shape(saved.Slides[0], id)));
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class EditTests
{
    [Fact]
    public void Setting_a_slide_s_name_and_hidden_is_saved_and_read_back()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"set": "slide/2", "props": {"name": "Renamed", "hidden": true}}]}""");

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal("slide/2", (string?)op["at"]);
        Assert.Equal("Renamed", (string?)op["now"]!["name"]);
        Assert.True((bool)op["now"]!["hidden"]!);
        using Presentation saved = Deck.Open(output);
        Assert.Equal("Renamed", saved.Slides[1].Name);
        Assert.True(saved.Slides[1].Hidden);
    }

    [Fact]
    public void Setting_every_writable_row_of_a_shape_is_saved_and_read_back()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int title = Deck.IdOf(deck, 0, "Title");

        JsonObject result = Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "slide/1/shape/{{{title}}}",
                      "props": {"name": "Heading", "x": 18, "y": 27, "width": 360, "height": 90, "text": "Changed text"}}]}
            """);

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal($"slide/1/shape/{title}", (string?)op["at"]);
        JsonObject now = op["now"]!.AsObject();
        Assert.Equal(("Heading", "Changed text"), ((string?)now["name"], (string?)now["text"]));
        Assert.Equal([18.0, 27.0, 360.0, 90.0], new[] { "x", "y", "width", "height" }.Select(row => (double)now[row]!));
        using Presentation saved = Deck.Open(output);
        IShape shape = Deck.Shape(saved.Slides[0], title);
        Assert.Equal(("Heading", "Changed text"), (shape.Name, Deck.TextOf(shape)));
        Assert.Equal([18f, 27f, 360f, 90f], [shape.X, shape.Y, shape.Width, shape.Height]);
    }

    // To counts every shape of the slide in z-order; the slide here holds only shapes the engine lists.
    [Theory]
    [InlineData(0, new[] { "C", "A", "B" })]
    [InlineData(1, new[] { "A", "C", "B" })]
    [Covers("move shape")]
    public void Moving_a_shape_puts_it_at_that_z_order_position_and_keeps_its_address(int to, string[] order)
    {
        using var workspace = new Workspace();
        string deck = Deck.Make(workspace.PathOf("deck.pptx"), new SlideSpec("Stack",
            new BoxSpec("A", 10, 10, 50, 50), new BoxSpec("B", 20, 20, 50, 50), new BoxSpec("C", 30, 30, 50, 50)));
        string output = workspace.PathOf("out.pptx");
        int c = Deck.IdOf(deck, 0, "C");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"move": "slide/1/shape/{{{c}}}", "to": {{{to}}}}]}""");

        Assert.Equal($"slide/1/shape/{c}", (string?)Slides.Op(result, 0)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(order, Deck.Shapes(saved.Slides[0]).Select(shape => shape.Name));
        Assert.Equal(c, Deck.IdOf(saved, 0, "C"));
    }

    [Fact]
    [Covers("add shape")]
    public void Adding_a_shape_with_text_makes_a_rectangle_there_with_that_text()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "shape", "in": "slide/3", "args": {"x": 36, "y": 72, "width": 216, "height": 108, "text": "New box"}}]}
            """);

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal("New box", (string?)op["now"]!["text"]);
        using Presentation saved = Deck.Open(output);
        IAutoShape shape = Assert.IsType<IAutoShape>(Assert.Single(Deck.Shapes(saved.Slides[2])), exactMatch: false);
        Assert.Equal($"slide/3/shape/{shape.UniqueId}", (string?)op["at"]);
        Assert.Equal(ShapeType.Rectangle, shape.ShapeType);
        Assert.Equal([36f, 72f, 216f, 108f], [shape.X, shape.Y, shape.Width, shape.Height]);
        Assert.Equal("New box", Deck.TextOf(shape));
    }

    [Fact]
    [Covers("add shape")]
    public void Adding_a_shape_without_text_makes_a_rectangle_there()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "shape", "in": "slide/3", "args": {"x": 36, "y": 72, "width": 216, "height": 108}}]}
            """);

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal([36.0, 72.0, 216.0, 108.0], new[] { "x", "y", "width", "height" }.Select(row => (double)op["now"]![row]!));
        using Presentation saved = Deck.Open(output);
        IAutoShape shape = Assert.IsType<IAutoShape>(Assert.Single(Deck.Shapes(saved.Slides[2])), exactMatch: false);
        Assert.Equal($"slide/3/shape/{shape.UniqueId}", (string?)op["at"]);
        Assert.Equal(ShapeType.Rectangle, shape.ShapeType);
        Assert.Equal([36f, 72f, 216f, 108f], [shape.X, shape.Y, shape.Width, shape.Height]);
    }

    [Fact]
    [Covers("delete shape")]
    public void Deleting_a_shape_removes_only_that_shape()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int title = Deck.IdOf(deck, 0, "Title");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"delete": "slide/1/shape/{{{title}}}"}]}""");

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal($"slide/1/shape/{title}", (string?)op["at"]);
        Assert.Null(op["now"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["Plain"], Deck.Shapes(saved.Slides[0]).Select(shape => shape.Name));
    }

    [Fact]
    [Covers("delete slide")]
    public void Deleting_a_slide_removes_only_that_slide()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "slide/2"}]}""");

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal("slide/2", (string?)op["at"]);
        Assert.Null(op["now"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["First", "Third"], saved.Slides.Select(slide => slide.Name));
    }
}

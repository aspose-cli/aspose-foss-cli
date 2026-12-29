using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ShapeTests
{
    [Fact]
    [Covers("add shape in slide")]
    public void Adding_a_shape_makes_a_rectangle_there_with_the_text_given()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "shape", "in": "slide/3", "args": {"x": 36, "y": 72.3, "width": 216, "height": 108, "text": "New box"}},
                     {"add": "shape", "in": "slide/3", "args": {"x": 300, "y": 72, "width": 50, "height": 50}}]}
            """);

        using Presentation saved = Deck.Open(output);
        IAutoShape[] shapes = [.. Deck.Shapes(saved.Slides[2]).Cast<IAutoShape>()];
        Assert.Equal([$"slide/3/shape/{shapes[0].UniqueId}", $"slide/3/shape/{shapes[1].UniqueId}"],
            Slides.Ats(result));
        Assert.All(shapes, shape => Assert.Equal(ShapeType.Rectangle, shape.ShapeType));
        // A float the engine keeps reads as its shortest round-trip form, 72.3, not as the double it widens to.
        Assert.Equal([36f, 72.3f, 216f, 108f], [shapes[0].X, shapes[0].Y, shapes[0].Width, shapes[0].Height]);
        Assert.Equal(72.3, (double)Slides.Now(result, 0)["y"]!);
        Assert.Equal("New box", Deck.TextOf(shapes[0]));
        Assert.Equal([300f, 72f, 50f, 50f], [shapes[1].X, shapes[1].Y, shapes[1].Width, shapes[1].Height]);
    }

    [Fact]
    [Covers("add autoShape in slide")]
    public void Adding_an_auto_shape_makes_that_geometry_there()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "autoShape", "in": "slide/3", "args": {"shapeType": "Ellipse", "x": 40, "y": 50, "width": 120, "height": 80}}]}
            """);

        using Presentation saved = Deck.Open(output);
        IAutoShape shape = Assert.IsAssignableFrom<IAutoShape>(Assert.Single(Deck.Shapes(saved.Slides[2])));
        Assert.Equal($"slide/3/shape/{shape.UniqueId}", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal(ShapeType.Ellipse, shape.ShapeType);
        Assert.Equal([40f, 50f, 120f, 80f], [shape.X, shape.Y, shape.Width, shape.Height]);
        Assert.Equal("Ellipse", (string?)Slides.Now(result, 0)["shapeType"]);
    }

    /// <summary>The geometries <c>add autoShape</c> declares.</summary>
    private static string[] Geometries => [.. PersistenceTests.Table.AddEnumMembers
        .Where(item => item.Argument == "autoShape.shapeType")
        .Select(item => item.Member)];

    public static TheoryData<string> DeclaredGeometries => [.. Geometries];

    [Theory]
    [MemberData(nameof(DeclaredGeometries))]
    public void Every_declared_geometry_is_created_saved_and_reopened_as_that_geometry(string geometry)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, $$$"""
            {"ops": [{"add": "autoShape", "in": "slide/3", "args": {"shapeType": "{{{geometry}}}", "x": 40, "y": 50, "width": 120, "height": 80}}]}
            """);

        using Presentation saved = Deck.Open(output);
        Assert.Equal(Enum.Parse<ShapeType>(geometry), Assert.IsAssignableFrom<IAutoShape>(Assert.Single(Deck.Shapes(saved.Slides[2]))).ShapeType);
    }

    [Fact]
    public void A_geometry_of_the_engine_that_is_not_declared_is_refused()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        Assert.True(Enum.IsDefined(ShapeType.Gear6));
        Assert.DoesNotContain("Gear6", Geometries);

        Slides.Refused(deck, workspace.PathOf("out.pptx"), """
            {"ops": [{"add": "autoShape", "in": "slide/3", "args": {"shapeType": "Gear6", "x": 40, "y": 50, "width": 120, "height": 80}}]}
            """, "OPS_INVALID", 4);
    }

    [Fact]
    [Covers("add textBox in slide")]
    public void Adding_a_text_box_makes_an_unfilled_unlined_box_with_the_text_centred()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "textBox", "in": "slide/3", "args": {"x": 40, "y": 50, "width": 200, "height": 40, "text": "Caption\nSecond"}}]}
            """);

        using Presentation saved = Deck.Open(output);
        IAutoShape box = Assert.IsAssignableFrom<IAutoShape>(Assert.Single(Deck.Shapes(saved.Slides[2])));
        Assert.Equal($"slide/3/shape/{box.UniqueId}", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal([40f, 50f, 200f, 40f], [box.X, box.Y, box.Width, box.Height]);
        Assert.Equal(["Caption", "Second"], box.TextFrame!.Paragraphs.AsIEnumerable.Select(paragraph => paragraph.Text));
        Assert.All(box.TextFrame.Paragraphs.AsIEnumerable, paragraph => Assert.Equal(TextAlignment.Center, paragraph.ParagraphFormat.Alignment));
        // Without a style to inherit from, a fill and a line that are not defined are none.
        Assert.True(box.IsTextBox);
        Assert.Null(box.ShapeStyle);
        Assert.Contains(box.FillFormat.FillType, new[] { FillType.NoFill, FillType.NotDefined });
        Assert.Contains(box.LineFormat.FillFormat.FillType, new[] { FillType.NoFill, FillType.NotDefined });
    }

    [Fact]
    [Covers("add table in slide")]
    public void Adding_a_table_makes_one_column_per_width_and_one_row_per_height_with_empty_cells()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"add": "table", "in": "slide/3", "args": {"x": 20, "y": 30, "columnWidths": [80, 100.5, 60], "rowHeights": [25, 35]}}]}
            """);

        using Presentation saved = Deck.Open(output);
        ITable table = Assert.IsAssignableFrom<ITable>(Assert.Single(Deck.Shapes(saved.Slides[2])));
        Assert.Equal($"slide/3/shape/{table.UniqueId}", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal([20f, 30f], [table.X, table.Y]);
        Assert.Equal([80f, 100.5f, 60f], table.Columns.AsIEnumerable.Select(column => column.Width));
        Assert.Equal([25f, 35f], table.Rows.AsIEnumerable.Select(row => row.MinimalHeight));
        Assert.All(table.Rows.AsIEnumerable.SelectMany(row => row.AsIEnumerable), cell => Assert.Equal("", cell.TextFrame!.Text));
        Assert.Equal("table", (string?)Slides.Now(result, 0)["type"]);
    }

    [Fact]
    [Covers("delete shape")]
    public void Deleting_a_shape_removes_only_that_shape_and_the_others_keep_their_ids()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        int title = Deck.IdOf(deck, 0, "Title");
        int plain = Deck.IdOf(deck, 0, "Plain");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"delete": "slide/1/shape/{{{title}}}"}]}""");

        JsonObject op = Slides.Op(result, 0);
        Assert.Equal($"slide/1/shape/{title}", (string?)op["at"]);
        Assert.Null(op["now"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal([("Plain", plain)], Deck.Shapes(saved.Slides[0]).Select(shape => (shape.Name, shape.UniqueId)));
        Assert.Equal(["Body"], Deck.Shapes(saved.Slides[1]).Select(shape => shape.Name));
    }

    // To counts every shape of the slide in z-order; the slide here holds only shapes the engine lists.
    [Theory]
    [InlineData(0, new[] { "C", "A", "B" })]
    [InlineData(1, new[] { "A", "C", "B" })]
    [Covers("move shape")]
    public void Moving_a_shape_puts_it_at_that_z_order_position_and_keeps_its_id(int to, string[] order)
    {
        using var workspace = new Workspace();
        string deck = Deck.Make(workspace.PathOf("deck.pptx"), new SlideSpec("Stack",
            new BoxSpec("A", 10, 10, 50, 50), new BoxSpec("B", 20, 20, 50, 50), new BoxSpec("C", 30, 30, 50, 50)));
        string output = workspace.PathOf("out.pptx");
        int[] ids = [.. new[] { "A", "B", "C" }.Select(name => Deck.IdOf(deck, 0, name))];

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"move": "slide/1/shape/{{{ids[2]}}}", "to": {{{to}}}}]}""");

        Assert.Equal($"slide/1/shape/{ids[2]}", (string?)Slides.Op(result, 0)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(order, Deck.Shapes(saved.Slides[0]).Select(shape => shape.Name));
        Assert.Equal(ids, new[] { "A", "B", "C" }.Select(name => Deck.IdOf(saved, 0, name)));
    }

    [Theory]
    [InlineData("x", "1e39")]
    [InlineData("width", "-1")]
    [InlineData("line.width", "-5")]
    public void Out_of_bounds_shape_numeric_properties_are_refused_and_write_nothing(string property, string value)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string title = Deck.At(deck, 0, "Title");

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"set": "{{{title}}}", "props": {"{{{property}}}": {{{value}}}}}]}
            """, "OPS_INVALID", 4);
    }

    [Fact]
    public void Setting_float_backed_properties_within_sub_ulp_of_their_current_value_succeeds_and_reads_back_normalized()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            ISlide slide = Deck.AddSlide(presentation, "First");
            IAutoShape shape = slide.Shapes!.AddAutoShape(ShapeType.Rectangle, 100, 36, 200, 50);
            shape.Name = "Box";
            shape.AddTextFrame("Hello");
            shape.TextFrame!.Paragraphs[0].Portions[0].PortionFormat!.FontHeight = 18;
        });
        string output = workspace.PathOf("out.pptx");
        string box = Deck.At(deck, 0, "Box");

        JsonObject result = Slides.Edit(deck, output, $$$"""
            {"ops": [
              {"set": "{{{box}}}", "props": {"x": 100.0000001}},
              {"set": "{{{box}}}/paragraph/1/run/1", "props": {"fontHeight": 18.0000001}}
            ]}
            """);

        Assert.Equal(100, (double)Slides.Now(result, 0)["x"]!);
        Assert.Equal(18, (double)Slides.Now(result, 1)["fontHeight"]!);
        using Presentation saved = Deck.Open(output);
        IAutoShape savedBox = Assert.IsAssignableFrom<IAutoShape>(Deck.Named(saved.Slides[0], "Box"));
        Assert.Equal(100f, savedBox.X);
        Assert.Equal(18f, savedBox.TextFrame!.Paragraphs[0].Portions[0].PortionFormat!.FontHeight);
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

// ECMA-376 / EMU numeric bounds and non-empty font names enforced before any file is written.
public sealed class InputBoundsTests : IDisposable
{
    private const string First = """{"set": "slide/1", "props": {"name": "Checked"}}""";

    private readonly Workspace workspace = new();
    private readonly string deck;
    private readonly string box;
    private readonly string table;

    public InputBoundsTests()
    {
        deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            ISlide slide = Deck.AddSlide(presentation, "Only");
            IAutoShape shape = slide.Shapes!.AddAutoShape(ShapeType.Rectangle, 36, 36, 200, 100);
            shape.Name = "Box";
            shape.AddTextFrame("Hello");
            ITable grid = slide.Shapes.AddTable(36, 160, [100], [30]);
            grid.Name = "Grid";
            grid.Rows[0][0].TextFrame!.Text = "r1c1";
        });
        box = Deck.At(deck, 0, "Box");
        table = Deck.At(deck, 0, "Grid");
    }

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("/paragraph/1", "marginLeft", "-1")]
    [InlineData("/paragraph/1", "marginLeft", "4033")]
    [InlineData("/paragraph/1", "indent", "-4033")]
    [InlineData("/paragraph/1", "indent", "4033")]
    [InlineData("/paragraph/1", "spaceBefore", "-1585")]
    [InlineData("/paragraph/1", "spaceBefore", "13201")]
    [InlineData("/paragraph/1", "spaceAfter", "-1585")]
    [InlineData("/paragraph/1", "spaceAfter", "13201")]
    [InlineData("", "line.width", "-1")]
    [InlineData("", "line.width", "1585")]
    [InlineData("", "x", "-169094")]
    [InlineData("", "x", "169094")]
    [InlineData("", "y", "-169094")]
    [InlineData("", "y", "169094")]
    [InlineData("", "width", "169094")]
    [InlineData("", "height", "169094")]
    [InlineData("", "rotation", "-35792")]
    [InlineData("", "rotation", "35792")]
    [InlineData("/paragraph/1/run/1", "latinFont", "\"\"")]
    [InlineData("/paragraph/1/run/1", "eastAsianFont", "\"\"")]
    public void Out_of_bounds_shape_paragraph_and_run_properties_are_OPS_INVALID_and_write_nothing(string subAddress, string property, string jsonValue)
    {
        string target = box + subAddress;
        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{{{First}}}, {"set": "{{{target}}}", "props": {"{{{property}}}": {{{jsonValue}}}}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Out_of_bounds_table_cell_border_width_is_OPS_INVALID_and_writes_nothing()
    {
        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{{{First}}}, {"set": "{{{table}}}/cell/1/1", "props": {"border.left.width": 1585}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Add_table_with_out_of_bounds_column_width_is_OPS_INVALID_and_writes_nothing()
    {
        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{{{First}}}, {"add": "table", "in": "slide/1", "args": {"x": 20, "y": 30, "columnWidths": [169094], "rowHeights": [25]}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData("/paragraph/1", "marginLeft", "0")]
    [InlineData("/paragraph/1", "marginLeft", "4032")]
    [InlineData("/paragraph/1", "indent", "-4032")]
    [InlineData("/paragraph/1", "indent", "4032")]
    [InlineData("/paragraph/1", "spaceBefore", "-1584")]
    [InlineData("/paragraph/1", "spaceAfter", "13200")]
    [InlineData("", "line.width", "1584")]
    [InlineData("", "rotation", "-35791")]
    [InlineData("", "rotation", "35791")]
    public void Boundary_numeric_values_round_trip_and_satisfy_ops_schema(string subAddress, string property, string jsonValue)
    {
        string target = box + subAddress;
        string output = workspace.PathOf("out.pptx");

        JsonObject edited = Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{target}}}", "props": {"{{{property}}}": {{{jsonValue}}}}}]}
            """);
        JsonObject read = Expect.Success(Slides.Run("slides", "read", output, "--at", target));

        PublishedSchema.AssertPropsSatisfyOps(Slides.Run, "slides", edited);
        PublishedSchema.AssertPropsSatisfyOps(Slides.Run, "slides", read);
    }
}

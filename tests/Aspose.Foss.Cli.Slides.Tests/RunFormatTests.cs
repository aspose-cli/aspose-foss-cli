using System.Text.Json.Nodes;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;
using Aspose.Slides.Foss.Drawing;

namespace Aspose.Foss.Cli.Slides.Tests;

// The engine places a font or a fill it adds to a run's a:rPr out of the schema's order, and PowerPoint
// silently drops it on opening while the engine still reads it back. The CLI refuses the row at that
// moment; one that lands in order, or that changes what is already there, goes through.
public class RunFormatTests
{
    // CT_TextCharacterProperties, one entry per place in its sequence. The fills, the effect containers
    // and each underline pair are choices that fill a single place, so a valid a:rPr holds at most one
    // of each entry and its children's places strictly rise.
    private static readonly string[][] SchemaOrder =
    [
        ["ln"], ["noFill", "solidFill", "gradFill", "blipFill", "pattFill", "grpFill"], ["effectLst", "effectDag"], ["highlight"],
        ["uLnTx", "uLn"], ["uFillTx", "uFill"], ["latin"], ["ea"], ["cs"], ["sym"], ["hlinkClick"], ["hlinkMouseOver"], ["rtl"], ["extLst"],
    ];

    [Theory]
    [InlineData("""[{"latinFont": "Arial", "fill.color": "#FF0000"}]""", 0)]
    [InlineData("""[{"latinFont": "Arial"}, {"fill.color": "#FF0000"}]""", 1)]
    [InlineData("""[{"eastAsianFont": "SimSun", "latinFont": "Arial"}]""", 0)]
    [InlineData("""[{"eastAsianFont": "SimSun", "fill.color": "#FF0000"}]""", 0)]
    [InlineData("""[{"fontHeight": 20}, {"eastAsianFont": "SimSun"}, {"latinFont": "Arial"}]""", 2)]
    public void A_new_run_font_or_colour_set_out_of_order_is_refused_naming_the_op_and_nothing_is_written(string props, int index)
    {
        using var workspace = new Workspace();
        (string deck, string run) = TextBoxDeck(workspace);

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), Ops(run, props), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(index, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData("\"#FF0000\"")]
    [InlineData("null")]
    public void Setting_the_fill_of_a_run_that_opens_with_a_latin_font_and_no_fill_is_refused(string color)
    {
        using var workspace = new Workspace();
        string deck = StyledDeck(workspace.PathOf("deck.pptx"), "latin");

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"),
            Ops(StyledRun(deck), $$"""[{"fill.color": {{color}}}]"""), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    // The run opens holding exactly these a:rPr children, and the new one would land before one of them.
    [Theory]
    [InlineData("cs", """{"eastAsianFont": "SimSun"}""")]
    [InlineData("sym", """{"eastAsianFont": "SimSun"}""")]
    [InlineData("ln", """{"fill.color": "#FF0000"}""")]
    [InlineData("ln effectLst", """{"fill.color": "#FF0000"}""")]
    [InlineData("uLn", """{"fill.color": "#FF0000"}""")]
    [InlineData("uFill", """{"fill.color": "#FF0000"}""")]
    public void A_new_run_font_or_colour_that_the_file_s_run_would_push_out_of_order_is_refused(string holds, string props)
    {
        using var workspace = new Workspace();
        string deck = StyledDeck(workspace.PathOf("deck.pptx"), holds);

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), Ops(StyledRun(deck), $"[{props}]"), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    // With a text effect and no outline the engine puts the new fill before the effects, where it belongs.
    [Theory]
    [InlineData("effectLst latin", "\"#FF0000\"", "solidFill effectLst latin")]
    [InlineData("effectLst latin", "null", "noFill effectLst latin")]
    [InlineData("effectLst uLn latin", "\"#FF0000\"", "solidFill effectLst uLn latin")]
    public void Colouring_a_run_with_a_text_effect_and_no_outline_is_saved_where_PowerPoint_keeps_it(string holds, string color, string saved)
    {
        using var workspace = new Workspace();
        string deck = StyledDeck(workspace.PathOf("deck.pptx"), holds);
        string output = workspace.PathOf("out.pptx");
        string run = StyledRun(deck);
        string props = $$"""[{"fill.color": {{color}}}]""";

        Slides.Edit(deck, output, Ops(run, props));

        AssertReadBack(output, run, props);
        string[] children = RunChildren(output);
        AssertSchemaOrder(children);
        Assert.Equal(saved.Split(' '), children);
    }

    [Theory]
    [InlineData("""[{"fill.color": "#FF0000", "latinFont": "Arial", "eastAsianFont": "SimSun"}]""", "solidFill latin ea")]
    [InlineData("""[{"fill.color": "#FF0000"}, {"latinFont": "Arial"}]""", "solidFill latin")]
    [InlineData("""[{"latinFont": "Arial"}, {"eastAsianFont": "SimSun"}]""", "latin ea")]
    public void A_new_run_s_colour_and_fonts_set_in_schema_order_are_saved_where_PowerPoint_keeps_them(string props, string elements)
    {
        using var workspace = new Workspace();
        (string deck, string run) = TextBoxDeck(workspace);
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, Ops(run, props));

        AssertReadBack(output, run, props);
        string[] children = RunChildren(output);
        AssertSchemaOrder(children);
        Assert.Equal(elements.Split(' '), children.Intersect(elements.Split(' ')));
    }

    [Theory]
    [InlineData("""[{"fill.color": "#00AA00", "latinFont": "Georgia"}]""")]
    [InlineData("""[{"latinFont": "Georgia", "fill.color": "#00AA00"}]""")]
    public void Changing_a_run_s_existing_colour_and_latin_font_is_allowed_in_either_order(string props)
    {
        using var workspace = new Workspace();
        string deck = StyledDeck(workspace.PathOf("deck.pptx"), "solidFill latin");
        string output = workspace.PathOf("out.pptx");
        string run = StyledRun(deck);

        Slides.Edit(deck, output, Ops(run, props));

        AssertReadBack(output, run, props);
        string[] children = RunChildren(output);
        AssertSchemaOrder(children);
        Assert.Equal(["solidFill", "latin"], children.Intersect(["solidFill", "latin"]));
    }

    // What blocked the row was set earlier in the batch, so the same changes in the schema's order go through.
    [Theory]
    [InlineData("""[{"latinFont": "Arial"}, {"fill.color": "#FF0000"}]""")]
    [InlineData("""[{"latinFont": "Arial", "fill.color": "#FF0000"}]""")]
    public void A_refusal_caused_by_an_earlier_set_of_the_batch_names_the_order_that_works(string props)
    {
        using var workspace = new Workspace();
        (string deck, string run) = TextBoxDeck(workspace);

        string message = RefusalMessage(deck, workspace.PathOf("out.pptx"), Ops(run, props));

        AssertNamesInOrder(message, ["fill.color", "latinFont", "eastAsianFont"]);
    }

    // What the file's run already holds stays before anything the batch sets, so no order helps. The CLI cannot tell
    // where the blocker came from, so the one message says both: the order for what the batch added, PowerPoint for the rest.
    [Theory]
    [InlineData("latin")]
    [InlineData("ln")]
    public void A_refusal_caused_by_what_the_file_already_holds_tells_the_caller_to_make_the_change_in_PowerPoint(string holds)
    {
        using var workspace = new Workspace();
        string deck = StyledDeck(workspace.PathOf("deck.pptx"), holds);

        string message = RefusalMessage(deck, workspace.PathOf("out.pptx"), Ops(StyledRun(deck), """[{"fill.color": "#FF0000"}]"""));

        Assert.Contains("make this change in PowerPoint", message, StringComparison.Ordinal);
    }

    // The engine places a shape's or a cell's fill in spPr or tcPr in order, so a font on its text does not matter.
    [Theory]
    [InlineData("shape")]
    [InlineData("cell")]
    public void A_shape_or_cell_fill_is_not_refused_when_its_run_has_a_latin_font(string holder)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string at = holder == "shape" ? Deck.At(deck, 0, "Title") : Deck.At(deck, 1, "Grid") + "/cell/2/1";
        string run = at + "/paragraph/1/run/1";

        Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{run}}}", "props": {"latinFont": "Arial"}}, {"set": "{{{at}}}", "props": {"fill.color": "#336699"}}]}
            """);

        Assert.Equal("Arial", (string?)Slides.Props(output, run)["latinFont"]);
        Assert.Equal("#336699", (string?)Slides.Props(output, at)["fill.color"]);
    }

    /// <summary>A one-slide deck holding only a text box added by the CLI, and the address of its run.</summary>
    private static (string Deck, string Run) TextBoxDeck(Workspace workspace)
    {
        string empty = Deck.Make(workspace.PathOf("empty.pptx"), new SlideSpec("Only"));
        string deck = workspace.PathOf("textBox.pptx");
        JsonObject result = Slides.Edit(empty, deck, """
            {"ops": [{"add": "textBox", "in": "slide/1", "args": {"x": 40, "y": 50, "width": 300, "height": 40, "text": "Caption"}}]}
            """);
        return (deck, (string)Slides.Op(result, 0)["at"]! + "/paragraph/1/run/1");
    }

    /// <summary>
    /// A one-slide deck holding only Styled, a rectangle whose one run the engine gives exactly the a:rPr
    /// children named in <paramref name="holds"/>, in that order (local names, space separated).
    /// </summary>
    private static string StyledDeck(string path, string holds)
    {
        string[] children = holds.Split(' ');
        Deck.Build(path, presentation =>
        {
            IAutoShape shape = Deck.AddSlide(presentation, "Only").Shapes!.AddAutoShape(ShapeType.Rectangle, 40, 40, 300, 60);
            shape.Name = "Styled";
            shape.AddTextFrame("Styled");
            IBasePortionFormat format = shape.TextFrame!.Paragraphs[0].Portions[0].PortionFormat!;
            foreach (string child in children)
            {
                Give(format, child);
            }
        });

        Assert.Equal(children, RunChildren(path));
        return path;
    }

    private static void Give(IBasePortionFormat format, string child)
    {
        switch (child)
        {
            case "ln":
                format.LineFormat!.FillFormat.FillType = FillType.Solid;
                format.LineFormat.FillFormat.SolidFillColor.Color = Color.FromArgb(255, 0, 0, 255);
                format.LineFormat.Width = 1;
                break;
            case "solidFill":
                format.FillFormat!.FillType = FillType.Solid;
                format.FillFormat.SolidFillColor.Color = Color.FromArgb(255, 255, 0, 0);
                break;
            case "effectLst":
                format.EffectFormat!.EnableOuterShadowEffect();
                break;
            case "uLn":
                format.FontUnderline = TextUnderlineType.Single;
                format.IsHardUnderlineLine = NullableBool.True;
                format.UnderlineLineFormat!.Width = 1;
                break;
            case "uFill":
                format.FontUnderline = TextUnderlineType.Single;
                format.IsHardUnderlineFill = NullableBool.True;
                format.UnderlineFillFormat!.FillType = FillType.Solid;
                format.UnderlineFillFormat.SolidFillColor.Color = Color.FromArgb(255, 0, 128, 0);
                break;
            case "latin":
                format.LatinFont = new FontData("Arial");
                break;
            case "ea":
                format.EastAsianFont = new FontData("SimSun");
                break;
            case "cs":
                format.ComplexScriptFont = new FontData("Arial");
                break;
            case "sym":
                format.SymbolFont = new FontData("Wingdings");
                break;
            default:
                throw new ArgumentException($"no builder for a:rPr child {child}");
        }
    }

    private static string StyledRun(string deck) => Deck.At(deck, 0, "Styled") + "/paragraph/1/run/1";

    /// <summary>An ops document with one <c>set</c> of <paramref name="at"/> for each props object of the array.</summary>
    private static string Ops(string at, string props) => new JsonObject
    {
        ["ops"] = new JsonArray([.. JsonNode.Parse(props)!.AsArray().Select(item => (JsonNode)new JsonObject { ["set"] = at, ["props"] = item!.DeepClone() })]),
    }.ToJsonString();

    private static string RefusalMessage(string deck, string output, string ops) =>
        (string)Slides.Refused(deck, output, ops, "FEATURE_UNSUPPORTED", 6)["message"]!;

    private static void AssertNamesInOrder(string message, string[] names)
    {
        int[] places = [.. names.Select(name => message.IndexOf(name, StringComparison.Ordinal))];
        Assert.True(places.All(place => place >= 0) && places.Zip(places.Skip(1)).All(pair => pair.First < pair.Second),
            $"the message does not name {string.Join(", ", names)} in that order: {message}");
    }

    private static void AssertReadBack(string file, string run, string props)
    {
        JsonObject read = Slides.Props(file, run);
        foreach ((string row, JsonNode? value) in JsonNode.Parse(props)!.AsArray().SelectMany(item => item!.AsObject()))
        {
            Assert.True(JsonNode.DeepEquals(value, read[row]), $"{row} reads {read[row]?.ToJsonString() ?? "nothing"}, set {value?.ToJsonString() ?? "null"}");
        }
    }

    /// <summary>The children of the a:rPr of the first run of the only shape on the first slide, by local name.</summary>
    private static string[] RunChildren(string file)
    {
        XElement shape = Deck.ReadPart(file, "ppt/slides/slide1.xml").Descendants(Deck.P + "sp").Single();
        XElement properties = shape.Descendants(Deck.A + "r").First().Element(Deck.A + "rPr")!;
        return [.. properties.Elements().Select(child => child.Name.LocalName)];
    }

    private static void AssertSchemaOrder(string[] children)
    {
        int[] places = [.. children.Select(name => Array.FindIndex(SchemaOrder, choice => choice.Contains(name)))];
        Assert.True(places.All(place => place >= 0) && places.Zip(places.Skip(1)).All(pair => pair.First < pair.Second),
            $"a:rPr children out of schema order or two of one choice: {string.Join(", ", children)}");
    }
}

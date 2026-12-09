using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

// Text has three layers: the text of a shape, a cell or the notes is all its paragraphs, one per
// line; a paragraph holds its format; a run holds the format of a stretch of text.
public class TextTests
{
    public static TheoryData<string> TextHolders => ["shape", "cell", "notes"];

    [Theory]
    [MemberData(nameof(TextHolders))]
    public void Setting_text_writes_one_paragraph_per_line_and_reads_them_back_joined(string holder)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string at = AddressOf(deck, holder);

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"set": "{{{at}}}", "props": {"text": "One\nTwo\nThree"}}]}""");

        Assert.Equal("One\nTwo\nThree", (string?)Slides.Now(result, 0)["text"]);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(["One", "Two", "Three"], FrameOf(saved, holder).Paragraphs.AsIEnumerable.Select(paragraph => paragraph.Text));
        Assert.Equal(["One", "Two", "Three"],
            Slides.Objects(Expect.Success(Slides.Run("slides", "read", output, "--at", at, "--kind", "paragraph")))
                .Select(paragraph => (string?)paragraph["props"]!["text"]));
    }

    [Fact]
    public void Setting_a_run_s_text_changes_that_run_only_and_the_shape_reads_the_new_text()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string title = Deck.At(deck, 0, "Title");

        Slides.Edit(deck, output, $$$"""{"ops": [{"set": "{{{title}}}/paragraph/2/run/1", "props": {"text": "there"}}]}""");

        using Presentation saved = Deck.Open(output);
        IParagraph second = FrameOf(saved, "shape").Paragraphs[1];
        Assert.Equal("there", Assert.Single(second.Portions.AsIEnumerable).Text);
        // The run keeps its format: only its text was named.
        Assert.Equal((NullableBool.True, 28f), (second.Portions[0].PortionFormat!.FontBold, second.Portions[0].PortionFormat!.FontHeight));
        Assert.Equal("Hello\nthere", (string?)Slides.Props(output, title)["text"]);
    }

    [Fact]
    public void A_run_s_format_lands_in_the_engine_s_portion_format()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string run = Deck.At(deck, 0, "Title") + "/paragraph/1/run/1";

        Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{run}}}", "props": {"fill.color": "#123456", "latinFont": "Georgia", "eastAsianFont": "SimSun", "fontHeight": 13.5,
                     "fontBold": false, "fontItalic": true, "fontUnderline": "Double"}}]}
            """);

        using Presentation saved = Deck.Open(output);
        IBasePortionFormat format = FrameOf(saved, "shape").Paragraphs[0].Portions[0].PortionFormat!;
        Assert.Equal(("Georgia", "SimSun", 13.5f), (format.LatinFont!.FontName, format.EastAsianFont!.FontName, format.FontHeight));
        Assert.Equal((NullableBool.False, NullableBool.True, TextUnderlineType.Double), (format.FontBold, format.FontItalic, format.FontUnderline));
        Assert.Equal(FillType.Solid, format.FillFormat!.FillType);
        Assert.Equal((0x12, 0x34, 0x56), (format.FillFormat.SolidFillColor.R, format.FillFormat.SolidFillColor.G, format.FillFormat.SolidFillColor.B));
    }

    [Theory]
    [InlineData("fontBold")]
    [InlineData("fontItalic")]
    public void A_three_state_row_reads_as_a_json_boolean_and_null_hands_it_back_to_inheritance(string row)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string set = workspace.PathOf("set.pptx");
        string inherited = workspace.PathOf("inherited.pptx");
        string run = Deck.At(deck, 0, "Title") + "/paragraph/1/run/1";
        Assert.False(Slides.Props(deck, run).ContainsKey(row));

        Slides.Edit(deck, set, $$$"""{"ops": [{"set": "{{{run}}}", "props": {"{{{row}}}": false}}]}""");
        JsonObject result = Slides.Edit(set, inherited, $$$"""{"ops": [{"set": "{{{run}}}", "props": {"{{{row}}}": null}}]}""");

        Assert.Equal(System.Text.Json.JsonValueKind.False, Slides.Props(set, run)[row]!.GetValueKind());
        Assert.Equal(NullableBool.False, StateOf(set, row));
        Assert.False(Slides.Now(result, 0).ContainsKey(row));
        Assert.False(Slides.Props(inherited, run).ContainsKey(row));
        Assert.Equal(NullableBool.NotDefined, StateOf(inherited, row));
    }

    // Setting text rewrites every paragraph and run below it, so a change to one of them earlier in the batch would be lost.
    [Theory]
    [InlineData("shape", "/paragraph/1/run/1", """{"fontItalic": true}""")]
    [InlineData("shape", "/paragraph/1", """{"alignment": "Right"}""")]
    [InlineData("cell", "/paragraph/1/run/1", """{"fontBold": true}""")]
    [InlineData("notes", "/paragraph/1/run/1", """{"fontHeight": 20}""")]
    public void A_text_change_after_a_change_below_it_is_refused_naming_the_earlier_change(string holder, string below, string props)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string at = AddressOf(deck, holder);

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"set": "{{{at}}}{{{below}}}", "props": {{{props}}}}, {"set": "{{{at}}}", "props": {"text": "New\nText"}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void A_run_changed_after_its_text_was_set_keeps_the_change()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string title = Deck.At(deck, 0, "Title");

        JsonObject result = Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{title}}}", "props": {"text": "New\nText"}},
                     {"set": "{{{title}}}/paragraph/2/run/1", "props": {"fontBold": true}}]}
            """);

        Assert.Equal($"{title}/paragraph/2/run/1", (string?)Slides.Op(result, 1)["at"]);
        using Presentation saved = Deck.Open(output);
        IParagraph[] paragraphs = [.. FrameOf(saved, "shape").Paragraphs.AsIEnumerable];
        Assert.Equal(["New", "Text"], paragraphs.Select(paragraph => paragraph.Text));
        Assert.Equal(NullableBool.True, paragraphs[1].Portions[0].PortionFormat!.FontBold);
    }

    [Fact]
    public void A_change_below_one_object_survives_a_text_change_of_another()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string title = Deck.At(deck, 0, "Title");

        JsonObject result = Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{title}}}/paragraph/1/run/1", "props": {"fontItalic": true}}, {"set": "{{{Deck.At(deck, 1, "Oval")}}}", "props": {"text": "New"}}]}
            """);

        Assert.True((bool)Slides.Now(result, 0)["fontItalic"]!);
        using Presentation saved = Deck.Open(output);
        Assert.Equal(NullableBool.True, FrameOf(saved, "shape").Paragraphs[0].Portions[0].PortionFormat!.FontItalic);
    }

    [Fact]
    public void A_paragraph_s_format_lands_in_the_engine_s_paragraph_format()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string paragraph = Deck.At(deck, 0, "Title") + "/paragraph/2";

        Slides.Edit(deck, output, $$$"""
            {"ops": [{"set": "{{{paragraph}}}", "props": {"alignment": "Justify", "depth": 1, "bullet.type": "Symbol", "bullet.char": "-",
                     "marginLeft": 20.5, "indent": 10, "spaceBefore": 3, "spaceAfter": 4}}]}
            """);

        using Presentation saved = Deck.Open(output);
        IParagraphFormat format = FrameOf(saved, "shape").Paragraphs[1].ParagraphFormat;
        Assert.Equal((TextAlignment.Justify, 1, BulletType.Symbol, "-"), (format.Alignment, format.Depth, format.Bullet.Type, format.Bullet.Char));
        Assert.Equal([20.5f, 10f, 3f, 4f], [format.MarginLeft, format.Indent, format.SpaceBefore, format.SpaceAfter]);
        Assert.Equal(TextAlignment.Center, FrameOf(saved, "shape").Paragraphs[0].ParagraphFormat.Alignment);
    }

    [Theory]
    [MemberData(nameof(TextHolders))]
    [Covers("add paragraph in shape")]
    [Covers("add paragraph in cell")]
    [Covers("add paragraph in notes")]
    public void Adding_a_paragraph_appends_one_with_one_run_of_that_text(string holder)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string at = AddressOf(deck, holder);
        string[] before;
        using (Presentation original = Deck.Open(deck))
        {
            before = [.. FrameOf(original, holder).Paragraphs.AsIEnumerable.Select(paragraph => paragraph.Text)];
        }

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"add": "paragraph", "in": "{{{at}}}", "args": {"text": "Appended"}}]}""");

        Assert.Equal($"{at}/paragraph/{before.Length + 1}", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal("Appended", (string?)Slides.Now(result, 0)["text"]);
        using Presentation saved = Deck.Open(output);
        IParagraph[] paragraphs = [.. FrameOf(saved, holder).Paragraphs.AsIEnumerable];
        Assert.Equal([.. before, "Appended"], paragraphs.Select(paragraph => paragraph.Text));
        Assert.Equal("Appended", Assert.Single(paragraphs[^1].Portions.AsIEnumerable).Text);
    }

    [Fact]
    [Covers("add notes in slide")]
    public void Adding_notes_gives_a_slide_empty_notes_and_a_slide_that_has_notes_keeps_them()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"add": "notes", "in": "slide/3"}, {"add": "notes", "in": "slide/1"}]}""");

        Assert.Equal(["slide/3/notes", "slide/1/notes"], Slides.Ats(result));
        using Presentation saved = Deck.Open(output);
        Assert.Equal("", saved.Slides[2].NotesSlideManager.NotesSlide!.NotesTextFrame.Text);
        Assert.Equal("Speaker note", saved.Slides[0].NotesSlideManager.NotesSlide!.NotesTextFrame.Text);
        Assert.Null(saved.Slides[1].NotesSlideManager.NotesSlide);
    }

    [Fact]
    [Covers("delete notes")]
    public void Deleting_notes_removes_that_slide_s_notes_only()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            foreach (string name in new[] { "One", "Two" })
            {
                Deck.AddSlide(presentation, name).NotesSlideManager.AddNotesSlide().NotesTextFrame.Text = "Notes of " + name;
            }
        });
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "slide/1/notes"}]}""");

        Assert.Equal("slide/1/notes", (string?)Slides.Op(result, 0)["at"]);
        using Presentation saved = Deck.Open(output);
        Assert.Null(saved.Slides[0].NotesSlideManager.NotesSlide);
        Assert.Equal("Notes of Two", saved.Slides[1].NotesSlideManager.NotesSlide!.NotesTextFrame.Text);
        Assert.Empty(Deck.DanglingRelationships(output));
    }

    // Rows that only some objects have: a picture has no text, only a picture has an image, a table
    // has no fill. Reading leaves them out; setting one is refused with the rows the object can set.
    [Fact]
    public void A_row_an_object_does_not_have_is_not_read_and_setting_it_is_refused_with_the_rows_it_can_set()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string logo = Deck.At(deck, 0, "Logo");
        string grid = Deck.At(deck, 1, "Grid");
        string link = Deck.At(deck, 0, "Link");
        JsonObject picture = Slides.Props(deck, logo);
        JsonObject table = Slides.Props(deck, grid);

        Assert.Equal((false, true), (picture.ContainsKey("text"), picture.ContainsKey("image")));
        Assert.Equal((false, false, false), (table.ContainsKey("image"), table.ContainsKey("shapeType"), table.ContainsKey("fill.fillType")));
        Assert.False(Slides.Props(deck, link).ContainsKey("text"));
        Assert.False(Slides.Props(deck, Deck.At(deck, 0, "Title")).ContainsKey("image"));

        foreach ((string at, string row, string[] has) in new (string, string, string[])[] { (logo, "text", SettableGeometry), (grid, "fill.color", [.. Common.Except(ReadOnly)]) })
        {
            JsonNode details = Slides.Refused(deck, output, $$$"""{"ops": [{"set": "{{{at}}}", "props": {"{{{row}}}": "#FF0000"}}]}""", "OPS_INVALID", 4)["details"]!;
            Assert.Equal((0, at, row), ((int)details["index"]!, (string?)details["at"], (string?)details["requested"]));
            Assert.Equal(has.Order(StringComparer.Ordinal), Expect.Strings(details["available"]).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void An_add_a_parent_cannot_take_is_refused_with_the_adds_it_takes_and_nothing_is_written()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string logo = Deck.At(deck, 0, "Logo");
        string title = Deck.At(deck, 0, "Title");

        JsonNode picture = Slides.Refused(deck, output, $$$"""{"ops": [{"set": "slide/1", "props": {"name": "Changed"}}, {"add": "paragraph", "in": "{{{logo}}}", "args": {"text": "x"}}]}""", "OPS_INVALID", 4)["details"]!;
        JsonNode rectangle = Slides.Refused(deck, output, $$$"""{"ops": [{"add": "row", "in": "{{{title}}}"}]}""", "OPS_INVALID", 4)["details"]!;

        Assert.Equal((1, logo, "paragraph"), ((int)picture["index"]!, (string?)picture["at"], (string?)picture["requested"]));
        Assert.Empty(Expect.Strings(picture["available"]));
        Assert.Equal((0, title, "row"), ((int)rectangle["index"]!, (string?)rectangle["at"], (string?)rectangle["requested"]));
        Assert.Equal(["paragraph"], Expect.Strings(rectangle["available"]));
    }

    /// <summary>The rows every shape has.</summary>
    public static readonly string[] Common = ["type", "name", "x", "y", "width", "height", "rotation", "hidden", "alternativeText"];

    /// <summary>The rows every shape with a geometry has: an auto shape, a connector, a picture.</summary>
    public static readonly string[] Geometry = [.. Common, "shapeType", "fill.fillType", "fill.color", "line.color", "line.width"];

    // Rows a shape has but cannot set; an object that refuses a row offers only those it can set.
    public static readonly string[] ReadOnly = ["type", "shapeType", "fill.fillType", "image"];

    public static readonly string[] SettableGeometry = [.. Geometry.Except(ReadOnly)];

    private static string AddressOf(string deck, string holder) => holder switch
    {
        "shape" => Deck.At(deck, 0, "Title"),
        "cell" => Deck.At(deck, 1, "Grid") + "/cell/2/2",
        _ => "slide/1/notes",
    };

    private static ITextFrame FrameOf(Presentation presentation, string holder) => holder switch
    {
        "shape" => ((IAutoShape)Deck.Named(presentation.Slides[0], "Title")).TextFrame!,
        "cell" => ((ITable)Deck.Named(presentation.Slides[1], "Grid")).Rows[1][1].TextFrame!,
        _ => presentation.Slides[0].NotesSlideManager.NotesSlide!.NotesTextFrame,
    };

    private static NullableBool StateOf(string file, string row)
    {
        using Presentation saved = Deck.Open(file);
        IBasePortionFormat format = FrameOf(saved, "shape").Paragraphs[0].Portions[0].PortionFormat!;
        return row == "fontBold" ? format.FontBold : format.FontItalic;
    }
}

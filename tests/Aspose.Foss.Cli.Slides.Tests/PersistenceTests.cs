using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// Every row the product declares settable has a case here, and every add, delete, move and action a
// test marked [Covers]: a declaration without either fails.
public class PersistenceTests
{
    // A new presentation has one empty slide; each case's address is the one its last add reports.
    private const string AddShape = """{"add": "shape", "in": "slide/1", "args": {"x": 10, "y": 20, "width": 200, "height": 100, "text": "Draft"}}""";
    private const string AddTable = """{"add": "table", "in": "slide/1", "args": {"x": 10, "y": 20, "columnWidths": [100, 120], "rowHeights": [30, 40]}}""";
    private const string AddNotes = """{"add": "notes", "in": "slide/1"}""";
    private const string AddAuthor = """{"add": "author", "in": "presentation", "args": {"name": "Ann", "initials": "A"}}""";
    private const string AddComment = """{"add": "comment", "in": "slide/1", "args": {"author": "author/1", "text": "Draft"}}""";
    private const string AddSection = """{"add": "section", "in": "presentation", "args": {"name": "Draft", "slide": "slide/1"}}""";

    // The first shape added to the new presentation's slide gets the engine's id 2.
    private const string Shape = "slide/1/shape/2";
    private const string Paragraph = Shape + "/paragraph/1";
    private const string Run = Paragraph + "/run/1";
    private const string Cell = "slide/1/shape/2/cell/1/1";

    private static readonly Persistence Table = new("slides", ".pptx", Slides.Run);

    private static readonly SetCase[] Cases =
    [
        new("presentation.title", "Quarterly review") { At = "presentation" },
        new("presentation.subject", "Results") { At = "presentation" },
        new("presentation.author", "Ann") { At = "presentation" },
        new("presentation.keywords", "sales; q3") { At = "presentation" },
        new("presentation.comments", "Draft for review") { At = "presentation" },
        new("presentation.category", "Reports") { At = "presentation" },
        new("presentation.company", "Example Ltd") { At = "presentation" },
        new("presentation.manager", "Bob") { At = "presentation" },
        new("slide.name", "Agenda") { At = "slide/1" },
        new("slide.hidden", true) { At = "slide/1" },
        new("shape.name", "Logo") { Prepare = [AddShape] },
        new("shape.x", 72.3) { Prepare = [AddShape] },
        new("shape.y", 144) { Prepare = [AddShape] },
        new("shape.width", 360) { Prepare = [AddShape] },
        new("shape.height", 54.5) { Prepare = [AddShape] },
        new("shape.rotation", 30) { Prepare = [AddShape] },
        new("shape.hidden", true) { Prepare = [AddShape] },
        new("shape.alternativeText", "A company logo") { Prepare = [AddShape] },
        new("shape.fill.color", "#3366CC") { Prepare = [AddShape], At = Shape },
        new("shape.line.color", "#00AA00") { Prepare = [AddShape], At = Shape },
        new("shape.line.width", 2.5) { Prepare = [AddShape], At = Shape },
        new("shape.text", "First line\nSecond line") { Prepare = [AddShape] },
        new("paragraph.alignment", "Right") { Prepare = [AddShape], At = Paragraph },
        new("paragraph.depth", 2) { Prepare = [AddShape], At = Paragraph },
        new("paragraph.bullet.type", "Symbol") { Prepare = [AddShape], At = Paragraph },
        new("paragraph.bullet.char", "*") { Prepare = [AddShape], At = Paragraph },
        new("paragraph.marginLeft", 18) { Prepare = [AddShape], At = Paragraph },
        new("paragraph.indent", 9) { Prepare = [AddShape], At = Paragraph },
        new("paragraph.spaceBefore", 6) { Prepare = [AddShape], At = Paragraph },
        new("paragraph.spaceAfter", 12) { Prepare = [AddShape], At = Paragraph },
        new("run.text", "Final") { Prepare = [AddShape], At = Run },
        new("run.latinFont", "Arial") { Prepare = [AddShape], At = Run },
        new("run.eastAsianFont", "MS Gothic") { Prepare = [AddShape], At = Run },
        new("run.fontHeight", 24) { Prepare = [AddShape], At = Run },
        new("run.fontBold", true) { Prepare = [AddShape], At = Run },
        new("run.fontItalic", false) { Prepare = [AddShape], At = Run },
        new("run.fontUnderline", "Single") { Prepare = [AddShape], At = Run },
        new("run.fill.color", "#FF0000") { Prepare = [AddShape], At = Run },
        new("row.height", 45) { Prepare = [AddTable], At = "slide/1/shape/2/row/1" },
        new("column.width", 150) { Prepare = [AddTable], At = "slide/1/shape/2/column/2" },
        new("cell.text", "North\nSouth") { Prepare = [AddTable], At = Cell },
        new("cell.fill.color", "#FFFF00") { Prepare = [AddTable], At = Cell },
        new("cell.border.left.color", "#112233") { Prepare = [AddTable], At = Cell },
        new("cell.border.left.width", 1.5) { Prepare = [AddTable], At = Cell },
        new("cell.border.top.color", "#445566") { Prepare = [AddTable], At = Cell },
        new("cell.border.top.width", 2) { Prepare = [AddTable], At = Cell },
        new("cell.border.right.color", "#778899") { Prepare = [AddTable], At = Cell },
        new("cell.border.right.width", 3) { Prepare = [AddTable], At = Cell },
        new("cell.border.bottom.color", "#AABBCC") { Prepare = [AddTable], At = Cell },
        new("cell.border.bottom.width", 4) { Prepare = [AddTable], At = Cell },
        new("notes.text", "Say hello\nThen the numbers") { Prepare = [AddNotes] },
        new("comment.text", "Looks good") { Prepare = [AddAuthor, AddComment] },
        new("section.name", "Opening") { Prepare = [AddSection] },
        new("author.name", "Ann Smith") { Prepare = [AddAuthor] },
        new("author.initials", "AS") { Prepare = [AddAuthor] },
    ];

    public static TheoryData<string> Settable => [.. Table.Settable];

    [Theory]
    [MemberData(nameof(Settable))]
    public void A_settable_row_lands_in_the_saved_file(string row)
    {
        SetCase item = Assert.Single(Cases, item => item.Row == row);
        if (row.Count(c => c == '.') == 1)
        {
            Table.Check(item);
        }
        else
        {
            CheckDotted(item);
        }
    }

    [Fact]
    public void Every_declaration_has_a_case_and_every_case_a_declaration() =>
        Table.AssertCovered(Cases, CoversAttribute.In(typeof(PersistenceTests).Assembly));

    /// <summary>
    /// What <see cref="Persistence.Check"/> does, for a row whose own name holds a dot (<c>fill.color</c>):
    /// the kit splits <c>kind.row</c> at every dot, so it cannot name these rows.
    /// </summary>
    private static void CheckDotted(SetCase item)
    {
        int dot = item.Row.IndexOf('.', StringComparison.Ordinal);
        string row = item.Row[(dot + 1)..];
        using var workspace = new Workspace();
        string prepared = workspace.PathOf("prepared.pptx");
        Slides.Success(Slides.Run("slides", "create", "--out", prepared, "--ops", $$$"""{"ops": [{{{string.Join(", ", item.Prepare)}}}]}"""));
        JsonNode? before = Slides.Props(prepared, item.At!)[row];
        string changed = workspace.PathOf("changed.pptx");

        JsonObject result = Slides.Edit(prepared, changed, new JsonObject
        {
            ["ops"] = new JsonArray(new JsonObject { ["set"] = item.At, ["props"] = new JsonObject { [row] = item.Value.DeepClone() } }),
        }.ToJsonString());

        JsonObject after = Slides.Props(changed, item.At!);
        Assert.True(JsonNode.DeepEquals(after[row], item.Value), $"{item.Row}: set {item.Value.ToJsonString()}, the saved file reads {after[row]?.ToJsonString()}");
        Assert.False(JsonNode.DeepEquals(before, item.Value), $"{item.Row} already read {before?.ToJsonString()} before the set");
        Assert.True(JsonNode.DeepEquals(Slides.Now(result, 0), after), $"{item.Row}: the read-back gives {Slides.Now(result, 0).ToJsonString()}, the saved file {after.ToJsonString()}");
    }
}

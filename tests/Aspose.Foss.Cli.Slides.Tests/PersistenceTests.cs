using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// Every row the product declares settable has a case here, and every add, delete, move and action a
// test marked [Covers]: a declaration without either fails.
public class PersistenceTests
{
    // A new presentation has one empty slide; the shape's address is the one its add reports.
    private const string AddShape = """{"add": "shape", "in": "slide/1", "args": {"x": 10, "y": 20, "width": 200, "height": 100, "text": "Draft"}}""";

    private static readonly Persistence Table = new("slides", ".pptx", Slides.Run);

    private static readonly SetCase[] Cases =
    [
        new("slide.name", "Agenda") { At = "slide/1" },
        new("slide.hidden", true) { At = "slide/1" },
        new("shape.name", "Logo") { Prepare = [AddShape] },
        new("shape.x", 72.5) { Prepare = [AddShape] },
        new("shape.y", 144) { Prepare = [AddShape] },
        new("shape.width", 360) { Prepare = [AddShape] },
        new("shape.height", 54) { Prepare = [AddShape] },
        new("shape.text", "First line\nSecond line") { Prepare = [AddShape] },
    ];

    public static TheoryData<string> Settable => [.. Table.Settable];

    [Theory]
    [MemberData(nameof(Settable))]
    public void A_settable_row_lands_in_the_saved_file(string row) =>
        Table.Check(Assert.Single(Cases, item => item.Row == row));

    [Fact]
    public void Every_declaration_has_a_case_and_every_case_a_declaration() =>
        Table.AssertCovered(Cases, CoversAttribute.In(typeof(PersistenceTests).Assembly));
}

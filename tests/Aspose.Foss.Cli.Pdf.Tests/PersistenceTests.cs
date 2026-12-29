using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// Every row the product declares settable has a case here, and every add, delete, move and action a
// test marked [Covers]: a declaration without either fails.
public class PersistenceTests
{
    internal static readonly Persistence Table = new("pdf", ".pdf", Cli.Run);

    internal static readonly SetCase[] Cases =
    [
        new("document.title", "Quarterly report") { At = "document" },
        new("document.author", "Bo Chen") { At = "document" },
        new("document.subject", "Budget") { At = "document" },
        new("document.keywords", "plan, cost") { At = "document" },
        new("document.creator", "Ledger 2") { At = "document" },
        new("page.rotation", "on90") { Start = path => Engine.Make(path, "Alpha"), At = "page/1" },
        new("annotation.contents", "Changed note") { Start = Engine.Rich, At = "page/1/annotation/1" },
        new("annotation.author", "Second reviewer") { Start = Engine.Rich, At = "page/1/annotation/1" },
        new("field.value", "Bo Chen") { Start = Engine.Rich, At = "field/name" },
        new("field.readOnly", true) { Start = Engine.Rich, At = "field/name" },
        new("field.checked", true) { Start = Engine.Rich, At = "field/agree" },
        new("bookmark.title", "Renamed chapter") { Start = Engine.Rich, At = "bookmark/2" },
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

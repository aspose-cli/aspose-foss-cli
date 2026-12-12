using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A CellValue rule compares the cell's value: the engine writes one whose operator is None as a cellIs rule
// without an operator, which Excel cannot open. So a workbook holding such a rule is not written.
public sealed class CellValueRuleTests : IDisposable
{
    private const string Format = "sheet/Sheet1/conditionalFormatting/B2:B9";

    private readonly Workspace workspace = new();
    private readonly string book;

    public CellValueRuleTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("added without an operator", 1)]
    [InlineData("added after another rule without an operator", 2)]
    public void A_CellValue_rule_without_a_comparison_is_refused_naming_the_rule_and_nothing_is_written(string rule, int ordinal)
    {
        string[] ops = rule switch
        {
            "added without an operator" => [AddFormat("""{"area": "B2:B9", "type": "CellValue", "formula1": "5"}""")],
            _ => [
                AddFormat("""{"area": "B2:B9", "type": "Expression", "formula1": "B2>5"}"""),
                $$$"""{"add": "rule", "in": "{{{Format}}}", "args": {"type": "CellValue", "formula1": "5"}}"""],
        };

        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, ops);

        Assert.Equal($"{Format}/rule/{ordinal}", (string?)error["details"]!["at"]);
    }

    // None is no comparison, so it is not offered: a set of it is refused as any value outside the members.
    [Fact]
    public void None_is_not_offered_as_the_comparison_of_a_rule()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            AddFormat("""{"area": "B2:B9", "type": "CellValue", "operator": "GreaterThan", "formula1": "5"}"""),
            $$$"""{"set": "{{{Format}}}/rule/1", "props": {"operator": "None"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void A_CellValue_rule_with_a_comparison_is_written_and_reads_back()
    {
        JsonArray ops = Cli.Create(book, AddFormat("""{"area": "B2:B9", "type": "CellValue", "operator": "GreaterThan", "formula1": "5"}"""));

        Assert.Equal(Format, (string?)ops[0]!["at"]);
        JsonNode props = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", $"{Format}/rule/1")))!["props"]!;
        Assert.Equal(("CellValue", "GreaterThan", "5"), ((string?)props["type"], (string?)props["operator"], (string?)props["formula1"]));
        using var workbook = new Workbook(book);
        FormatCondition saved = workbook.Worksheets[0].ConditionalFormattings[0][0];
        Assert.Equal((FormatConditionType.CellValue, OperatorType.GreaterThan, "5"), (saved.Type, saved.Operator, saved.Formula1));
    }

    private static string AddFormat(string args) => """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": """ + args + "}";
}

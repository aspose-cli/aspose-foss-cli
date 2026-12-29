using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Xml.Linq;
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

    [Theory]
    [InlineData("""{"area": "B2:B9", "type": "CellValue", "operator": "Equal"}""")]
    [InlineData("""{"area": "B2:B9", "type": "Expression"}""")]
    [InlineData("""{"area": "B2:B9", "type": "ContainsText"}""")]
    [InlineData("""{"area": "B2:B9", "type": "CellValue", "operator": "Between", "formula1": "1"}""")]
    [InlineData("""{"area": "B2:B9", "type": "CellValue", "operator": "NotBetween", "formula1": "1"}""")]
    public void A_rule_missing_a_required_formula_is_FEATURE_UNSUPPORTED_at_the_rule_and_writes_nothing(string args)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, AddFormat(args));

        Assert.Equal($"{Format}/rule/1", (string?)error["details"]!["at"]);
    }

    [Theory]
    [InlineData("ColorScale")]
    [InlineData("DataBar")]
    [InlineData("IconSet")]
    public void Style_rows_are_omitted_on_read_and_refused_on_set_for_non_dxf_rules(string type)
    {
        string add = AddFormat($$"""{"area": "B2:B9", "type": "{{type}}"}""");
        string ruleAt = $"{Format}/rule/1";
        string prepared = workspace.PathOf($"{type}.xlsx");
        Cli.Create(prepared, add);

        JsonObject props = Assert.Single(Cli.Objects(Cli.Success("cells", "read", prepared, "--at", ruleAt)))!["props"]!.AsObject();
        Assert.DoesNotContain(props, pair => pair.Key.StartsWith("style.", StringComparison.Ordinal));

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, add,
            $$$"""{"set": "{{{ruleAt}}}", "props": {"style.pattern": "Solid"}}""");

        Assert.Equal((1, "style.pattern"), ((int)error["details"]!["index"]!, (string?)error["details"]!["requested"]));
    }

    [Theory]
    [InlineData("ColorScale", "minColor")]
    [InlineData("ColorScale", "midColor")]
    [InlineData("ColorScale", "maxColor")]
    [InlineData("DataBar", "barColor")]
    public void Color_scale_and_data_bar_colors_refuse_null_at_the_op_index(string type, string row)
    {
        string ruleAt = $"{Format}/rule/1";
        string[] ops = type == "ColorScale" && row == "midColor"
            ? [AddFormat("""{"area": "B2:B9", "type": "ColorScale"}"""),
                $$$"""{"set": "{{{ruleAt}}}", "props": {"colorScaleCount": 3}}""",
                $$$"""{"set": "{{{ruleAt}}}", "props": {"midColor": null}}"""]
            : [AddFormat($$"""{"area": "B2:B9", "type": "{{type}}"}"""),
                $$$"""{"set": "{{{ruleAt}}}", "props": {"{{{row}}}": null}}"""];

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, ops);

        Assert.Equal(ops.Length - 1, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Color_scale_count_outside_2_to_3_is_OPS_INVALID_and_writes_nothing(int count)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            AddFormat("""{"area": "B2:B9", "type": "ColorScale"}"""),
            $$$"""{"set": "{{{Format}}}/rule/1", "props": {"colorScaleCount": {{{count}}}}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Color_scale_count_schema_publishes_bounds_2_to_3()
    {
        JsonObject opsSchema = Cli.Success("schema", "cells/ops");
        JsonObject rule = opsSchema["kinds"]!.AsArray()
            .Select(kind => kind!.AsObject())
            .Single(kind => (string?)kind["name"] == "rule");
        JsonObject value = rule["rows"]!.AsArray()
            .Select(row => row!.AsObject())
            .Single(row => (string?)row["name"] == "colorScaleCount")["value"]!.AsObject();

        Assert.Equal("integer", (string?)value["type"]);
        Assert.Equal(2, (int)value["minimum"]!);
        Assert.Equal(3, (int)value["maximum"]!);
    }

    public static TheoryData<string[]> ContainsTextLeadingEqualsOps => new()
    {
        { [AddFormat("""{"area": "B2:B9", "type": "ContainsText", "formula1": "=TOTAL"}""")] },
        { [AddFormat("""{"area": "B2:B9", "type": "ContainsText", "formula1": "TOTAL"}"""),
            $$$"""{"add": "rule", "in": "{{{Format}}}", "args": {"type": "ContainsText", "formula1": "=TOTAL"}}"""] },
        { [AddFormat("""{"area": "B2:B9", "type": "ContainsText", "formula1": "TOTAL"}"""),
            $$$"""{"set": "{{{Format}}}/rule/1", "props": {"formula1": "=TOTAL"}}"""] },
    };

    [Theory]
    [MemberData(nameof(ContainsTextLeadingEqualsOps))]
    public void ContainsText_rule_with_leading_equals_formula1_is_FEATURE_UNSUPPORTED_and_writes_nothing(string[] ops)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, ops);

        Assert.Equal(ops.Length - 1, (int)error["details"]!["index"]!);
    }

    public static TheoryData<string[]> FormulaRuleLeadingEqualsOps => new()
    {
        { [AddFormat("""{"area": "B2:B9", "type": "Expression", "formula1": "=B2>5"}""")] },
        { [AddFormat("""{"area": "B2:B9", "type": "Expression", "formula1": "B2>5"}"""),
            $$$"""{"set": "{{{Format}}}/rule/1", "props": {"formula1": "=B2>5"}}"""] },
        { [AddFormat("""{"area": "B2:B9", "type": "CellValue", "operator": "GreaterThan", "formula1": "=5"}""")] },
        { [AddFormat("""{"area": "B2:B9", "type": "CellValue", "operator": "GreaterThan", "formula1": "5"}"""),
            $$$"""{"set": "{{{Format}}}/rule/1", "props": {"formula1": "=5"}}"""] },
    };

    [Theory]
    [MemberData(nameof(FormulaRuleLeadingEqualsOps))]
    public void Formula_rules_with_leading_equals_formula1_are_OPS_INVALID_and_write_nothing(string[] ops)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, ops);

        Assert.Equal(ops.Length - 1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Excel_authored_containsText_rule_with_leading_equals_reads_back_and_satisfies_ops_schema()
    {
        Cli.Create(book, AddFormat("""{"area": "B2:B9", "type": "ContainsText", "formula1": "TOTAL"}"""));
        RewriteContainsTextRule(book, "=TOTAL", """NOT(ISERROR(SEARCH("=TOTAL",B2)))""");
        SavedPackage.AssertWellFormed(book);

        JsonObject result = Cli.Success("cells", "read", book, "--at", $"{Format}/rule/1");

        JsonObject props = Assert.Single(Cli.Objects(result))!["props"]!.AsObject();
        Assert.Equal("=TOTAL", (string?)props["formula1"]);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", result);
    }

    private static void RewriteContainsTextRule(string path, string text, string formula)
    {
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using ZipArchive package = ZipFile.Open(path, ZipArchiveMode.Update);
        ZipArchiveEntry entry = package.GetEntry("xl/worksheets/sheet1.xml")!;
        XDocument document;
        using (Stream read = entry.Open())
        {
            document = XDocument.Load(read);
        }

        XElement rule = Assert.Single(document.Descendants(main + "cfRule"),
            element => (string?)element.Attribute("type") == "containsText");
        rule.SetAttributeValue("operator", "containsText");
        rule.SetAttributeValue("text", text);
        XElement? formulaElement = rule.Element(main + "formula");
        if (formulaElement is null)
        {
            rule.Add(new XElement(main + "formula", formula));
        }
        else
        {
            formulaElement.Value = formula;
        }

        entry.Delete();
        ZipArchiveEntry updated = package.CreateEntry("xl/worksheets/sheet1.xml");
        using Stream write = updated.Open();
        document.Save(write);
    }

    private static string AddFormat(string args) => """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": """ + args + "}";
}

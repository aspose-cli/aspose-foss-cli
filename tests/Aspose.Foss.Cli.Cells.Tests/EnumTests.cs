using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A declaration is the capability member by member: every member of an enumeration that a settable row
// or an add's argument offers in schema cells/ops is set or added, and the saved file holds that member.
public sealed class EnumTests : IDisposable
{
    private static readonly Lazy<JsonObject> Ops = new(() => Cli.Success("schema", "cells/ops"));
    private static readonly Persistence Table = new("cells", ".xlsx", Cli.Run);

    private readonly Workspace workspace = new();
    private readonly string book;

    public EnumTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    private static string[] Members(JsonNode declared) => declared["value"]?["enum"] is JsonArray members ? Expect.Strings(members) : [];

    /// <summary>Every settable enumeration row with each of its members, as <c>kind.row</c> and member.</summary>
    public static TheoryData<string, string> RowMembers => [.. Table.SettableEnumMembers];

    /// <summary>Every enumeration argument of an add with each of its members, as <c>add.arg</c> and member.</summary>
    public static TheoryData<string, string> ArgumentMembers => [.. Table.AddEnumMembers];

    // Rules that require a comparison or formula1 are saved only with them.
    private static string Comparison(string type) => type switch
    {
        "CellValue" => """, "operator": "GreaterThan", "formula1": "1" """,
        "Expression" or "ContainsText" or "NotContainsText" or "BeginsWith" or "EndsWith" => """, "formula1": "1" """,
        _ => "",
    };

    [Theory]
    [MemberData(nameof(RowMembers))]
    public void Every_member_a_settable_row_offers_is_held_by_the_saved_file(string row, string member)
    {
        // The case of the persistence table brings the object to where the row means something.
        SetCase item = Assert.Single(PersistenceTests.Cases, item => item.Row == row);
        string name = row[(row.IndexOf('.') + 1)..];
        string at = item.At ?? (string)Cli.Create(workspace.PathOf("prepared.xlsx"), item.Prepare)[^1]!["at"]!;

        JsonArray ops = Cli.Create(book, [.. item.Prepare, new JsonObject { ["set"] = at, ["props"] = new JsonObject { [name] = member } }.ToJsonString()]);

        string saved = (string)ops[^1]!["at"]!;
        Assert.Equal(member, (string?)Cli.Objects(Cli.Success("cells", "read", book, "--at", saved))[0]!["props"]![name]);
    }

    [Theory]
    [MemberData(nameof(ArgumentMembers))]
    public void Every_member_an_add_argument_offers_is_held_by_the_saved_file(string argument, string member)
    {
        const string Format = """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "1"}}""";
        string[] ops = argument switch
        {
            "conditionalFormatting.type" => [Add("conditionalFormatting", $$"""{"area": "B2:B9", "type": "{{member}}"{{Comparison(member)}} }""")],
            "conditionalFormatting.operator" => [Add("conditionalFormatting", $$"""{"area": "B2:B9", "type": "CellValue", "operator": "{{member}}", "formula1": "1", "formula2": "2"}""")],
            "rule.type" => [Format, Add("rule", $$"""{"type": "{{member}}"{{Comparison(member)}} }""", "sheet/Sheet1/conditionalFormatting/B2:B9")],
            "rule.operator" => [Format, Add("rule", $$"""{"type": "CellValue", "operator": "{{member}}", "formula1": "1", "formula2": "2"}""", "sheet/Sheet1/conditionalFormatting/B2:B9")],
            "shape.type" => [Add("shape", $$"""{"type": "{{member}}", "area": "B2:C3"}""")],
            "chart.type" => [
                """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[1], [2], [3]]}}""",
                Add("chart", $$"""{"type": "{{member}}", "data": "Sheet1!$A$1:$A$3", "area": "D2:H10"}""")],
            _ => throw new InvalidOperationException($"no case for the argument {argument}"),
        };

        Cli.Create(book, ops);

        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Worksheet sheet = workbook.Worksheets[0];
        FormatConditionCollection? format = sheet.ConditionalFormattings.Count > 0 ? sheet.ConditionalFormattings[0] : null;
        string held = argument switch
        {
            "conditionalFormatting.type" or "rule.type" => format![format.Count - 1].Type.ToString(),
            "conditionalFormatting.operator" or "rule.operator" => format![format.Count - 1].Operator.ToString(),
            "shape.type" => sheet.Shapes[0].AutoShapeType.ToString(),
            _ => sheet.Charts[0].ChartType.ToString(),
        };
        Assert.Equal(member, held);
    }

    private static string Add(string add, string args, string parent = "sheet/Sheet1") =>
        $$"""{"add": "{{add}}", "in": "{{parent}}", "args": """ + args + "}";

    // Members the engine cannot hold are left out of the declaration and refused as malformed values.
    [Theory]
    [InlineData("""{"add": "chart", "in": "sheet/Sheet1", "args": {"type": "Waterfall", "data": "Sheet1!$A$1:$A$3", "area": "D2:H10"}}""")]
    [InlineData("""{"add": "shape", "in": "sheet/Sheet1", "args": {"type": "TextBox", "area": "B2:C3"}}""")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1/style", "props": {"font.underline": "Wave"}}""")]
    [InlineData("""{"add": "table", "in": "sheet/Sheet1", "args": {"area": "D1:E5", "hasHeaders": true}, "props": {"tableStyleType": "Custom"}}""")]
    public void A_member_the_declaration_leaves_out_is_refused(string op)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, op);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void No_action_declares_an_untested_enumeration_argument()
    {
        Assert.Empty(Table.ActionEnumMembers);
    }

    // Large enumerations truncate both details.available and error.message at 50 members.
    [Fact]
    public void A_large_enumeration_refusal_caps_the_message_at_fifty_members()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book,
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "D1:E5", "hasHeaders": false}, "props": {"tableStyleType": "Bogus"}}""");

        string[] listed = Expect.Strings(error["details"]!["available"]);
        string message = (string)error["message"]!;
        Assert.Equal(50, listed.Length);
        Assert.Contains("and 11 more", message, StringComparison.Ordinal);
        Assert.Contains(listed[^1], message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_read_only_chart_type_still_declares_every_type_the_engine_reads()
    {
        JsonNode row = Ops.Value["kinds"]!.AsArray().Single(kind => (string?)kind!["name"] == "chart")!["rows"]!.AsArray().Single(row => (string?)row!["name"] == "chartType")!;

        Assert.Equal(Enum.GetNames<ChartType>().Order(StringComparer.Ordinal), Members(row).Order(StringComparer.Ordinal));
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class SchemaTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    private static JsonObject Ops() => Cli.Success("schema", "cells/ops");

    private static IEnumerable<JsonNode> Kinds() => Ops()["kinds"]!.AsArray().Select(kind => kind!);

    [Fact]
    public void The_ops_document_declares_the_workbook_root_first()
    {
        Assert.Equal("workbook", (string?)Ops()["root"]);
        Assert.Equal("workbook", (string?)Kinds().First()["name"]);
    }

    [Fact]
    public void No_kind_can_be_deleted_or_moved()
    {
        Assert.All(Kinds(), kind => Assert.True(kind["delete"] is null && kind["move"] is null, kind["name"]!.ToJsonString()));
    }

    [Fact]
    public void Cell_is_not_listed_while_root_reachable_kinds_remain_listed()
    {
        JsonObject KindOf(string name) => Kinds()
            .Select(entry => entry.AsObject())
            .Single(entry => (string?)entry["name"] == name);

        Assert.False(KindOf("cell").ContainsKey("listed"));
        Assert.True((bool?)KindOf("workbook")["listed"]);
        Assert.True((bool?)KindOf("sheet")["listed"]);
        Assert.True((bool?)KindOf("table")["listed"]);
    }

    [Fact]
    public void Create_publishes_output_options_and_written_xlsx_format()
    {
        JsonObject create = Cli.Success("schema", "cells/create");

        Assert.Equal("file", (string?)create["output"]);
        Assert.Equal(
            [("--out", "text", true), ("--overwrite", "flag", false)],
            create["outputOptions"]!.AsArray().Select(entry =>
            {
                JsonObject option = entry!.AsObject();
                return ((string)option["option"]!, (string)option["kind"]!, option.ContainsKey("required") && (bool)option["required"]!);
            }));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "xlsx", "extensions": [".xlsx"]}]"""), create["writes"]), create.ToJsonString());
        string[] parameterOptions = [.. create["parameters"]!.AsArray().Select(parameter => (string)parameter!["option"]!)];
        Assert.DoesNotContain("--out", parameterOptions);
        Assert.DoesNotContain("--overwrite", parameterOptions);
        Assert.DoesNotContain("--out-dir", parameterOptions);
    }

    private static readonly (string Command, string Limit)[] CommandCases =
    [
        ("read", "1"),
        ("read", "500"),
        ("search", "1"),
        ("search", "500"),
        ("create", ""),
        ("convert", ""),
    ];

    public static TheoryData<string, string> ResultCases => [.. CommandCases];

    [Fact]
    public void Every_declared_command_is_covered_by_result_schema_tests()
    {
        PublishedSchema.AssertAllCommandsCovered(Cli.Run, "cells", CommandCases.Select(static item => item.Command));
    }

    [Theory]
    [MemberData(nameof(ResultCases))]
    public void A_successful_result_satisfies_the_schema_its_command_publishes(string command, string limit)
    {
        string book = RichBook.Write(workspace.PathOf("rich.xlsx"));
        string[] args = command switch
        {
            "read" => ["cells", "read", book, "--limit", limit],
            "search" => ["cells", "search", book, "--pattern", "e", "--limit", limit],
            "create" => ["cells", "create", "--ops", Cli.OpsDocument(
                """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[1]]}}""",
                """{"do": "apply_style", "args": {"range": "sheet/Sheet1/range/A1:A1", "style": {"wrapText": true}}}""",
                """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "x"}}"""), "--out", workspace.PathOf("new.xlsx")],
            _ => ["cells", "convert", book, "--to", "pdf", "--out", workspace.PathOf("rich.pdf")],
        };

        JsonObject result = Cli.Success(args);

        Assert.Equal(limit == "1", result.ContainsKey("next"));
        PublishedSchema.AssertResultSatisfies(Cli.Run, "cells/" + command, result);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", result);
    }

    [Theory]
    [InlineData("cell/B2")]
    [InlineData("cell/B2/style")]
    [InlineData("row/2")]
    [InlineData("column/B")]
    [InlineData("pageSetup")]
    [InlineData("protection")]
    public void Every_unlisted_kind_reads_props_that_satisfy_the_ops_schema(string target)
    {
        string book = RichBook.Write(workspace.PathOf("rich.xlsx"));

        JsonObject result = Cli.Success("cells", "read", book, "--at", $"sheet/{RichBook.Sheet}/{target}");

        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "cells", result);
    }
}

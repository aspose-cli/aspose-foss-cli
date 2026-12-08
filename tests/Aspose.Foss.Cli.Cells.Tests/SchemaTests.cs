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

    [Theory]
    [InlineData("read", "1")]
    [InlineData("read", "500")]
    [InlineData("search", "1")]
    [InlineData("search", "500")]
    [InlineData("create", "")]
    [InlineData("convert", "")]
    public void A_successful_result_has_only_the_properties_of_its_schema_and_every_required_one(string command, string limit)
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
        JsonObject schema = Cli.Success("schema", "cells/" + command)["result"]!.AsObject();

        Assert.Equal(limit == "1", result.ContainsKey("next"));
        string[] properties = [.. schema["properties"]!.AsObject().Select(property => property.Key)];
        Assert.All(result.Select(pair => pair.Key), key => Assert.Contains(key, properties));
        string[] required = schema["required"] is JsonArray names ? Cli.Strings(names) : [];
        Assert.All(required, name => Assert.True(result.ContainsKey(name), $"{name} is required; {result.ToJsonString()}"));
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ResultSchemaTests
{
    [Theory]
    [InlineData("read", "last window")]
    [InlineData("read", "window with next")]
    [InlineData("search", "last window")]
    [InlineData("search", "window with next")]
    [InlineData("edit", "")]
    [InlineData("render", "")]
    [InlineData("merge", "")]
    public void A_successful_result_has_only_the_properties_of_its_schema_and_every_required_one(string command, string window)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Item one", "Item two", "Item three");
        string limit = window == "window with next" ? "1" : "500";
        string[] args = command switch
        {
            "read" => ["pdf", "read", file, "--limit", limit],
            "search" => ["pdf", "search", file, "--pattern", "Item", "--limit", limit],
            "render" => ["pdf", "render", file, "--to", "png", "--out-dir", workspace.PathOf("pages")],
            "merge" => ["pdf", "merge", file, file, "--out", workspace.PathOf("out.pdf")],
            _ => ["pdf", "edit", file, "--ops", """{"ops": [{"set": "document", "props": {"title": "T"}}]}""", "--out", workspace.PathOf("out.pdf")],
        };

        JsonObject result = Cli.Success(Cli.Run(args));
        JsonObject schema = Cli.Success(Cli.Run("schema", "pdf/" + command))["result"]!.AsObject();

        Assert.Equal(window == "window with next", result.ContainsKey("next"));
        string[] properties = [.. schema["properties"]!.AsObject().Select(property => property.Key)];
        Assert.All(result.Select(pair => pair.Key), key => Assert.Contains(key, properties));
        string[] required = schema["required"] is JsonArray names ? Cli.Strings(names) : [];
        Assert.All(required, name => Assert.True(result.ContainsKey(name), $"{name} is required; {result.ToJsonString()}"));
    }
}

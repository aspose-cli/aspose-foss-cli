using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Host.Tests;

public class SchemaTests
{
    [Fact]
    public void The_listing_shows_each_product_with_its_engine_commands_and_documents()
    {
        JsonObject listing = Expect.Success(Toy.Run("schema"));

        Assert.False(string.IsNullOrEmpty((string?)listing["version"]));
        Assert.Equal(1, (int)listing["contract"]!);
        JsonNode product = Assert.Single(listing["products"]!.AsArray())!;
        Assert.Equal("toy", (string?)product["id"]);
        Assert.Equal(Toy.Product.Description, (string?)product["description"]);
        Assert.Equal("Toy.Engine", (string?)product["engine"]);
        Assert.Equal("9.8.7", (string?)product["engineVersion"]);
        Assert.Equal(
            Toy.Commands.Select(command => (command.Name, command.Description)).Order(),
            product["commands"]!.AsArray().Select(command => ((string)command!["name"]!, (string)command["description"]!)).Order());
        Assert.Equal(
            Toy.Commands.Select(command => "toy/" + command.Name).Append("toy/guide").Order(StringComparer.Ordinal),
            Expect.Strings(product["documents"]));
    }

    [Fact]
    public void A_commands_document_describes_each_parameter_as_declared()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/bind"));

        Assert.Equal("Shows every parameter as the host bound it.", (string?)document["description"]);
        JsonNode count = Parameter(document, "count");
        Assert.Equal("A whole number from 1 to 10.", (string?)count["help"]);
        Assert.Equal(1, (double)count["min"]!);
        Assert.Equal(10, (double)count["max"]!);
        Assert.Equal(["red", "green"], Expect.Strings(Parameter(document, "color")["choices"]));
        Assert.True((bool)Parameter(document, "tag")["repeatable"]!);
        Assert.Equal(3, (int)Parameter(document, "level")["default"]!);
    }

    [Fact]
    public void A_commands_document_marks_positional_and_required_parameters_and_file_set_formats()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/convert"));

        JsonNode file = Parameter(document, "file");
        Assert.True((bool)file["positional"]!);
        Assert.True((bool)file["required"]!);
        JsonNode expected = JsonNode.Parse("""
            [{"id": "txt", "extensions": [".txt"]}, {"id": "pages", "extensions": [".page"], "fileSet": true}]
            """)!;
        Assert.True(JsonNode.DeepEquals(expected, Parameter(document, "to")["formats"]), document.ToJsonString());
    }

    [Fact]
    public void A_commands_document_omits_positional_required_and_repeatable_when_false()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/bind"));

        JsonObject text = Parameter(document, "text").AsObject();
        Assert.False(text.ContainsKey("positional"));
        Assert.False(text.ContainsKey("required"));
        Assert.False(text.ContainsKey("repeatable"));
    }

    [Fact]
    public void A_commands_document_lists_only_the_parameters_the_command_declares()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/write"));

        Assert.Equal(["text"], document["parameters"]!.AsArray().Select(parameter => (string)parameter!["name"]!));
    }

    [Theory]
    [InlineData("bind", "text", "text")]
    [InlineData("bind", "count", "integer")]
    [InlineData("bind", "ratio", "number")]
    [InlineData("bind", "loud", "flag")]
    [InlineData("bind", "color", "choice")]
    [InlineData("bind", "to", "format")]
    [InlineData("bind", "password", "secret")]
    [InlineData("bind", "spec", "json")]
    [InlineData("take", "file", "inputFile")]
    public void A_commands_document_names_each_kind_in_camel_case(string command, string name, string kind)
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/" + command));

        Assert.Equal(kind, (string?)Parameter(document, name)["kind"]);
    }

    [Theory]
    [InlineData("bind", "count", "--count")]
    [InlineData("bind", "password", "--password-env")]
    [InlineData("take", "file", "<file>")]
    public void A_commands_document_shows_how_each_parameter_is_written(string command, string name, string option)
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/" + command));

        Assert.Equal(option, (string?)Parameter(document, name)["option"]);
    }

    [Theory]
    [InlineData("bind", "none")]
    [InlineData("write", "file")]
    [InlineData("render", "directory")]
    public void A_commands_document_states_what_it_writes(string command, string output)
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/" + command));

        Assert.Equal(output, (string?)document["output"]);
    }

    [Fact]
    public void A_commands_document_holds_the_schema_of_its_result_as_the_result_is_written()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/shape"));

        Assert.Equal(["displayName", "inner", "missing", "pageCount"], document["result"]!["properties"]!.AsObject().Select(property => property.Key).Order());
    }

    [Fact]
    public void A_published_document_is_shown_as_the_command_publishes_it()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/guide"));

        Assert.True(JsonNode.DeepEquals(Toy.Guide(), document), document.ToJsonString());
    }

    [Fact]
    public void An_unknown_id_is_OPTION_INVALID_naming_every_id()
    {
        JsonObject error = Expect.Failure(Toy.Run("schema", "toy/nope"), "OPTION_INVALID", 2);

        string[] available = Expect.Strings(error["details"]!["available"]);
        Assert.Contains("toy/bind", available);
        Assert.Contains("toy/guide", available);
    }

    private static JsonNode Parameter(JsonObject document, string name) =>
        document["parameters"]!.AsArray().Single(parameter => (string?)parameter!["name"] == name)!;
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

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
    [InlineData("convert", "fileOrDirectory")]
    public void A_commands_document_states_what_it_writes(string command, string output)
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/" + command));

        Assert.Equal(output, (string?)document["output"]);
    }

    [Fact]
    public void A_commands_document_omits_output_options_when_it_writes_nothing()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/bind"));

        Assert.False(document.ContainsKey("outputOptions"));
    }

    [Theory]
    [InlineData("write", "--out:text:true,--overwrite:flag:false")]
    [InlineData("render", "--out-dir:text:true")]
    [InlineData("convert", "--out:text:false,--overwrite:flag:false,--out-dir:text:false")]
    public void A_commands_document_describes_its_output_options_separately_from_parameters(string command, string expected)
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/" + command));

        (string Option, string Kind, bool Required)[] expectedOptions = [.. expected.Split(',').Select(entry =>
        {
            string[] parts = entry.Split(':');
            return (parts[0], parts[1], bool.Parse(parts[2]));
        })];
        JsonObject[] actualOptions = [.. document["outputOptions"]!.AsArray().Select(entry => entry!.AsObject())];
        Assert.Equal(expectedOptions.Length, actualOptions.Length);
        for (int i = 0; i < expectedOptions.Length; i++)
        {
            Assert.Equal(expectedOptions[i].Option, (string?)actualOptions[i]["option"]);
            Assert.Equal(expectedOptions[i].Kind, (string?)actualOptions[i]["kind"]);
            Assert.Equal(expectedOptions[i].Required, actualOptions[i].ContainsKey("required"));
            if (expectedOptions[i].Required)
            {
                Assert.True((bool)actualOptions[i]["required"]!);
            }
        }

        string[] parameterOptions = [.. document["parameters"]!.AsArray().Select(parameter => (string)parameter!["option"]!)];
        Assert.DoesNotContain("--out", parameterOptions);
        Assert.DoesNotContain("--overwrite", parameterOptions);
        Assert.DoesNotContain("--out-dir", parameterOptions);
    }

    [Fact]
    public void A_commands_document_declares_writes_only_when_the_command_declares_written_formats()
    {
        JsonObject pack = Expect.Success(Toy.Run("schema", "toy/pack"));
        JsonNode expected = JsonNode.Parse("""[{"id": "csv", "extensions": [".csv"]}]""")!;
        Assert.True(JsonNode.DeepEquals(expected, pack["writes"]), pack.ToJsonString());

        Assert.False(Expect.Success(Toy.Run("schema", "toy/bind")).ContainsKey("writes"));
        Assert.False(Expect.Success(Toy.Run("schema", "toy/write")).ContainsKey("writes"));
        Assert.False(Expect.Success(Toy.Run("schema", "toy/convert")).ContainsKey("writes"));
    }

    [Fact]
    public void A_commands_document_holds_the_schema_of_its_result_as_the_result_is_written()
    {
        JsonObject document = Expect.Success(Toy.Run("schema", "toy/shape"));

        Assert.Equal(
            ["displayName", "inner", "missing", "pageCount", "warnings"],
            document["result"]!["properties"]!.AsObject().Select(property => property.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_nullable_result_property_is_not_required()
    {
        JsonNode result = Expect.Success(Toy.Run("schema", "toy/shape"))["result"]!;

        Assert.DoesNotContain("missing", Required(result));
    }

    [Fact]
    public void No_result_schema_accepts_null_at_any_depth()
    {
        Assert.All(Toy.Commands, command =>
            AssertRefusesNull(Expect.Success(Toy.Run("schema", "toy/" + command.Name))["result"]!, command.Name));
    }

    [Fact]
    public void A_nullable_property_of_any_json_lists_every_type_but_null()
    {
        JsonNode result = Expect.Success(Toy.Run("schema", "toy/bind"))["result"]!;

        Assert.Equal(
            ["array", "boolean", "number", "object", "string"],
            Types(Assert.IsType<JsonObject>(result["properties"]!["spec"])).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("bind", false, false, null)]
    [InlineData("write", true, false, "output")]
    [InlineData("render", false, true, "outputs")]
    [InlineData("convert", true, true, null)]
    public void A_result_schema_declares_what_the_host_adds(string command, bool output, bool outputs, string? required)
    {
        JsonNode result = Expect.Success(Toy.Run("schema", "toy/" + command))["result"]!;
        JsonObject properties = result["properties"]!.AsObject();

        Assert.Equal(output, properties.ContainsKey("output"));
        Assert.Equal(outputs, properties.ContainsKey("outputs"));
        Assert.True(properties.ContainsKey("warnings"));
        string[] hostRequired = [.. Required(result).Intersect(["output", "outputs", "warnings"])];
        Assert.Equal(required is null ? [] : [required], hostRequired);
    }

    [Fact]
    public void A_result_schema_gives_the_shape_of_output_outputs_and_warnings()
    {
        JsonNode properties = Expect.Success(Toy.Run("schema", "toy/convert"))["result"]!["properties"]!;

        AssertFields(properties["output"]!, ("path", "string"), ("sizeBytes", "integer"));
        Assert.Contains("array", Types(properties["outputs"]!));
        AssertFields(properties["outputs"]!["items"]!, ("path", "string"), ("sizeBytes", "integer"));
        Assert.Contains("array", Types(properties["warnings"]!));
        AssertFields(properties["warnings"]!["items"]!, ("code", "string"), ("message", "string"));
    }

    // Whole result lines: nullable properties absent and present, each output kind, and a warning.
    [Theory]
    [InlineData("shape")]
    [InlineData("shape --missing")]
    [InlineData("bind")]
    [InlineData("bind --count")]
    [InlineData("culture")]
    [InlineData("warn")]
    [InlineData("write")]
    [InlineData("render")]
    [InlineData("convert --to txt")]
    [InlineData("convert --to pages")]
    public void A_successful_result_satisfies_its_own_schema(string run)
    {
        using var workspace = new Workspace();
        string input = workspace.Write("in.txt", "x");
        string[] args = run switch
        {
            "shape --missing" => ["toy", "shape", "--missing", "here"],
            "bind --count" => ["toy", "bind", "--count", "2"],
            "write" => ["toy", "write", "--out", workspace.PathOf("out.txt")],
            "render" => ["toy", "render", "--out-dir", workspace.PathOf("pages")],
            "convert --to txt" => ["toy", "convert", input, "--to", "txt", "--out", workspace.PathOf("out.txt")],
            "convert --to pages" => ["toy", "convert", input, "--to", "pages", "--out-dir", workspace.PathOf("pages")],
            _ => ["toy", run],
        };

        PublishedSchema.AssertResultSatisfies(Toy.Run, "toy/" + args[1], Expect.Success(Toy.Run(args)));
    }

    // A schema that states no type, such as true, accepts null as much as one that lists it.
    private static void AssertRefusesNull(JsonNode schema, string at)
    {
        Assert.True(schema is JsonObject stated && stated.ContainsKey("type") && !Types(stated).Contains("null"), $"{at} accepts null: {schema.ToJsonString()}");
        foreach ((string name, JsonNode? property) in schema["properties"]?.AsObject() ?? [])
        {
            AssertRefusesNull(property!, $"{at}/{name}");
        }

        if (schema["items"] is JsonNode items)
        {
            AssertRefusesNull(items, at + "/items");
        }
    }

    private static string[] Required(JsonNode schema) => schema["required"] is JsonArray required ? Expect.Strings(required) : [];

    private static string[] Types(JsonNode schema) =>
        schema["type"] is JsonArray types ? Expect.Strings(types) : [(string)schema["type"]!];

    private static void AssertFields(JsonNode schema, params (string Name, string Type)[] fields)
    {
        Assert.Contains("object", Types(schema));
        Assert.All(fields, field =>
        {
            string[] types = Types(schema["properties"]![field.Name]!);
            Assert.Contains(field.Type, types);
            Assert.DoesNotContain("null", types);
        });
    }

    [Fact]
    public void A_published_document_is_shown_as_the_product_publishes_it()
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

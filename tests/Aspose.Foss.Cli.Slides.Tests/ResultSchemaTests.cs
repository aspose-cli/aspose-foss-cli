using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// Every success satisfies the result schema its command publishes.
public class ResultSchemaTests
{
    public static TheoryData<string> Commands => ["read", "search", "create", "edit", "extract", "convert"];

    [Theory]
    [MemberData(nameof(Commands))]
    public void A_result_satisfies_the_schema_its_command_publishes(string command)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string[] args = command switch
        {
            "read" => ["slides", "read", deck, "--limit", "5"],
            "search" => ["slides", "search", deck, "--pattern", "r", "--limit", "2"],
            "create" => ["slides", "create", "--out", output, "--ops", """{"ops": [{"add": "shape", "in": "slide/1", "args": {"x": 1, "y": 2, "width": 3, "height": 4, "text": "x"}}]}"""],
            "edit" => ["slides", "edit", deck, "--out", output, "--ops", $$$"""
                {"ops": [{"set": "presentation", "props": {"title": "T"}}, {"delete": "slide/3"},
                         {"do": "merge_cells", "args": {"from": "{{{Deck.At(deck, 1, "Grid")}}}/cell/2/1", "to": "{{{Deck.At(deck, 1, "Grid")}}}/cell/3/1"}}]}
                """],
            "extract" => ["slides", "extract", deck, "--what", "images", "--out-dir", workspace.PathOf("images")],
            _ => ["slides", "convert", deck, "--to", "potx", "--out", workspace.PathOf("out.potx")],
        };
        JsonNode schema = Slides.Success(Slides.Run("schema", "slides/" + command))["result"]!;

        JsonObject result = Slides.Success(Slides.Run(args));

        Assert.Empty(Violations(schema, result, "$"));
    }

    /// <summary>Checks the keywords the published schemas use: type, properties, required, items, enum and pattern.</summary>
    internal static IEnumerable<string> Violations(JsonNode schema, JsonNode? value, string path)
    {
        string[] types = schema["type"] switch
        {
            JsonArray list => [.. list.Select(type => (string)type!)],
            JsonNode one => [(string)one!],
            null => [],
        };
        if (types.Length > 0 && !types.Any(type => Is(type, value)))
        {
            yield return $"{path}: {value?.ToJsonString() ?? "null"} is not {string.Join(" or ", types)}";
            yield break;
        }

        if (schema["enum"] is JsonArray choices && !choices.Any(choice => JsonNode.DeepEquals(choice, value)))
        {
            yield return $"{path}: {value?.ToJsonString()} is not one of {choices.ToJsonString()}";
        }

        if (schema["pattern"] is JsonNode pattern && value is JsonValue text && text.GetValueKind() == JsonValueKind.String
            && !Regex.IsMatch((string)text!, (string)pattern!))
        {
            yield return $"{path}: {text.ToJsonString()} does not match {pattern}";
        }

        if (value is JsonObject item)
        {
            foreach (string required in schema["required"]?.AsArray().Select(name => (string)name!) ?? [])
            {
                if (!item.ContainsKey(required))
                {
                    yield return $"{path}: {required} is missing";
                }
            }

            foreach ((string name, JsonNode? property) in schema["properties"]?.AsObject() ?? [])
            {
                if (item.TryGetPropertyValue(name, out JsonNode? child))
                {
                    foreach (string violation in Violations(property!, child, $"{path}.{name}"))
                    {
                        yield return violation;
                    }
                }
            }
        }

        if (value is JsonArray array && schema["items"] is JsonNode items)
        {
            for (int i = 0; i < array.Count; i++)
            {
                foreach (string violation in Violations(items, array[i], $"{path}[{i}]"))
                {
                    yield return violation;
                }
            }
        }
    }

    private static bool Is(string type, JsonNode? value) => (type, value?.GetValueKind()) switch
    {
        ("object", JsonValueKind.Object) or ("array", JsonValueKind.Array) or ("string", JsonValueKind.String) => true,
        ("boolean", JsonValueKind.True or JsonValueKind.False) or ("number", JsonValueKind.Number) => true,
        ("integer", JsonValueKind.Number) => double.IsInteger((double)value!),
        ("null", null or JsonValueKind.Null) => true,
        _ => false,
    };
}

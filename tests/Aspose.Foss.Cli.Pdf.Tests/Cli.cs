using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

// The host swaps the process's default proxies and fixes its culture, and the tests set
// environment variables for passwords. So the tests of this assembly run one at a time, each
// variable is a test's own and removed in a dispose, and each listener is on its own port.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Pdf.Tests;

internal static class Cli
{
    public static CliRun Run(params string[] args) => InProcessCli.Run([PdfProduct.Definition], args);

    public static JsonObject Success(CliRun run)
    {
        Assert.True(run.ExitCode == 0, $"expected success; {run}");
        return run.Result;
    }

    public static JsonObject Failure(CliRun run, string code, int exitCode)
    {
        Assert.True(run.ExitCode == exitCode && (string?)run.Error["code"] == code, $"expected {code} with exit code {exitCode}; {run}");
        return run.Error;
    }

    public static string[] Strings(JsonNode? array) => [.. array!.AsArray().Select(item => (string)item!)];

    public static JsonObject[] Objects(JsonNode? array) => [.. array!.AsArray().Select(item => item!.AsObject())];

    public static string[] Names(JsonNode? array) => [.. array!.AsArray().Select(item => (string)item!["name"]!)];

    /// <summary>A path written as a JSON string, for an ops document.</summary>
    public static string Json(string text) => JsonSerializer.Serialize(text);

    /// <summary>
    /// Fails unless the value satisfies the schema, in the part of JSON Schema the CLI publishes: type,
    /// properties (no others where they are listed), required, items and enum.
    /// </summary>
    public static void AssertSatisfies(JsonNode? value, JsonNode schema, string where = "$")
    {
        string[] types = schema["type"] switch
        {
            JsonArray list => Strings(list),
            JsonNode one => [(string)one!],
            null => [],
        };
        string actual = TypeOf(value);
        Assert.True(
            types.Length == 0 || types.Contains(actual) || (actual == "integer" && types.Contains("number")),
            $"{where} is {actual}, the schema wants {string.Join(" or ", types)}: {value?.ToJsonString()}");
        if (schema["enum"] is JsonArray choices)
        {
            Assert.True(choices.Any(choice => JsonNode.DeepEquals(choice, value)), $"{where} is {value?.ToJsonString()}, not one of {choices.ToJsonString()}");
        }

        if (value is JsonObject item)
        {
            JsonObject? properties = schema["properties"] as JsonObject;
            foreach (string name in schema["required"] is JsonArray required ? Strings(required) : [])
            {
                Assert.True(item.ContainsKey(name), $"{where}.{name} is required: {item.ToJsonString()}");
            }

            foreach ((string name, JsonNode? property) in item)
            {
                Assert.True(properties is null || properties.ContainsKey(name), $"{where}.{name} is not in the schema");
                if (properties?[name] is JsonNode inner)
                {
                    AssertSatisfies(property, inner, $"{where}.{name}");
                }
            }
        }

        if (value is JsonArray array && schema["items"] is JsonNode itemSchema)
        {
            for (int index = 0; index < array.Count; index++)
            {
                AssertSatisfies(array[index], itemSchema, $"{where}[{index}]");
            }
        }
    }

    /// <summary>Asks the command's published schema and checks the result against it.</summary>
    public static void AssertSatisfiesItsSchema(JsonObject result, string command) =>
        AssertSatisfies(result, Success(Run("schema", "pdf/" + command))["result"]!, command);

    private static string TypeOf(JsonNode? value) => value?.GetValueKind() switch
    {
        null or JsonValueKind.Null => "null",
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        JsonValueKind.String => "string",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => value.GetValue<JsonElement>().TryGetInt64(out _) ? "integer" : "number",
    };

    /// <summary>The entries the host's stage directories would leave behind in a directory.</summary>
    public static string[] Stages(string directory) => Directory.GetFileSystemEntries(directory, ".aspose-foss-*");
}

/// <summary>An environment variable of a test's own, holding a password, removed on dispose.</summary>
internal sealed class PasswordVariable : IDisposable
{
    public PasswordVariable(string value)
    {
        Value = value;
        Environment.SetEnvironmentVariable(Name, value);
    }

    public string Name { get; } = "ASPOSE_FOSS_PDF_TEST_" + Guid.NewGuid().ToString("N");

    public string Value { get; }

    public void Dispose() => Environment.SetEnvironmentVariable(Name, null);
}

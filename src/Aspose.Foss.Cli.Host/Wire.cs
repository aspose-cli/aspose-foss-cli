using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>What the caller reads: the result line, the error line and the exit code.</summary>
internal static class Wire
{
    /// <summary>For results and for the JSON Schema of results alike, so the schema describes what is written.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static JsonObject Serialize(object value, Type type)
    {
        JsonObject node = JsonSerializer.SerializeToNode(value, type, Options)!.AsObject();
        // The ignore condition skips null properties but not null entries of a dictionary or a JSON value a result carries.
        RemoveNulls(node);
        return node;
    }

    public static JsonNode? ToNode<T>(T value) => JsonSerializer.SerializeToNode(value, Options);

    public static void WriteLine(TextWriter writer, JsonNode node) => writer.WriteLine(node.ToJsonString(Options));

    public static int Fail(CliError failure, TextWriter error)
    {
        var body = new JsonObject { ["code"] = failure.Code.ToString(), ["message"] = failure.Message };
        if (failure.Details is not null)
        {
            body["details"] = failure.Details.DeepClone();
        }

        WriteLine(error, new JsonObject { ["error"] = body });
        return ExitCode(failure.Code);
    }

    private static int ExitCode(ErrorCode code) => code switch
    {
        ErrorCode.INTERNAL_ERROR => 1,
        ErrorCode.USAGE_ERROR or ErrorCode.OPTION_INVALID => 2,
        ErrorCode.FILE_NOT_FOUND or ErrorCode.FILE_ACCESS_DENIED or ErrorCode.FILE_CORRUPT or ErrorCode.FILE_TOO_LARGE
            or ErrorCode.PASSWORD_REQUIRED or ErrorCode.PASSWORD_INVALID => 3,
        ErrorCode.OPS_INVALID or ErrorCode.ADDRESS_NOT_FOUND or ErrorCode.ADDRESS_AMBIGUOUS or ErrorCode.PAGE_NOT_FOUND => 4,
        ErrorCode.OUTPUT_EXISTS or ErrorCode.OUTPUT_UNWRITABLE => 5,
        ErrorCode.FORMAT_UNSUPPORTED or ErrorCode.FEATURE_UNSUPPORTED or ErrorCode.ENGINE_ERROR => 6,
    };

    private static void RemoveNulls(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (string name in obj.Where(member => member.Value is null).Select(member => member.Key).ToList())
                {
                    obj.Remove(name);
                }

                foreach (KeyValuePair<string, JsonNode?> member in obj)
                {
                    RemoveNulls(member.Value);
                }

                break;
            case JsonArray array:
                foreach (JsonNode? item in array)
                {
                    RemoveNulls(item);
                }

                break;
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            // A caller reads a document's own text, Chinese included, straight from the line; the
            // output is never embedded in HTML, so only what JSON itself requires is escaped.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        options.MakeReadOnly();
        return options;
    }
}

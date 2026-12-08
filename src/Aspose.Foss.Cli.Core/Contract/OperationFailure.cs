using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>
/// What an engine threw while one operation of a batch ran, with which operation it was. The host
/// turns the cause into an error as it does any engine exception, and names the operation in it.
/// </summary>
public sealed class OperationFailure(int index, Exception cause) : Exception(cause.Message, cause)
{
    /// <summary>The position of the operation, from 0.</summary>
    public int Index { get; } = index;

    /// <summary>The same error, told which operation raised it: neither a product's handler nor an engine can know.</summary>
    public static CliError Name(CliError error, int index)
    {
        var details = new JsonObject { ["index"] = index };
        foreach ((string name, JsonNode? value) in error.Details ?? [])
        {
            details[name] = value?.DeepClone();
        }

        return new CliError(error.Code, $"ops[{index}]: {error.Message}", details);
    }
}

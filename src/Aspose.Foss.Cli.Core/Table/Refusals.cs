using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>The one shape of every error the table raises, so each carries its facts under the same names.</summary>
internal static class Refusals
{
    /// <param name="index">The operation's position, when an operation raised it.</param>
    /// <param name="at">The address it is about.</param>
    /// <param name="requested">A name or key that is not there.</param>
    /// <param name="available">What is there instead; null where the table cannot list it.</param>
    public static CliError Error(
        ErrorCode code, string message, int? index = null, string? at = null, string? requested = null, IEnumerable<string>? available = null)
    {
        var details = new JsonObject();
        if (index is not null)
        {
            details["index"] = index;
        }

        if (at is not null)
        {
            details["at"] = at;
        }

        Undeclared.Describe(details, requested, available);

        return new CliError(code, index is null ? message : $"ops[{index}]: {message}", details);
    }

    /// <summary>An error a product's handler raised, told which operation it was: the handler cannot know.</summary>
    public static CliError OfOperation(CliError raised, int index)
    {
        var details = new JsonObject { ["index"] = index };
        foreach ((string name, JsonNode? value) in raised.Details ?? [])
        {
            details[name] = value?.DeepClone();
        }

        return new CliError(raised.Code, $"ops[{index}]: {raised.Message}", details);
    }
}

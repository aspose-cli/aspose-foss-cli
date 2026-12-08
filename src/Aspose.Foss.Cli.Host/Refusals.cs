using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>The two shapes of error the host builds itself.</summary>
internal static class Refusals
{
    /// <summary>Something undeclared was asked for: the caller learns what was requested and what exists.</summary>
    public static CliError Undeclared(ErrorCode code, string message, string requested, IEnumerable<string> available)
    {
        string[] names = [.. available];
        return new CliError(code, $"{message} Available: {string.Join(", ", names)}.", new JsonObject
        {
            ["requested"] = requested,
            ["available"] = new JsonArray([.. names.Select(name => (JsonNode)name)]),
        });
    }

    /// <summary>The file system said no: the system's own words go in <c>details.os</c>.</summary>
    public static CliError FileSystem(ErrorCode code, string message, string path, Exception cause) =>
        new(code, message, new JsonObject { ["path"] = path, ["os"] = cause.Message });

    public static CliError Invalid(string message, string requested) =>
        new(ErrorCode.OPTION_INVALID, message, new JsonObject { ["requested"] = requested });
}

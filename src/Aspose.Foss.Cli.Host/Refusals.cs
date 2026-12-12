using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>The two shapes of error the host builds itself.</summary>
internal static class Refusals
{
    /// <summary>Something undeclared was asked for: the caller learns what was requested and what exists.</summary>
    /// <param name="requested">Null when the caller named nothing where a name is needed.</param>
    public static CliError Undeclared(ErrorCode code, string message, string? requested, IEnumerable<string> available)
    {
        string[] names = [.. available];
        var details = new JsonObject();
        Core.Undeclared.Describe(details, requested, names);
        string listed = names.Length == 0 ? "none" : string.Join(", ", names.Take(Core.Undeclared.Listed));
        string more = names.Length > Core.Undeclared.Listed ? $" and {names.Length - Core.Undeclared.Listed} more" : "";
        return new CliError(code, $"{message} Available: {listed}{more}.", details);
    }

    /// <summary>The file system said no: the system's own words go in <c>details.os</c>.</summary>
    public static CliError FileSystem(ErrorCode code, string message, string path, Exception cause) =>
        FileSystem(code, message, path, cause.Message);

    /// <param name="os">The system's words, rewritten where they name a path the caller never gave.</param>
    public static CliError FileSystem(ErrorCode code, string message, string path, string os) =>
        new(code, message, new JsonObject { ["path"] = path, ["os"] = os });

    public static CliError Invalid(string message, string requested) =>
        new(ErrorCode.OPTION_INVALID, message, new JsonObject { ["requested"] = requested });
}

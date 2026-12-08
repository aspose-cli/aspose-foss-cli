using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>An error the caller is told about: a stable code, a message and the facts behind it.</summary>
/// <param name="details">
/// What a caller can act on. A refusal of something undeclared carries <c>requested</c> and
/// <c>available</c>; an error of one operation in a batch carries <c>index</c> and <c>at</c>.
/// </param>
public sealed class CliError(ErrorCode code, string message, JsonObject? details = null) : Exception(message)
{
    public ErrorCode Code { get; } = code;

    public JsonObject? Details { get; } = details;
}

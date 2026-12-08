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

        if (requested is not null)
        {
            details["requested"] = requested;
        }

        if (available is not null)
        {
            List(details, available);
        }

        return new CliError(code, index is null ? message : $"ops[{index}]: {message}", details);
    }

    /// <summary>The most names one refusal lists: a range of cells can have thousands of keys.</summary>
    public const int Listed = 50;

    /// <summary>Lists the first names and counts the rest; a name past the list is never looked at.</summary>
    private static void List(JsonObject details, IEnumerable<string> available)
    {
        var names = new JsonArray();
        int count = 0;
        foreach (string name in available)
        {
            if (count++ < Listed)
            {
                names.Add(name);
            }
        }

        details["available"] = names;
        if (count > Listed)
        {
            details["availableCount"] = count;
        }
    }
}

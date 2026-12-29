using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>What a refusal of something undeclared tells the caller, under the same names in every error.</summary>
public static class Undeclared
{
    /// <summary>The most names one refusal lists: a range of cells can have thousands of keys.</summary>
    public const int Listed = 50;

    /// <summary>
    /// Writes <c>requested</c> and <c>available</c>. Past <see cref="Listed"/> names the rest are only
    /// counted, into <c>availableCount</c>, and never looked at.
    /// </summary>
    public static void Describe(JsonObject details, string? requested, IEnumerable<string>? available)
    {
        if (requested is not null)
        {
            details["requested"] = requested;
        }

        if (available is null)
        {
            return;
        }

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

    /// <summary>Formats up to <see cref="Listed"/> available names for an error message, counting any remainder.</summary>
    public static string FormatAvailable(IEnumerable<string> available)
    {
        var names = new List<string>(Listed);
        int count = 0;
        foreach (string name in available)
        {
            if (count++ < Listed)
            {
                names.Add(name);
            }
        }

        if (count == 0)
        {
            return "none";
        }

        string listed = string.Join(", ", names);
        return count > Listed ? $"{listed} and {count - Listed} more" : listed;
    }
}

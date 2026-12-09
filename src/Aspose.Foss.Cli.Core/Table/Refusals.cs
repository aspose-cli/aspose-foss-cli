using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>The one shape of every error the table raises, so each carries its facts under the same names.</summary>
internal static class Refusals
{
    /// <param name="at">The address it is about.</param>
    /// <param name="requested">A name or key that is not there.</param>
    /// <param name="available">What is there instead; null where the table cannot list it.</param>
    public static CliError Error(ErrorCode code, string message, string? at = null, string? requested = null, IEnumerable<string>? available = null)
    {
        var details = new JsonObject();
        if (at is not null)
        {
            details["at"] = at;
        }

        Undeclared.Describe(details, requested, available);
        return new CliError(code, message, details.Count == 0 ? null : details);
    }

    /// <summary>Runs one step of an operation; whatever it throws is told which operation that was, unless it already names one.</summary>
    public static R InOperation<R>(int index, Func<R> step)
    {
        try
        {
            return step();
        }
        catch (CliError raised) when (raised.Details?["index"] is null)
        {
            throw OperationFailure.Name(raised, index);
        }
        catch (Exception thrown) when (thrown is not (CliError or OperationFailure))
        {
            throw new OperationFailure(index, thrown);
        }
    }
}

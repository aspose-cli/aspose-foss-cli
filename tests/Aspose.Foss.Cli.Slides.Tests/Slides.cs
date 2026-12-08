using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

// The host swaps the process's default proxies and fixes its culture on every call, so the tests
// of this assembly run one at a time, as the host's own tests do.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Slides.Tests;

/// <summary>The CLI over the Slides product only, and what a caller expects of a run.</summary>
internal static class Slides
{
    public static CliRun Run(params string[] args) => InProcessCli.Run([SlidesProduct.Definition], args);

    /// <summary>Runs <c>slides edit</c> on a file with an inline ops document and returns the result.</summary>
    public static JsonObject Edit(string file, string output, string ops) =>
        Success(Run("slides", "edit", file, "--ops", ops, "--out", output));

    /// <summary>Runs <c>slides edit</c>, expects this error and that nothing was written.</summary>
    public static JsonObject Refused(string file, string output, string ops, string code, int exitCode)
    {
        JsonObject error = Failure(Run("slides", "edit", file, "--ops", ops, "--out", output), code, exitCode);
        Assert.False(File.Exists(output), $"{output} was written");
        return error;
    }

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

    public static JsonObject[] Objects(JsonObject result) => [.. result["objects"]!.AsArray().Select(item => item!.AsObject())];

    public static string[] Addresses(JsonObject result) => [.. Objects(result).Select(item => (string)item["at"]!)];

    /// <summary>Every object of the file, window after window, by address.</summary>
    public static Dictionary<string, JsonObject> ReadAll(string file)
    {
        var all = new Dictionary<string, JsonObject>();
        string[] window = ["slides", "read", file, "--limit", "500"];
        while (true)
        {
            JsonObject result = Success(Run(window));
            foreach (JsonObject item in Objects(result))
            {
                all.Add((string)item["at"]!, item);
            }

            if (result["next"] is not JsonNode next)
            {
                return all;
            }

            window = ["slides", "read", file, "--limit", "500", "--from", (string)next!];
        }
    }

    /// <summary>The rows of the object at this address.</summary>
    public static JsonObject Props(string file, string at) =>
        Objects(Success(Run("slides", "read", file, "--at", at)))[0]["props"]!.AsObject();

    /// <summary>The read-back entry of the operation at this index.</summary>
    public static JsonObject Op(JsonObject result, int index) => result["ops"]!.AsArray()[index]!.AsObject();

    /// <summary>The <c>at</c> of every operation, in order.</summary>
    public static IEnumerable<string> Ats(JsonObject result) => result["ops"]!.AsArray().Select(op => (string)op!["at"]!);

    /// <summary>The <c>now</c> of the operation at this index.</summary>
    public static JsonObject Now(JsonObject result, int index) => Op(result, index)["now"]!.AsObject();
}

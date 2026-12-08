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

    /// <summary>The read-back entry of the operation at this index.</summary>
    public static JsonObject Op(JsonObject result, int index) => result["ops"]!.AsArray()[index]!.AsObject();
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

// The host swaps the process's default proxies and fixes its culture, and some tests set the
// current directory, an environment variable or the culture before a call. So the tests of this
// assembly run one at a time, every test that changes process state restores it in a finally,
// and every listener is a test's own, on its own port, so no test counts another's connections.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Host.Tests;

internal static class Expect
{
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

    /// <summary>The entries the host's stage directories would leave behind in a directory.</summary>
    public static string[] Stages(string directory) => Directory.GetFileSystemEntries(directory, ".aspose-foss-*");
}

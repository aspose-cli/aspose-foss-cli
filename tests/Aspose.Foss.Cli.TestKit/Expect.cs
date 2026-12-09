using System.Text.Json.Nodes;
using Xunit;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>What a caller expects of a run, and the readings of its JSON that every test makes.</summary>
public static class Expect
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

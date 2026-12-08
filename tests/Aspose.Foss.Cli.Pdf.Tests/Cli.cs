using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

// The host swaps the process's default proxies and fixes its culture, and the tests set
// environment variables for passwords. So the tests of this assembly run one at a time, each
// variable is a test's own and removed in a dispose, and each listener is on its own port.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Pdf.Tests;

internal static class Cli
{
    public static CliRun Run(params string[] args) => InProcessCli.Run([PdfProduct.Definition], args);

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

    public static JsonObject[] Objects(JsonNode? array) => [.. array!.AsArray().Select(item => item!.AsObject())];

    public static string[] Names(JsonNode? array) => [.. array!.AsArray().Select(item => (string)item!["name"]!)];

    /// <summary>A path written as a JSON string, for an ops document.</summary>
    public static string Json(string text) => JsonSerializer.Serialize(text);

    /// <summary>The entries the host's stage directories would leave behind in a directory.</summary>
    public static string[] Stages(string directory) => Directory.GetFileSystemEntries(directory, ".aspose-foss-*");
}

/// <summary>An environment variable of a test's own, holding a password, removed on dispose.</summary>
internal sealed class PasswordVariable : IDisposable
{
    public PasswordVariable(string value)
    {
        Value = value;
        Environment.SetEnvironmentVariable(Name, value);
    }

    public string Name { get; } = "ASPOSE_FOSS_PDF_TEST_" + Guid.NewGuid().ToString("N");

    public string Value { get; }

    public void Dispose() => Environment.SetEnvironmentVariable(Name, null);
}

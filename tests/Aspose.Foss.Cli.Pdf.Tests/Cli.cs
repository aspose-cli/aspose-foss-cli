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

    /// <summary>Runs <c>pdf edit</c> on a file with an inline ops document and returns the result.</summary>
    public static JsonObject Edit(string input, string output, string ops) =>
        Expect.Success(Run("pdf", "edit", input, "--ops", ops, "--out", output));

    public static JsonObject[] Objects(JsonNode? array) => [.. array!.AsArray().Select(item => item!.AsObject())];

    public static string[] Names(JsonNode? array) => [.. array!.AsArray().Select(item => (string)item!["name"]!)];

    /// <summary>A path written as a JSON string, for an ops document.</summary>
    public static string Json(string text) => JsonSerializer.Serialize(text);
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

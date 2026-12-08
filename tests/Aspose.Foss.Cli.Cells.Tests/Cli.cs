using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>Runs the CLI over the Cells product alone and reads what a caller sees.</summary>
internal static class Cli
{
    public static CliRun Run(params string[] args) => InProcessCli.Run([CellsProduct.Definition], args);

    public static JsonObject Success(params string[] args)
    {
        CliRun run = Run(args);
        Assert.True(run.ExitCode == 0, $"expected success; {run}");
        return run.Result;
    }

    public static JsonObject Failure(string code, int exitCode, params string[] args)
    {
        CliRun run = Run(args);
        Assert.True(run.ExitCode == exitCode && (string?)run.Error["code"] == code, $"expected {code} with exit code {exitCode}; {run}");
        return run.Error;
    }

    public static JsonArray Objects(JsonObject result) => result["objects"]!.AsArray();

    public static string[] Ats(JsonArray entries) => [.. entries.Select(entry => (string)entry!["at"]!)];

    public static string[] Strings(JsonNode? array) => [.. array!.AsArray().Select(item => (string)item!)];

    /// <summary>A row's JSON value compared with what the test put into the workbook.</summary>
    public static void Value(object expected, JsonNode? actual)
    {
        switch (expected)
        {
            case string text:
                Assert.Equal(text, (string?)actual);
                break;
            case bool flag:
                Assert.Equal(flag, (bool)actual!);
                break;
            default:
                Assert.Equal(JsonValueKind.Number, actual!.GetValueKind());
                Assert.Equal(Convert.ToDouble(expected), (double)actual);
                break;
        }
    }
}

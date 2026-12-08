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

    /// <summary>Runs <c>create</c> with these ops, each one JSON object, or none, and returns the result's <c>ops</c>.</summary>
    public static JsonArray Create(string path, params string[] ops) => (ops.Length == 0
        ? Success("cells", "create", "--out", path)
        : Success("cells", "create", "--ops", OpsDocument(ops), "--out", path))["ops"]!.AsArray();

    /// <summary>Runs <c>create</c> with these ops and returns the error, after checking nothing was written.</summary>
    public static JsonObject CreateFails(string code, string path, params string[] ops)
    {
        JsonObject error = Failure(code, code.StartsWith("OPS_", StringComparison.Ordinal) || code.StartsWith("ADDRESS_", StringComparison.Ordinal) ? 4 : 6, "cells", "create", "--ops", OpsDocument(ops), "--out", path);
        Assert.False(File.Exists(path), $"{path} was written by a create that failed");
        return error;
    }

    public static string OpsDocument(params string[] ops) => $$"""{"ops": [{{string.Join(", ", ops)}}]}""";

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

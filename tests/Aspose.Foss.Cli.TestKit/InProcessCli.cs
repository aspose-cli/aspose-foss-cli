using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.Host;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>Runs the CLI in this process, as the executable would run it over these products.</summary>
public static class InProcessCli
{
    public static CliRun Run(IReadOnlyList<ProductDefinition> products, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exitCode = CliHost.Run(args, products, output, error);
        return new CliRun(exitCode, output.ToString(), error.ToString());
    }
}

/// <summary>What one invocation left behind: its exit code and the text of both streams.</summary>
public sealed class CliRun(int exitCode, string stdout, string stderr)
{
    public int ExitCode { get; } = exitCode;

    public string Stdout { get; } = stdout;

    public string Stderr { get; } = stderr;

    /// <summary>The JSON object on stdout. Throws, showing the whole run, when stdout holds none.</summary>
    public JsonObject Result => Parse(Stdout) ?? throw Unexpected("stdout holds no JSON object");

    /// <summary>The <c>error</c> object of the JSON on stderr. Throws, showing the whole run, when stderr holds none.</summary>
    public JsonObject Error => Parse(Stderr)?["error"] as JsonObject ?? throw Unexpected("stderr holds no error object");

    public override string ToString() => $"exit code {ExitCode}{Environment.NewLine}stdout: {Stdout}{Environment.NewLine}stderr: {Stderr}";

    private static JsonObject? Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private InvalidOperationException Unexpected(string what) => new($"{what}; {this}");
}

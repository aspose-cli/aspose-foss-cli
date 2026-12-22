using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// Runs the real executable in its own process, as <c>dotnet aspose-foss.dll</c>, which works the same
/// on Windows and on Linux. The test project references <c>src/Aspose.Foss.Cli</c>, so the build puts
/// the executable of the same configuration next to the test assembly. The environment variable
/// <c>ASPOSE_FOSS_CLI</c> names an installed executable to run instead, such as the one of a package.
/// </summary>
public static class RealCli
{
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    /// <summary>The package version declared to MSBuild when the tests were built (including any pre-release suffix).</summary>
    public static string DeclaredVersion { get; } = typeof(RealCli).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(static item => item.Key == "DeclaredVersion").Value!;

    /// <summary>Kills the process and throws <see cref="TimeoutException"/> when it outlives <see cref="TimeLimit"/>.</summary>
    public static CliRun Run(params string[] args) => RunIn(Environment.CurrentDirectory, new Dictionary<string, string>(), args);

    /// <summary><see cref="Run"/> in this directory, with these environment variables added to the test's own.</summary>
    public static CliRun RunIn(string directory, IReadOnlyDictionary<string, string> variables, params string[] args)
    {
        string? installed = Environment.GetEnvironmentVariable("ASPOSE_FOSS_CLI");
        string built = Path.Combine(AppContext.BaseDirectory, "aspose-foss.dll");
        if (installed is null && !File.Exists(built))
        {
            throw new FileNotFoundException("reference src/Aspose.Foss.Cli from the test project, so that the build copies the executable next to it", built);
        }

        var start = new ProcessStartInfo(installed ?? "dotnet", installed is null ? [built, .. args] : args)
        {
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach ((string name, string value) in variables)
        {
            start.Environment[name] = value;
        }

        using Process process = Process.Start(start)!;
        process.StandardInput.Close();
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeLimit))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"aspose-foss {string.Join(' ', args)} did not finish in {TimeLimit}");
        }

        return new CliRun(process.ExitCode, stdout.Result, stderr.Result);
    }
}

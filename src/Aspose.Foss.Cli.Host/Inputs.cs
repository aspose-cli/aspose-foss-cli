using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Everything a command reads from outside: the files it is given and the secrets it is pointed at.</summary>
internal sealed partial class Inputs : IInputs
{
    private const long MaxBytes = 512L * 1024 * 1024;

    public string Admit(string path, IReadOnlyList<Format> formats)
    {
        if (Address().IsMatch(path))
        {
            throw Refusals.Invalid($"'{path}' is an address; the CLI reads local files only and does not fetch it.", path);
        }

        string full = FilePath(path);
        if (!File.Exists(full))
        {
            throw new CliError(ErrorCode.FILE_NOT_FOUND, $"File not found: {full}", new JsonObject { ["path"] = full });
        }

        long size = SizeOf(full);
        string extension = Path.GetExtension(full);
        if (!formats.Any(format => format.Matches(full)))
        {
            throw Refusals.Undeclared(ErrorCode.FORMAT_UNSUPPORTED, $"The extension '{extension}' of {full} is not accepted here.", extension, formats.SelectMany(format => format.Extensions));
        }

        if (size > MaxBytes)
        {
            throw new CliError(ErrorCode.FILE_TOO_LARGE, $"{full} is {size} bytes; the limit is {MaxBytes}.",
                new JsonObject { ["path"] = full, ["sizeBytes"] = size, ["maxBytes"] = MaxBytes });
        }

        return full;
    }

    /// <summary>Where every path of a file the caller writes enters.</summary>
    public static string FilePath(string path) => Path.EndsInDirectorySeparator(path)
        ? throw Refusals.Invalid($"'{path}' ends in a separator, so it names a directory, not a file.", path)
        : FullPath(path);

    /// <summary>
    /// Where the path of a directory enters. The trailing separator goes, because <c>pages/</c> and
    /// <c>pages</c> name the same directory and a path that keeps it is its own parent.
    /// </summary>
    public static string DirectoryPath(string path) => Path.TrimEndingDirectorySeparator(FullPath(path));

    // No file system has a name with NUL in it; an ops document can carry one, a command line cannot.
    private static string FullPath(string path) =>
        string.IsNullOrWhiteSpace(path) ? throw Refusals.Invalid("A path is empty or only white space.", path)
        : path.Contains('\0') ? throw Refusals.Invalid("A path holds a NUL character.", path)
        : Path.GetFullPath(path);

    public byte[] ReadFile(string admittedPath) => File.ReadAllBytes(admittedPath);

    public Secret ReadSecret(string variable)
    {
        string? value = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(value))
        {
            throw Refusals.Invalid($"The environment variable '{variable}' is not set or is empty.", variable);
        }

        return new Secret(value);
    }

    // Opening the file is the only honest test that it can be read, and only if it is opened as the
    // engines and ReadFile open it: they share it with readers alone, so a file another program
    // holds open for writing is refused here rather than by an engine halfway through a command.
    private static long SizeOf(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            return stream.Length;
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.FILE_ACCESS_DENIED, $"Cannot open {path}.", path, cause);
        }
    }

    // Two letters at least, so that a Windows drive such as C: is never taken for a scheme.
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]+://")]
    private static partial Regex Address();
}

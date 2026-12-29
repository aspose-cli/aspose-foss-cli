using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Everything a command reads from outside: the files it is given and the secrets it is pointed at.</summary>
internal sealed partial class Inputs : IInputs
{
    private const long MaxBytes = 512L * 1024 * 1024;

    // Strict, so a file saved in another code page is refused instead of read as replacement characters
    // that end up in the document. It has the UTF-8 mark, which ReadText skips where a file begins with it.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    public string Admit(string path, IReadOnlyList<Format> formats)
    {
        RefuseAddress(path);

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

    /// <summary>Reads a local text file as strict UTF-8 or the UTF-16/UTF-32 its byte order mark names.</summary>
    public static string ReadText(string path, string option)
    {
        RefuseAddress(path);
        string full = FilePath(path);
        // Read whole: a pipe, such as bash's <(...), cannot go back to its start after the mark is looked at.
        return DecodeText(ReadBytes(full), full, option);
    }

    public string ReadText(string admittedPath) => DecodeText(ReadBytes(admittedPath), admittedPath, option: null);

    private static string DecodeText(byte[] bytes, string full, string? option)
    {
        try
        {
            Encoding encoding = Marked(bytes);
            int mark = bytes.AsSpan().StartsWith(encoding.Preamble) ? encoding.Preamble.Length : 0;
            return encoding.GetString(bytes, mark, bytes.Length - mark);
        }
        catch (DecoderFallbackException)
        {
            string subject = option is null ? full : $"{option} names {full}, which";
            throw new CliError(ErrorCode.OPTION_INVALID, $"{subject} is not valid UTF-8 text, or valid text in the UTF-16 or UTF-32 its byte order mark names. Save it as UTF-8.");
        }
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

    public byte[] ReadFile(string admittedPath) => ReadBytes(admittedPath);

    public Secret ReadSecret(string variable)
    {
        string? value = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(value))
        {
            throw Refusals.Invalid($"The environment variable '{variable}' is not set or is empty.", variable);
        }

        return new Secret(value);
    }

    private static void RefuseAddress(string path)
    {
        if (Address().IsMatch(path))
        {
            throw Refusals.Invalid($"'{path}' is an address; the CLI reads local files only and does not fetch it.", path);
        }
    }

    private static byte[] ReadBytes(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Classify(path, cause);
        }
    }

    // Opening the file is the only honest test that it can be read, and only if it is opened as the
    // engines and ReadFile open it: they share it with readers alone, so a file another program
    // holds open for writing is refused here rather than by an engine halfway through a command.
    private static long SizeOf(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            if (!stream.CanSeek)
            {
                throw Refusals.Invalid($"'{path}' is not a seekable local file.", path);
            }

            return stream.Length;
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Classify(path, cause);
        }
    }

    private static CliError Classify(string path, Exception cause) => cause is FileNotFoundException or DirectoryNotFoundException
        ? Refusals.FileSystem(ErrorCode.FILE_NOT_FOUND, $"Cannot read {path}.", path, cause)
        : Refusals.FileSystem(ErrorCode.FILE_ACCESS_DENIED, $"Cannot open {path}.", path, cause);

    // The encoding the file's byte order mark names, as strict as Utf8, which a file without a mark is read in.
    // Windows PowerShell 5 writes UTF-16 with a mark by default.
    private static Encoding Marked(ReadOnlySpan<byte> bytes) => bytes switch
    {
        [0xFF, 0xFE, 0, 0, ..] => new UTF32Encoding(bigEndian: false, byteOrderMark: true, throwOnInvalidCharacters: true),
        [0, 0, 0xFE, 0xFF, ..] => new UTF32Encoding(bigEndian: true, byteOrderMark: true, throwOnInvalidCharacters: true),
        [0xFF, 0xFE, ..] => new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
        [0xFE, 0xFF, ..] => new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
        _ => Utf8,
    };

    // Two letters at least, so that a Windows drive such as C: is never taken for a scheme.
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]+://")]
    private static partial Regex Address();
}

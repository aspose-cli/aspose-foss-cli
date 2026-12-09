using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The PDF/A levels the engine converts to and validates, and the log it writes for either.</summary>
internal static class PdfArchive
{
    /// <summary>By the id a caller writes, which convert also writes to a .pdf. Each level passed the engine's own validation after conversion, save and reopen on real documents.</summary>
    public static IReadOnlyDictionary<string, PdfFormat> Levels { get; } = new Dictionary<string, PdfFormat>
    {
        ["pdfa-1b"] = PdfFormat.PDF_A_1B,
        ["pdfa-2b"] = PdfFormat.PDF_A_2B,
        ["pdfa-3b"] = PdfFormat.PDF_A_3B,
    };

    /// <summary>Runs one engine step that writes a log; the log is the engine's text, without the byte order mark it starts with.</summary>
    public static (bool Passed, string Log) Logged(Func<Stream, bool> step)
    {
        using var log = new MemoryStream();
        bool passed = step(log);
        log.Position = 0;
        return (passed, new StreamReader(log).ReadToEnd());
    }
}

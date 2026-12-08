using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

internal static class CellsDocuments
{
    /// <summary>
    /// Saves only workbooks it created: the engine rebuilds the whole package on save and drops what it does
    /// not model, so the product has <c>create</c> and no <c>edit</c>.
    /// </summary>
    public static DocumentAccess<Workbook> Access { get; } = new(CellsTable.Build, [CellsFormats.Xlsx], Passwords: false, Open, Create, Save);

    public static string EngineVersion() => typeof(Workbook).Assembly.GetName().Version!.ToString(3);

    public static ILease<Workbook> Open(OpenRequest request) => new Lease(new Workbook(request.Path));

    /// <summary>
    /// The engine throws <see cref="InvalidFileFormatException"/> for a file that is no xlsx package and
    /// <see cref="WorkbookLoadException"/> for a package whose parts it cannot read: either way the file is not a workbook.
    /// </summary>
    public static CliError? Translate(Exception exception) => exception switch
    {
        InvalidFileFormatException or WorkbookLoadException => new CliError(ErrorCode.FILE_CORRUPT, $"The file is not a workbook the engine can read: {exception.Message}"),
        _ => null,
    };

    private static ILease<Workbook> Create(Format format) => new Lease(new Workbook());

    // The engine's Save(path) picks the format from the extension; the format is always stated.
    private static void Save(Workbook workbook, SaveRequest request) => workbook.Save(request.Path, SaveFormat.Xlsx);

    /// <remarks>The engine reads xlsm and xltx as xlsx and cannot tell them apart, so the format is the one the extension states.</remarks>
    private sealed class Lease(Workbook document) : ILease<Workbook>
    {
        public Workbook Document { get; } = document;

        public Format Format => CellsFormats.Xlsx;

        public bool Encrypted => false;

        public void Dispose() => Document.Dispose();
    }
}

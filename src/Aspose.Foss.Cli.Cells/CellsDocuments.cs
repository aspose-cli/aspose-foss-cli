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

    public static Lease<Workbook> Open(OpenRequest request) => new(new Workbook(request.Path));

    /// <summary>
    /// The engine throws <see cref="InvalidFileFormatException"/> for a file that is no xlsx package and
    /// <see cref="WorkbookLoadException"/> for a package whose parts it cannot read: either way the file is not a workbook.
    /// </summary>
    public static CliError? Translate(Exception exception) => exception switch
    {
        InvalidFileFormatException or WorkbookLoadException => new CliError(ErrorCode.FILE_CORRUPT, $"The file is not a workbook the engine can read: {exception.Message}"),
        _ => null,
    };

    private static Lease<Workbook> Create(Format format) => new(new Workbook());

    // The engine's Save(path) picks the format from the extension; the format is always stated.
    private static void Save(Workbook workbook, SaveRequest request) => workbook.Save(request.Path, SaveFormat.Xlsx);
}

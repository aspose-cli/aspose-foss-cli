using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

internal static class CellsDocuments
{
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

    /// <remarks>The engine reads xlsm and xltx as xlsx and cannot tell them apart, so the format is the one the extension states.</remarks>
    private sealed class Lease(Workbook document) : ILease<Workbook>
    {
        public Workbook Document { get; } = document;

        public Format Format => CellsFormats.Xlsx;

        public bool Encrypted => false;

        public void Dispose() => Document.Dispose();
    }
}

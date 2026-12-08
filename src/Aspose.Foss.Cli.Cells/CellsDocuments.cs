using Aspose.Cells_FOSS;

namespace Aspose.Foss.Cli.Cells;

internal static class CellsDocuments
{
    public static string EngineVersion() => typeof(Workbook).Assembly.GetName().Version!.ToString(3);
}

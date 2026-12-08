using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The only public type of this assembly.</summary>
public static class CellsProduct
{
    // No Create and no Save: the engine rebuilds the whole package on save and drops what it does not model.
    private static readonly DocumentAccess<Workbook> Access = new(CellsTable.Build, [CellsFormats.Xlsx], false, CellsDocuments.Open);

    public static ProductDefinition Definition { get; } = new(
        "cells",
        "Read workbooks through the Aspose.Cells FOSS object model.",
        "Aspose.Cells.FOSS",
        CellsDocuments.EngineVersion,
        [TableCommands.Read(Access), TableCommands.Search(Access)],
        CellsDocuments.Translate);
}

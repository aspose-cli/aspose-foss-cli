using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The only public type of this assembly.</summary>
public static class CellsProduct
{
    public static ProductDefinition Definition { get; } = new(
        "cells",
        "Read and create workbooks through the Aspose.Cells FOSS object model.",
        "Aspose.Cells.FOSS",
        CellsDocuments.EngineVersion,
        [],
        _ => null);
}

using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The only public type of this assembly.</summary>
public static class CellsProduct
{
    public static ProductDefinition Definition { get; } = new(
        "cells",
        "Read workbooks, create them from operations, and convert them to PDF through the Aspose.Cells FOSS object model.",
        "Aspose.Cells.FOSS",
        CellsDocuments.EngineVersion,
        [
            TableCommands.Read(CellsDocuments.Access),
            TableCommands.Search(CellsDocuments.Access),
            TableCommands.Create(CellsDocuments.Access),
            CellsConvert.Spec,
        ],
        CellsDocuments.Translate);
}

using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

/// <summary>The only public type of this assembly.</summary>
public static class CellsProduct
{
    public static ProductDefinition Definition { get; } = new(
        "cells",
        "Read and search Excel workbooks (.xlsx), build new ones with data, formulas, formatting and charts, and convert them to PDF.",
        "Aspose.Cells.FOSS",
        CellsDocuments.EngineVersion,
        [
            TableCommands.Read(CellsDocuments.Access),
            TableCommands.Search(CellsDocuments.Access),
            TableCommands.Create(CellsDocuments.Access),
            CellsConvert.Spec,
        ],
        CellsDocuments.Translate)
    {
        SkillPage = static () => EmbeddedText.Read(typeof(CellsProduct).Assembly, "cells.md"),
        Documents = TableCommands.Documents(CellsDocuments.Access),
    };
}

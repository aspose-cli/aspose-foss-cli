using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Words;

/// <summary>The only public type of this assembly.</summary>
public static class WordsProduct
{
    public static ProductDefinition Definition { get; } = new(
        "words",
        "Read, edit and convert documents through the Aspose.Words FOSS object model.",
        "Aspose.Words.FOSS",
        WordsDocuments.EngineVersion,
        [],
        _ => null);
}

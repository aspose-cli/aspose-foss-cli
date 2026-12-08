using Aspose.Words;

namespace Aspose.Foss.Cli.Words;

internal static class WordsDocuments
{
    public static string EngineVersion() => typeof(Document).Assembly.GetName().Version!.ToString(3);
}

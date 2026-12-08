using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfDocuments
{
    public static string EngineVersion() => typeof(Document).Assembly.GetName().Version!.ToString(3);
}

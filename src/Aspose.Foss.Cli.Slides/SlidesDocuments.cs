using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides;

internal static class SlidesDocuments
{
    public static string EngineVersion() => typeof(Presentation).Assembly.GetName().Version!.ToString(3);
}

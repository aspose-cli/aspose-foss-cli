using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Slides;

/// <summary>The only public type of this assembly.</summary>
public static class SlidesProduct
{
    public static ProductDefinition Definition { get; } = new(
        "slides",
        "Read, edit and convert presentations through the Aspose.Slides FOSS object model.",
        "Aspose.Slides.FOSS",
        SlidesDocuments.EngineVersion,
        [
            TableCommands.Read(SlidesDocuments.Access),
            TableCommands.Search(SlidesDocuments.Access),
            TableCommands.Create(SlidesDocuments.Access),
            TableCommands.Edit(SlidesDocuments.Access),
            SlidesConvert.Spec,
            SlidesExtract.Spec,
        ],
        SlidesDocuments.Translate);
}

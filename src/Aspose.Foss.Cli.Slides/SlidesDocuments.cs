using System.Xml;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.Slides.Table;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides;

internal static class SlidesDocuments
{
    public static DocumentAccess<Presentation> Access { get; } = new(
        SlidesTable.Build,
        SlidesFormats.All,
        Passwords: false,
        Open,
        Create,
        Save);

    public static string EngineVersion() => typeof(Presentation).Assembly.GetName().Version!.ToString(3);

    // The engine checks nothing when it opens a file and reads its parts on use: a file that is
    // no zip, or a part that is no XML, surfaces as the BCL's own exception from either. A file
    // protected with a password is no zip either, and the CLI does not look inside to tell why.
    public static CliError? Translate(Exception exception) => exception switch
    {
        InvalidDataException => new CliError(ErrorCode.FILE_CORRUPT,
            "The file is not a readable presentation package: it may be damaged, protected with a password (which this product cannot open), "
            + $"or a file of another format under this extension. Detail: {exception.Message}"),
        XmlException => new CliError(ErrorCode.FILE_CORRUPT, $"The file is not a readable presentation: {exception.Message}"),
        _ => null,
    };

    /// <summary>Opens a presentation for any command; a file the engine finds no presentation in is refused.</summary>
    public static Presentation Load(string path)
    {
        var presentation = new Presentation(path);
        // The engine opens any zip, a workbook too, as a presentation without slides; every real one has a master.
        if (presentation.Masters.Count > 0)
        {
            return presentation;
        }

        presentation.Dispose();
        throw new CliError(ErrorCode.FILE_CORRUPT, $"'{Path.GetFileName(path)}' holds no presentation: the engine finds no master slide in it.");
    }

    private static Lease<Presentation> Open(OpenRequest request) => new(Load(request.Path));

    private static Lease<Presentation> Create(Format format) => new(new Presentation());

    private static void Save(Presentation presentation, SaveRequest request) =>
        presentation.Save(request.Path, SlidesFormats.SaveFormatOf(request.Format));
}

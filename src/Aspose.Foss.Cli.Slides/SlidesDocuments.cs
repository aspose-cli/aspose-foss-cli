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
    // no zip, or a part that is no XML, surfaces as the BCL's own exception from either.
    public static CliError? Translate(Exception exception) => exception switch
    {
        InvalidDataException or XmlException => new CliError(ErrorCode.FILE_CORRUPT, $"The file is not a readable presentation: {exception.Message}"),
        _ => null,
    };

    private static Lease Open(OpenRequest request) => new(new Presentation(request.Path), SlidesFormats.OfPath(request.Path));

    private static Lease Create(Format format) => new(new Presentation(), format);

    private static void Save(Presentation presentation, SaveRequest request) =>
        presentation.Save(request.Path, SlidesFormats.SaveFormatOf(request.Format));

    private sealed class Lease(Presentation presentation, Format format) : ILease<Presentation>
    {
        public Presentation Document { get; } = presentation;

        public Format Format { get; } = format;

        public bool Encrypted => false;

        public void Dispose() => Document.Dispose();
    }
}

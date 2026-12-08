using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides;

internal static class SlidesConvert
{
    public static CommandSpec Spec { get; } = new CommandSpec<ConvertResult>(
        "convert",
        "Write the presentation as a presentation, a show or a template.",
        [
            new("file", "The presentation.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = SlidesFormats.All },
            new("to", "The format to write.", ParameterKind.Format) { Required = true, Formats = SlidesFormats.All },
        ],
        OutputKind.File,
        Convert);

    private static ConvertResult Convert(Call call)
    {
        Format format = call.Args.Get<Format>("to");
        using Presentation presentation = SlidesDocuments.Load(call.Args.Get<string>("file"));
        presentation.Save(Path.Combine(call.Stage!, call.FileName!), SlidesFormats.SaveFormatOf(format));
        return new ConvertResult(format.Id);
    }
}

internal sealed record ConvertResult(string Format);

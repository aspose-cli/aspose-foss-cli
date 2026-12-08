using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfValidate
{
    public static CommandSpec Spec { get; } = new CommandSpec<ValidateResult>(
        "validate",
        "Check a document against a PDF/A level with the engine's validator. A document that does not conform is a result, not an error.",
        [
            new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf] },
            new("profile", "The PDF/A level.", ParameterKind.Choice) { Required = true, Choices = [.. PdfArchive.Levels.Keys] },
            new("password", "The password that opens the file.", ParameterKind.Secret),
        ],
        OutputKind.None,
        Validate);

    private static ValidateResult Validate(Call call)
    {
        string profile = call.Args.Get<string>("profile");
        using Document document = InputDocument.Open(call.Args);
        (bool valid, string log) = PdfArchive.Logged(stream => document.Validate(stream, PdfArchive.Levels[profile]));
        return new ValidateResult(profile, valid, log.Length == 0 ? null : log);
    }
}

/// <param name="Log">The engine's validation log as it wrote it.</param>
internal sealed record ValidateResult(string Profile, bool Valid, string? Log);

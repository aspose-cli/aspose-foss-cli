using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document a command names with its parameters <c>file</c> and <c>password</c>, which are declared here.</summary>
internal static class InputDocument
{
    public static Parameter File { get; } = new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [PdfFormats.Pdf] };

    public static Parameter Password { get; } = new("password", "The password that opens the file.", ParameterKind.Secret);

    public static Secret? PasswordOf(Args args) => args.Find<Secret>("password");

    public static Document Open(Args args) => PdfDocuments.Load(args.Get<string>("file"), PasswordOf(args));
}

using Aspose.Foss.Cli.Core;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The document a command names with its parameters <c>file</c> and <c>password</c>.</summary>
internal static class InputDocument
{
    public static Secret? Password(Args args) => args.Has("password") ? args.Get<Secret>("password") : null;

    public static Document Open(Args args) => PdfDocuments.Load(args.Get<string>("file"), Password(args));
}

using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

internal static class CellsConvert
{
    public static CommandSpec Spec { get; } = new CommandSpec<ConvertResult>(
        "convert",
        "Convert a workbook to PDF: every visible sheet, laid out with the fonts of this system. Formulas are not calculated, so one without a stored result prints empty.",
        [
            new("file", "The workbook.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [CellsFormats.Xlsx] },
            new("to", "The format to write.", ParameterKind.Format) { Required = true, Formats = [CellsFormats.Pdf] },
        ],
        OutputKind.File,
        Convert);

    private static ConvertResult Convert(Call call)
    {
        Format target = call.Args.Get<Format>("to");
        using ILease<Workbook> lease = CellsDocuments.Open(new OpenRequest(call.Args.Get<string>("file"), null, call.Warn));
        lease.Document.Save(Path.Combine(call.Stage!, call.FileName!), SaveFormat.Pdf);
        return new ConvertResult(target.Id);
    }
}

/// <param name="Format">The format written.</param>
internal sealed record ConvertResult(string Format);

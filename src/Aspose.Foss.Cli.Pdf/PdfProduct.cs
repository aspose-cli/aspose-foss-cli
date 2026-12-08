using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The only public type of this assembly.</summary>
public static class PdfProduct
{
    public static ProductDefinition Definition { get; } = new(
        "pdf",
        "Read, edit, convert and render PDF documents through the Aspose.PDF FOSS object model.",
        "Aspose.PDF.FOSS",
        PdfDocuments.EngineVersion,
        [
            TableCommands.Read(PdfDocuments.Access),
            TableCommands.Search(PdfDocuments.Access),
            TableCommands.Create(PdfDocuments.Access),
            TableCommands.Edit(PdfDocuments.Access),
            PdfRender.Spec,
            PdfMerge.Spec,
            PdfSplit.Spec,
            PdfExtract.Spec,
            PdfSign.Spec,
            PdfValidate.Spec,
            PdfConvert.Spec,
        ],
        PdfDocuments.Translate);
}

using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>The only public type of this assembly.</summary>
public static class PdfProduct
{
    public static ProductDefinition Definition { get; } = new(
        "pdf",
        "Read, search, create, fill, edit, sign, redact, merge, split, convert and render PDF files (.pdf).",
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
        PdfDocuments.Translate)
    {
        SkillPage = static () => EmbeddedText.Read(typeof(PdfProduct).Assembly, "pdf.md"),
        Documents = TableCommands.Documents(PdfDocuments.Access),
    };
}

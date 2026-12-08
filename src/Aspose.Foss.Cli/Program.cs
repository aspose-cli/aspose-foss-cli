using Aspose.Foss.Cli.Cells;
using Aspose.Foss.Cli.Host;
using Aspose.Foss.Cli.Pdf;
using Aspose.Foss.Cli.Slides;
using Aspose.Foss.Cli.Words;

return CliHost.Run(args,
[
    CellsProduct.Definition,
    PdfProduct.Definition,
    SlidesProduct.Definition,
    WordsProduct.Definition,
],
Console.Out,
Console.Error);

using Aspose.Foss.Cli.Cells;
using Aspose.Foss.Cli.Host;
using Aspose.Foss.Cli.Pdf;
using Aspose.Foss.Cli.Slides;
using Aspose.Foss.Cli.Words;

// A caller reads the two streams as UTF-8, whatever code page the console has.
Console.OutputEncoding = System.Text.Encoding.UTF8;

return CliHost.Run(args,
[
    CellsProduct.Definition,
    PdfProduct.Definition,
    SlidesProduct.Definition,
    WordsProduct.Definition,
],
Console.Out,
Console.Error);

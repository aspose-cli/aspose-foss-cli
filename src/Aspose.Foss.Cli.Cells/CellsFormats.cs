using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Cells;

internal static class CellsFormats
{
    public static readonly Format Xlsx = new("xlsx", ".xlsx");

    public static readonly Format Pdf = new("pdf", ".pdf");

    /// <summary>The images a picture takes: those the engine recognizes from their bytes.</summary>
    public static readonly Format[] Images = [new("png", ".png"), new("jpeg", ".jpg", ".jpeg"), new("gif", ".gif"), new("bmp", ".bmp")];
}

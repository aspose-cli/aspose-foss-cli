using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Pdf;

internal static class PdfFormats
{
    public static readonly Format Pdf = new("pdf", ".pdf");

    public static readonly Format Png = new("png", ".png");

    public static readonly Format Jpeg = new("jpeg", ".jpg", ".jpeg");

    public static readonly Format Txt = new("txt", ".txt");

    public static readonly Format Html = new("html", ".html", ".htm");

    public static readonly Format Tiff = new("tiff", ".tiff", ".tif");

    public static readonly Format Markdown = new("md", ".md") { FileSet = true };

    public static readonly Format Svg = new("svg", ".svg") { FileSet = true };

    public static readonly Format Certificate = new("pkcs12", ".pfx", ".p12");
}

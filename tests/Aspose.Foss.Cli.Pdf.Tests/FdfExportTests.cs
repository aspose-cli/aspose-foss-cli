using System.Text;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// The engine writes each letter of an FDF as its Latin-1 byte, every other letter as a question mark, so an export
// that would lose a field's name or value is refused, and the caller is pointed at the exports that keep it.
public class FdfExportTests
{
    [Theory]
    [InlineData("note", "张三")]
    [InlineData("note", "1–2")]
    [InlineData("备注", "Plain")]
    public void Form_fdf_of_a_field_name_or_value_outside_Latin_1_is_FEATURE_UNSUPPORTED_offering_form_json_and_form_xfdf_and_writes_nothing(string name, string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), name, value);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(["form-json", "form-xfdf"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Form_fdf_of_names_and_values_within_Latin_1_exports_them_as_they_are()
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), "Größe", "Café Müller");
        string target = workspace.PathOf("form");

        JsonObject result = Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target));

        Assert.Equal([("form.fdf", "document")], Cli.Objects(result["items"]).Select(item => ((string)item["file"]!, (string)item["at"]!)));
        string fdf = AsReaderTakesIt(File.ReadAllBytes(Path.Combine(target, "form.fdf")));
        Assert.Contains("(Größe)", fdf);
        Assert.Contains("(Café Müller)", fdf);
    }

    /// <summary>
    /// The bytes as a reader takes an FDF string, in PDFDocEncoding: it reads a byte as its Latin-1 character only for tab, line feed,
    /// carriage return, 20 to 7E and A1 to FF but AD; any other byte is another character or none, here U+FFFD, which no assertion expects.
    /// </summary>
    private static string AsReaderTakesIt(byte[] bytes) =>
        new([.. bytes.Select(static b => b is 0x09 or 0x0A or 0x0D or (>= 0x20 and <= 0x7E) or (>= 0xA1 and not 0xAD) ? (char)b : '\uFFFD')]);

    // The engine writes a Latin-1 letter as its byte, and a reader takes the bytes as PDFDocEncoding: there
    // 0xA0 is the euro sign, 0x7F to 0x9F other signs or none, and 0xAD and the control codes but tab, line
    // feed and carriage return no letter at all.
    [Theory]
    [InlineData("Net\u00A0price")]
    [InlineData("co\u00ADoperate")]
    [InlineData("Pad\u0080")]
    [InlineData("Del\u007F")]
    [InlineData("Bell\u0007")]
    public void Form_fdf_of_a_value_PDFDocEncoding_reads_as_other_text_is_FEATURE_UNSUPPORTED_naming_the_field_and_writes_nothing(string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), "Remark", value);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(["form-json", "form-xfdf"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.Contains("Remark", (string?)error["message"]);
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    // Beside the refused codes: PDFDocEncoding reads these Latin-1 bytes as the same letters.
    [Theory]
    [InlineData("Müller")]
    [InlineData("~")]
    [InlineData("¡Sí!")]
    [InlineData("¬ ®")]
    public void Form_fdf_of_a_Latin_1_value_PDFDocEncoding_reads_the_same_exports_its_bytes(string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), "Remark", value);
        string target = workspace.PathOf("form");

        Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target));

        byte[] fdf = File.ReadAllBytes(Path.Combine(target, "form.fdf"));
        Assert.True(RawPdf.IndexOf(fdf, Encoding.Latin1.GetBytes($"({value})")) >= 0, Encoding.Latin1.GetString(fdf));
    }

    /// <summary>One page with the text field "name" (value "Ann") and a second one whose name and value are written in UTF-16, as a PDF can hold any letter.</summary>
    private static string TwoFields(string path, string name, string value) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R] >>")
        .Object(4, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann) /Rect [72 700 272 720] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(5, $"<< /Type /Annot /Subtype /Widget /FT /Tx /T {Utf16(name)} /V {Utf16(value)} /Rect [72 650 272 670] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Save(path);

    private static string Utf16(string text) => $"<FEFF{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text))}>";
}

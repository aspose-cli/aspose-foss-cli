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
    [InlineData("Net\u00A0price", true)]
    [InlineData("co\u00ADoperate", true)]
    [InlineData("Pad\u0080", true)]
    [InlineData("Del\u007F", true)]
    [InlineData("Bell\u0007", false)]
    public void Form_fdf_of_a_value_PDFDocEncoding_reads_as_other_text_is_FEATURE_UNSUPPORTED_naming_the_field_and_writes_nothing(string value, bool xfdfAvailable)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), "Remark", value);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        string[] expected = xfdfAvailable ? ["form-json", "form-xfdf"] : ["form-json"];
        Assert.Equal(expected, Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.Contains("Remark", (string?)error["message"]);
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    // A reader takes a string whose bytes begin FE FF as UTF-16 and one beginning EF BB BF as UTF-8 (PDF 2.0), so a name
    // or value beginning with þÿ, ÿþ or ï»¿, written as its Latin-1 bytes, would come back as other text.
    [Theory]
    [InlineData("Remark", "þÿNote")]
    [InlineData("Remark", "ÿþNote")]
    [InlineData("Remark", "ï»¿Note")]
    [InlineData("þÿRemark", "Plain")]
    [InlineData("ï»¿Remark", "Plain")]
    public void Form_fdf_of_a_name_or_value_beginning_with_a_mark_a_reader_takes_for_UTF_16_or_UTF_8_is_FEATURE_UNSUPPORTED_naming_the_field_and_writes_nothing(string name, string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), name, value);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(["form-json", "form-xfdf"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.Contains(name, (string?)error["message"]);
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    // The engine writes an XFA form's FDF and XFDF by looking each value up by name, which repeated XFA nodes come out wrong in.
    [Theory]
    [InlineData("form-fdf")]
    [InlineData("form-xfdf")]
    public void Form_fdf_or_xfdf_of_an_xfa_form_is_FEATURE_UNSUPPORTED_offering_only_form_json_and_writes_nothing(string what)
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"));
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(["form-json"], Expect.Strings(error["details"]!["available"]));
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Form_json_of_an_xfa_form_exports_its_data()
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"));
        string target = workspace.PathOf("form");

        JsonObject result = Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-json", "--out-dir", target));

        Assert.Equal([("form.json", "document")], Cli.Objects(result["items"]).Select(item => ((string)item["file"]!, (string)item["at"]!)));
        Assert.Contains("Ann", File.ReadAllText(Path.Combine(target, "form.json")));
    }

    // The engine lists no field of an XFA form kept in one XDP stream, so the form has none to lose: no fields, no file.
    [Fact]
    public void Form_fdf_of_an_xfa_form_kept_in_one_stream_publishes_an_empty_directory()
    {
        using var workspace = new Workspace();
        string input = Samples.XfaOnly(workspace.PathOf("in.pdf"), "one stream");
        string target = workspace.PathOf("form");

        JsonObject result = Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target));

        Assert.Empty(result["items"]!.AsArray());
        Assert.Empty(Directory.GetFileSystemEntries(target));
    }

    // Beside the refused codes: PDFDocEncoding reads these Latin-1 bytes as the same letters, and þÿ or ï»¿ marks UTF-16 or UTF-8 only at the start.
    [Theory]
    [InlineData("Müller")]
    [InlineData("~")]
    [InlineData("¡Sí!")]
    [InlineData("¬ ®")]
    [InlineData("xþÿ")]
    [InlineData("xï»¿")]
    public void Form_fdf_of_a_Latin_1_value_PDFDocEncoding_reads_the_same_exports_its_bytes(string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), "Remark", value);
        string target = workspace.PathOf("form");

        Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-fdf", "--out-dir", target));

        byte[] fdf = File.ReadAllBytes(Path.Combine(target, "form.fdf"));
        Assert.True(RawPdf.IndexOf(fdf, Encoding.Latin1.GetBytes($"({value})")) >= 0, Encoding.Latin1.GetString(fdf));
    }

    [Theory]
    [InlineData("Remark", "Bell\u0007")]
    [InlineData("Bell\u0007", "Plain")]
    public void Form_xfdf_of_a_field_with_xml_illegal_control_char_is_FEATURE_UNSUPPORTED_offering_form_json_which_succeeds(string name, string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), name, value);
        string xfdfTarget = workspace.PathOf("xfdf");
        string jsonTarget = workspace.PathOf("json");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "form-xfdf", "--out-dir", xfdfTarget), "FEATURE_UNSUPPORTED", 6);

        Assert.Equal(["form-json"], Expect.Strings(error["details"]!["available"]));
        Assert.False(Path.Exists(xfdfTarget));
        Assert.Empty(Expect.Stages(workspace.Root));

        JsonObject jsonResult = Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-json", "--out-dir", jsonTarget));
        Assert.Equal([("form.json", "document")], Cli.Objects(jsonResult["items"]).Select(item => ((string)item["file"]!, (string)item["at"]!)));
        Assert.True(File.Exists(Path.Combine(jsonTarget, "form.json")));
    }

    [Theory]
    [InlineData("备注", "张三")]
    [InlineData("emoji", "🍜 𠮷野家")]
    public void Form_xfdf_succeeds_with_valid_unicode_text(string name, string value)
    {
        using var workspace = new Workspace();
        string input = TwoFields(workspace.PathOf("in.pdf"), name, value);
        string target = workspace.PathOf("xfdf");

        JsonObject result = Expect.Success(Cli.Run("pdf", "extract", input, "--what", "form-xfdf", "--out-dir", target));

        Assert.Equal([("form.xfdf", "document")], Cli.Objects(result["items"]).Select(item => ((string)item["file"]!, (string)item["at"]!)));
        string xfdf = File.ReadAllText(Path.Combine(target, "form.xfdf"));
        Assert.Contains(value, xfdf);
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

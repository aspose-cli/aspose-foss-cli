using System.Text.Json.Nodes;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ExtractTests
{
    [Fact]
    public void Images_writes_one_png_per_placement_so_a_picture_drawn_twice_gives_two()
    {
        using var workspace = new Workspace();
        string input = Samples.Pictures(workspace.PathOf("in.pdf"));
        string images = workspace.PathOf("images");

        JsonObject result = Extract(input, "images", images);

        Assert.Equal("images", (string?)result["what"]);
        Assert.Equal(
            [("image-1.png", "page/1"), ("image-2.png", "page/1"), ("image-3.png", "page/2")],
            Items(result));
        Assert.Equal([(4, 3), (4, 3), (2, 2)], new[] { 1, 2, 3 }.Select(number => Engine.PngSize(Path.Combine(images, $"image-{number}.png"))));
        Assert.Equal(3, Directory.GetFiles(images).Length);
    }

    [Fact]
    public void Attachments_writes_each_files_bytes_under_a_name_of_the_clis_own()
    {
        using var workspace = new Workspace();
        Directory.CreateDirectory(workspace.PathOf("deep"));
        (string Name, byte[] Bytes)[] attached =
        [
            ("notes.txt", "first file\n"u8.ToArray()),
            (@"..\..\x.exe", "hostile name\n"u8.ToArray()),
            ("../../y.sh", "hostile too\n"u8.ToArray()),
            ("report.t-x", "odd extension\n"u8.ToArray()),
            ("empty.bin", []),
            ("long." + new string('a', 11), "long extension\n"u8.ToArray()),
            ("ten." + new string('b', 10), "ten letters\n"u8.ToArray()),
        ];
        // Only an extension of 1 to 10 ASCII letters and digits is kept.
        string[] expected = ["attachment-1.txt", "attachment-2.exe", "attachment-3.sh", "attachment-4", "attachment-5.bin", "attachment-6", "attachment-7.bbbbbbbbbb"];
        string input = Samples.Attachments(workspace.PathOf("in.pdf"), attached);
        string target = Path.Combine(workspace.PathOf("deep"), "attachments");
        Assert.Equal(
            attached.Select(item => item.Name),
            Cli.Objects(Expect.Success(Cli.Run("pdf", "read", input, "--kind", "attachment"))["objects"]).Select(item => (string)item["props"]!["name"]!));

        JsonObject result = Extract(input, "attachments", target);

        Assert.Equal(expected.Select((file, index) => (file, $"attachment/{index + 1}")), Items(result));
        Assert.Equal(expected, Directory.GetFiles(target).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.All(expected.Zip(attached), pair => Assert.Equal(pair.Second.Bytes, File.ReadAllBytes(Path.Combine(target, pair.First))));
        Assert.Equal(["deep", "in.pdf"], Directory.GetFileSystemEntries(workspace.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(["attachments"], Directory.GetFileSystemEntries(workspace.PathOf("deep")).Select(Path.GetFileName));
    }

    [Fact]
    public void An_attachments_extension_comes_from_the_name_read_shows()
    {
        using var workspace = new Workspace();
        string input = Samples.Attachments(workspace.PathOf("in.pdf"), [("archive.BIN", "", "zipped\n"u8.ToArray())]);
        string target = workspace.PathOf("out");

        string name = (string)Expect.Success(Cli.Run("pdf", "read", input, "--at", "attachment/1"))["objects"]![0]!["props"]!["name"]!;
        JsonObject result = Extract(input, "attachments", target);

        Assert.Equal("archive.BIN", name);
        Assert.Equal([("attachment-1.BIN", "attachment/1")], Items(result));
    }

    [Fact]
    public void Form_json_is_the_engines_export_of_every_field_with_its_value()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string target = workspace.PathOf("form");

        JsonObject result = Extract(input, "form-json", target);

        Assert.Equal([("form.json", "document")], Items(result));
        string json = File.ReadAllText(Path.Combine(target, "form.json"));
        Assert.NotNull(JsonNode.Parse(json));
        Assert.Contains("\"Ann\"", json);
        Assert.All(["name", "agree", "color"], name => Assert.Contains($"\"{name}\"", json));
    }

    [Fact]
    public void Form_fdf_is_an_fdf_file_with_the_fields_values()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string target = workspace.PathOf("form");

        JsonObject result = Extract(input, "form-fdf", target);

        Assert.Equal([("form.fdf", "document")], Items(result));
        string fdf = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(target, "form.fdf")));
        Assert.StartsWith("%FDF-", fdf);
        Assert.Contains("(name)", fdf);
        Assert.Contains("(Ann)", fdf);
    }

    [Fact]
    public void Form_xfdf_is_an_xfdf_document_with_the_fields_values()
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string target = workspace.PathOf("form");

        JsonObject result = Extract(input, "form-xfdf", target);

        Assert.Equal([("form.xfdf", "document")], Items(result));
        XDocument xfdf = XDocument.Load(Path.Combine(target, "form.xfdf"));
        XElement name = Assert.Single(xfdf.Descendants(), element =>element.Name.LocalName == "field" && (string?)element.Attribute("name") == "name");
        Assert.Equal("Ann", name.Elements().Single(element => element.Name.LocalName == "value").Value);
    }

    // The engine reads a list box's selection kept as an array, of several options or of one, as no value and writes it empty in each of its exports.
    [Theory]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-json")]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-fdf")]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-xfdf")]
    [InlineData("/V [(Banana)] /I [1]", "form-json")]
    [InlineData("/V [(Banana)] /I [1]", "form-fdf")]
    [InlineData("/V [(Banana)] /I [1]", "form-xfdf")]
    public void A_form_export_of_a_list_box_with_a_selection_the_engine_cannot_read_is_FEATURE_UNSUPPORTED_naming_the_field_and_writes_nothing(string selection, string what)
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), selection);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Contains("picks", (string?)error["message"]);
        string[] available = error["details"]?["available"] is JsonNode list ? Expect.Strings(list) : [];
        Assert.Empty(available.Intersect(["form-json", "form-fdf", "form-xfdf"]));
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    // Options written as pairs of an export value and a name, the values as indirect strings: the engine finds no index
    // for the selection, but reads its values, and still writes it empty.
    [Theory]
    [InlineData("form-json")]
    [InlineData("form-fdf")]
    [InlineData("form-xfdf")]
    public void A_selection_of_options_whose_values_are_indirect_is_FEATURE_UNSUPPORTED_too(string what)
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), "/V [(A) (B)] /I [0 1]", "[[6 0 R (Apple)] [7 0 R (Banana)]]");
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Contains("picks", (string?)error["message"]);
        Assert.False(Path.Exists(target));
    }

    // An option whose value is empty, such as Please select, is a value: every export keeps it.
    [Theory]
    [InlineData("form-json", "form.json")]
    [InlineData("form-fdf", "form.fdf")]
    [InlineData("form-xfdf", "form.xfdf")]
    public void A_drop_down_set_to_an_option_whose_value_is_empty_is_exported(string what, string file)
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), "/V () /I [0]", "[[() (Please select)] [(A) (A)]]", Combo);
        string target = workspace.PathOf("form");

        Expect.Success(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target));

        string exported = File.ReadAllText(Path.Combine(target, file));
        Assert.Contains("picks", exported);
        Assert.DoesNotContain("Please select", exported);
    }

    [Fact]
    public void Form_json_of_a_list_box_that_allows_several_selections_with_one_selected_exports_its_value()
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), "/V (Banana) /I [1]");
        string target = workspace.PathOf("form");

        JsonObject result = Extract(input, "form-json", target);

        Assert.Equal([("form.json", "document")], Items(result));
        Assert.Contains("Banana", File.ReadAllText(Path.Combine(target, "form.json")));
    }

    [Theory]
    [InlineData("images")]
    [InlineData("attachments")]
    [InlineData("form-json")]
    [InlineData("form-fdf")]
    [InlineData("form-xfdf")]
    public void Nothing_to_extract_publishes_an_empty_directory(string what)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Only text");
        string target = workspace.PathOf("out");

        JsonObject result = Extract(input, what, target);

        Assert.Empty(result["items"]!.AsArray());
        Assert.Empty(result["outputs"]!.AsArray());
        Assert.True(Directory.Exists(target));
        Assert.Empty(Directory.GetFileSystemEntries(target));
    }

    [Fact]
    public void Extract_from_an_encrypted_document_takes_its_password()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha")], password.Value, document =>
            document.EmbeddedFiles.Add(new FileSpecification(new MemoryStream(Engine.AttachmentBytes), "notes.txt")));
        string target = workspace.PathOf("out");

        Expect.Failure(Cli.Run("pdf", "extract", input, "--what", "attachments", "--out-dir", target), "PASSWORD_REQUIRED", 3);
        Expect.Success(Cli.Run("pdf", "extract", input, "--what", "attachments", "--password-env", password.Name, "--out-dir", target));

        Assert.Equal(Engine.AttachmentBytes, File.ReadAllBytes(Path.Combine(target, "attachment-1.txt")));
    }

    private static JsonObject Extract(string input, string what, string target) =>
        Expect.Success(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target));

    private static (string File, string At)[] Items(JsonObject result) =>
        [.. Cli.Objects(result["items"]).Select(item => ((string)item["file"]!, (string)item["at"]!))];

    /// <summary>
    /// One page with the text field "name" (value "Ann") and the list box "picks", which allows several selections
    /// (the MultiSelect bit of /Ff) among Apple, Banana and Cherry; <paramref name="selection"/> holds its /V and /I.
    /// Other <paramref name="options"/> and <paramref name="flags"/> make another choice field; objects 6 and 7 are the strings A and B.
    /// </summary>
    private static string Picks(string path, string selection, string options = "[(Apple) (Banana) (Cherry)]", int flags = MultiSelect) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R] >>")
        .Object(4, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann) /Rect [72 700 272 720] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(5, $"<< /Type /Annot /Subtype /Widget /FT /Ch /Ff {flags} /T (picks) /Opt {options} {selection} /Rect [72 560 272 640] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(6, "(A)")
        .Object(7, "(B)")
        .Save(path);

    private const int MultiSelect = 1 << 21;

    private const int Combo = 1 << 17;
}

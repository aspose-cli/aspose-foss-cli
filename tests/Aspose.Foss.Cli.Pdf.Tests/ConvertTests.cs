using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public partial class ConvertTests
{
    private const string FirstLine = "Alpha line";
    private const string SecondLine = "Beta line";

    public static TheoryData<string, string> Conversions => new(
        from input in new[] { "pdf", "txt" }
        from target in new[] { "pdf", "html", "txt", "tiff", "pdfa-1b", "pdfa-2b", "pdfa-3b", "md", "svg" }
        select (input, target));

    [Theory]
    [MemberData(nameof(Conversions))]
    public void Every_input_converts_to_every_target(string input, string target)
    {
        using var workspace = new Workspace();
        // The pdf has two pages; the text file is short enough for one.
        (string file, int pages) = input == "pdf"
            ? (Engine.Make(workspace.PathOf("in.pdf"), FirstLine, SecondLine), 2)
            : (workspace.Write("in.txt", $"{FirstLine}\n{SecondLine}\n"), 1);
        bool fileSet = target is "md" or "svg";
        string output = workspace.PathOf(fileSet ? "out" : "out" + Extension(target));

        JsonObject result = Expect.Success(Cli.Run("pdf", "convert", file, "--to", target, fileSet ? "--out-dir" : "--out", output));

        Assert.Equal(target, (string?)result["format"]);
        PublishedSchema.AssertResultSatisfies(Cli.Run, "pdf/convert", result);
        switch (target)
        {
            case "pdf":
                Assert.Equal(pages, Engine.PageTexts(output).Length);
                Assert.Contains(FirstLine, string.Join('\n', Engine.PageTexts(output)));
                break;
            case "html":
                AssertSelfContainedHtml(output);
                break;
            case "txt":
                byte[] bytes = File.ReadAllBytes(output);
                Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..], "the text has a byte order mark");
                Assert.Contains(SecondLine, new UTF8Encoding(false, true).GetString(bytes));
                break;
            case "tiff":
                Assert.Equal(pages, TiffFrames(output));
                break;
            case "md":
                string[] files = [.. Directory.GetFiles(output, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(output, path))];
                Assert.Contains("document.md", files);
                Assert.All(files.Where(name => name != "document.md"), name => Assert.StartsWith("resources" + Path.DirectorySeparatorChar, name));
                Assert.Contains(SecondLine, File.ReadAllText(Path.Combine(output, "document.md")));
                break;
            case "svg":
                string[] expected = [.. Enumerable.Range(1, pages).Select(number => number == 1 ? "document.svg" : $"document_{number}.svg")];
                Assert.Equal(expected, Directory.GetFiles(output).Select(Path.GetFileName).Order(StringComparer.Ordinal));
                Assert.All(expected, name => Assert.Equal("svg", XDocument.Load(Path.Combine(output, name)).Root!.Name.LocalName));
                break;
            default:
                Assert.Equal(pages, Engine.PageTexts(output).Length);
                JsonObject validation = Expect.Success(Cli.Run("pdf", "validate", output, "--profile", target));
                Assert.True((bool)validation["valid"]!, validation.ToJsonString());
                break;
        }

        string[] beside = [.. Directory.GetFileSystemEntries(workspace.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
        Assert.Equal(new[] { Path.GetFileName(file), Path.GetFileName(output) }.Order(StringComparer.Ordinal), beside);
    }

    [Theory]
    [InlineData("pdfa-1b")]
    [InlineData("pdfa-2b")]
    [InlineData("pdfa-3b")]
    public void A_signed_input_to_pdfa_is_ENGINE_ERROR_and_publishes_nothing(string target)
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("cert-secret");
        string certificate = workspace.Write("signer.pfx", Certificates.Pfx(password.Value));
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string signed = workspace.PathOf("signed.pdf");
        Expect.Success(Cli.Run("pdf", "sign", input, "--certificate", certificate, "--certificate-password-env", password.Name, "--out", signed));
        string output = workspace.PathOf("out.pdf");

        Expect.Failure(Cli.Run("pdf", "convert", signed, "--to", target, "--out", output), "ENGINE_ERROR", 6);

        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Only_pdf_keeps_the_password_of_an_encrypted_input()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("doc-secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec(FirstLine)], password.Value);
        string pdf = workspace.PathOf("out.pdf");
        string pdfa = workspace.PathOf("out-a.pdf");
        string txt = workspace.PathOf("out.txt");

        Expect.Success(Cli.Run("pdf", "convert", input, "--to", "pdf", "--password-env", password.Name, "--out", pdf));
        Expect.Success(Cli.Run("pdf", "convert", input, "--to", "pdfa-2b", "--password-env", password.Name, "--out", pdfa));
        Expect.Success(Cli.Run("pdf", "convert", input, "--to", "txt", "--password-env", password.Name, "--out", txt));

        Assert.False(Engine.OpensWithoutPassword(pdf));
        Assert.Equal([FirstLine], Engine.PageTexts(pdf, password.Value));
        Assert.True(Engine.OpensWithoutPassword(pdfa));
        using (var document = Engine.Open(pdfa))
        {
            Assert.False(document.IsEncrypted);
        }

        Assert.Contains(FirstLine, File.ReadAllText(txt));
    }

    [Fact]
    public void A_text_input_ignores_a_password_variable()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("unused");
        string input = workspace.Write("in.txt", FirstLine);
        string output = workspace.PathOf("out.pdf");

        Expect.Success(Cli.Run("pdf", "convert", input, "--to", "pdf", "--password-env", password.Name, "--out", output));

        Assert.True(Engine.OpensWithoutPassword(output));
    }

    [Theory]
    [InlineData("md", "--out", "out.md")]
    [InlineData("svg", "--out", "out.svg")]
    [InlineData("html", "--out-dir", "out")]
    public void A_file_set_takes_out_dir_and_a_single_file_takes_out(string target, string option, string name)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), FirstLine);

        Expect.Failure(Cli.Run("pdf", "convert", input, "--to", target, option, workspace.PathOf(name)), "OPTION_INVALID", 2);

        Assert.False(Path.Exists(workspace.PathOf(name)));
    }

    [Fact]
    public void Converting_a_zero_page_pdf_to_tiff_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string empty = workspace.PathOf("empty.pdf");
        Expect.Success(Cli.Run("pdf", "create", "--out", empty));
        string output = workspace.PathOf("out.tiff");

        Expect.Failure(Cli.Run("pdf", "convert", empty, "--to", "tiff", "--out", output), "FEATURE_UNSUPPORTED", 6);

        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    public static TheoryData<string, byte[]> InvalidTextBytes => new()
    {
        { "latin1", [0x43, 0x61, 0x66, 0xE9] },
        { "gbk", [0xBC, 0xBE, 0xB6, 0xC8] },
    };

    [Theory]
    [MemberData(nameof(InvalidTextBytes))]
    public void Converting_txt_with_invalid_utf8_bytes_to_pdf_is_OPTION_INVALID_and_writes_nothing(string name, byte[] bytes)
    {
        using var workspace = new Workspace();
        string input = workspace.Write($"{name}.txt", bytes);
        string output = workspace.PathOf("out.pdf");

        Expect.Failure(Cli.Run("pdf", "convert", input, "--to", "pdf", "--out", output), "OPTION_INVALID", 2);

        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("utf8")]
    [InlineData("utf16le-bom")]
    public void Converting_valid_utf8_or_utf16_le_bom_txt_to_pdf_preserves_unicode_text(string encoding)
    {
        using var workspace = new Workspace();
        // Latin accented characters are in every platform's default PDF font (no optional CJK font dependency on Linux CI).
        const string expected = "Café résumé naïve";
        byte[] bytes = encoding == "utf16le-bom"
            ? [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(expected)]
            : new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(expected);
        string input = workspace.Write($"{encoding}.txt", bytes);
        string output = workspace.PathOf("out.pdf");

        Expect.Success(Cli.Run("pdf", "convert", input, "--to", "pdf", "--out", output));
        JsonObject read = Expect.Success(Cli.Run("pdf", "read", output, "--at", "page/1"));

        string text = (string)Assert.Single(Cli.Objects(read["objects"]))["props"]!["text"]!;
        Assert.Contains("Café", text);
        Assert.Contains("résumé", text);
        Assert.Contains("naïve", text);
        Assert.DoesNotContain('?', text);
        Assert.DoesNotContain('\uFFFD', text);
    }

    private static string Extension(string target) => target switch
    {
        "tiff" => ".tiff",
        "html" => ".html",
        "txt" => ".txt",
        _ => ".pdf",
    };

    /// <summary>One file that refers to nothing outside itself: every src, href and url() is inline data or a fragment.</summary>
    private static void AssertSelfContainedHtml(string path)
    {
        string html = File.ReadAllText(path);
        Assert.Contains(SecondLine, html);
        string[] references = [.. Reference().Matches(html).Select(match => match.Groups["value"].Value.Trim().Trim('"', '\''))];
        Assert.All(references, reference => Assert.True(
            reference.Length == 0 || reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || reference.StartsWith('#'),
            $"the html refers to {reference}"));
        Assert.DoesNotContain("@import", html, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("""(?:\b(?:src|href|srcset|xlink:href)\s*=\s*(?<value>"[^"]*"|'[^']*'))|(?:url\((?<value>[^)]*)\))""", RegexOptions.IgnoreCase)]
    private static partial Regex Reference();

    /// <summary>The number of images in a TIFF file, from its chain of image file directories.</summary>
    private static int TiffFrames(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        bool little = bytes is [(byte)'I', (byte)'I', 42, 0, ..];
        Assert.True(little || bytes is [(byte)'M', (byte)'M', 0, 42, ..], $"{path} is not a TIFF");
        uint Read32(int at) => little ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at)) : BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(at));
        int Read16(int at) => little ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at)) : BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(at));
        int frames = 0;
        for (uint directory = Read32(4); directory != 0; directory = Read32((int)directory + 2 + (12 * Read16((int)directory))))
        {
            frames++;
        }

        return frames;
    }
}

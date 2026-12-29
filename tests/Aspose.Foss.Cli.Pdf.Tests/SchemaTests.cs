using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class SchemaTests
{
    [Fact]
    public void The_listing_shows_the_eleven_commands_and_a_document_for_each_plus_ops()
    {
        JsonObject listing = Expect.Success(Cli.Run("schema"));

        JsonNode product = Assert.Single(listing["products"]!.AsArray(), item => (string?)item!["id"] == "pdf")!;
        Assert.Equal("Aspose.PDF.FOSS", (string?)product["engine"]);
        string[] commands = ["convert", "create", "edit", "extract", "merge", "read", "render", "search", "sign", "split", "validate"];
        Assert.Equal(commands, Cli.Names(product["commands"]).Order(StringComparer.Ordinal));
        Assert.Equal([.. commands.Append("ops").Order(StringComparer.Ordinal).Select(name => "pdf/" + name)], Expect.Strings(product["documents"]));
    }

    [Fact]
    public void Render_takes_a_pdf_a_png_or_jpeg_format_a_dpi_from_72_to_600_pages_and_a_password_and_writes_a_directory()
    {
        JsonObject render = Expect.Success(Cli.Run("schema", "pdf/render"));

        Assert.Equal("directory", (string?)render["output"]);
        Assert.Equal(["dpi", "file", "pages", "password", "to"], Cli.Names(render["parameters"]).Order(StringComparer.Ordinal));
        JsonObject file = Parameter(render, "file");
        Assert.Equal(("inputFile", true, true), ((string?)file["kind"], (bool?)file["positional"], (bool?)file["required"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "pdf", "extensions": [".pdf"]}]"""), file["formats"]), file.ToJsonString());
        JsonObject to = Parameter(render, "to");
        Assert.Equal(("format", true), ((string?)to["kind"], (bool?)to["required"]));
        Assert.Equal(["jpeg", "png"], Cli.Objects(to["formats"]).Select(format => (string)format["id"]!).Order(StringComparer.Ordinal));
        JsonObject dpi = Parameter(render, "dpi");
        Assert.Equal(("integer", 72.0, 600.0, 150), ((string?)dpi["kind"], (double)dpi["min"]!, (double)dpi["max"]!, (int)dpi["default"]!));
        Assert.Equal("text", (string?)Parameter(render, "pages")["kind"]);
        Assert.Equal(("secret", "--password-env"), ((string?)Parameter(render, "password")["kind"], (string?)Parameter(render, "password")["option"]));
    }

    [Fact]
    public void Merge_takes_one_repeatable_positional_pdf_input_named_file_and_writes_a_file()
    {
        JsonObject merge = Expect.Success(Cli.Run("schema", "pdf/merge"));

        Assert.Equal("file", (string?)merge["output"]);
        JsonObject input = Assert.Single(Cli.Objects(merge["parameters"]));
        Assert.Equal("file", (string?)input["name"]);
        Assert.Equal(("inputFile", true, true, true), ((string?)input["kind"], (bool?)input["positional"], (bool?)input["repeatable"], (bool?)input["required"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "pdf", "extensions": [".pdf"]}]"""), input["formats"]), input.ToJsonString());
    }

    [Theory]
    [InlineData("read", true)]
    [InlineData("search", true)]
    [InlineData("edit", true)]
    [InlineData("create", false)]
    public void The_table_commands_that_open_a_file_take_a_password_variable(string command, bool takesPassword)
    {
        JsonObject document = Expect.Success(Cli.Run("schema", "pdf/" + command));

        JsonObject? password = Cli.Objects(document["parameters"]).SingleOrDefault(parameter => (string?)parameter["name"] == "password");
        Assert.Equal(takesPassword, password is not null);
        if (password is not null)
        {
            Assert.Equal(("secret", "--password-env"), ((string?)password["kind"], (string?)password["option"]));
        }
    }

    [Theory]
    [InlineData("split", "directory", "--pages,--password-env,<file>")]
    [InlineData("extract", "directory", "--password-env,--what,<file>")]
    [InlineData("sign", "file", "--certificate,--certificate-password-env,--contact,--location,--page,--password-env,--reason,--rect,<file>")]
    [InlineData("validate", "none", "--password-env,--profile,<file>")]
    [InlineData("convert", "fileOrDirectory", "--password-env,--to,<file>")]
    public void Each_command_of_the_second_milestone_takes_the_options_the_contract_names(string command, string output, string options)
    {
        JsonObject document = Expect.Success(Cli.Run("schema", "pdf/" + command));

        Assert.Equal(output, (string?)document["output"]);
        Assert.Equal(options.Split(','), Cli.Objects(document["parameters"]).Select(parameter => (string)parameter["option"]!).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("extract", "what", "attachments,form-fdf,form-json,form-xfdf,images")]
    [InlineData("validate", "profile", "pdfa-1b,pdfa-2b,pdfa-3b")]
    public void A_choice_offers_exactly_the_values_the_contract_names(string command, string parameter, string choices)
    {
        JsonObject document = Expect.Success(Cli.Run("schema", "pdf/" + command));

        Assert.Equal(choices.Split(','), Expect.Strings(Parameter(document, parameter)["choices"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Convert_reads_pdf_and_txt_and_writes_md_and_svg_as_file_sets()
    {
        JsonObject convert = Expect.Success(Cli.Run("schema", "pdf/convert"));

        Assert.Equal(["pdf", "txt"], Cli.Objects(Parameter(convert, "file")["formats"]).Select(format => (string)format["id"]!));
        JsonObject[] targets = Cli.Objects(Parameter(convert, "to")["formats"]);
        Assert.Equal(
            ["html", "md", "pdf", "pdfa-1b", "pdfa-2b", "pdfa-3b", "svg", "tiff", "txt"],
            targets.Select(format => (string)format["id"]!).Order(StringComparer.Ordinal));
        Assert.Equal(["md", "svg"], targets.Where(format => Flag(format, "fileSet")).Select(format => (string)format["id"]!).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Sign_takes_a_pfx_or_p12_certificate_and_a_page_from_1_defaulting_to_1()
    {
        JsonObject sign = Expect.Success(Cli.Run("schema", "pdf/sign"));

        JsonObject certificate = Parameter(sign, "certificate");
        Assert.Equal(("inputFile", true), ((string?)certificate["kind"], Flag(certificate, "required")));
        Assert.Equal([".p12", ".pfx"], Cli.Objects(certificate["formats"]).SelectMany(format => Expect.Strings(format["extensions"])).Order(StringComparer.Ordinal));
        JsonObject page = Parameter(sign, "page");
        Assert.Equal(("integer", 1, 1), ((string?)page["kind"], (int)page["min"]!, (int)page["default"]!));
    }

    [Fact]
    public void Split_takes_a_required_repeatable_page_list()
    {
        JsonObject pages = Parameter(Expect.Success(Cli.Run("schema", "pdf/split")), "pages");

        Assert.Equal(("text", true, true), ((string?)pages["kind"], Flag(pages, "required"), Flag(pages, "repeatable")));
    }

    [Theory]
    [InlineData("split")]
    [InlineData("render")]
    public void Pages_parameter_help_notes_ascending_order(string command)
    {
        JsonObject pages = Parameter(Expect.Success(Cli.Run("schema", "pdf/" + command)), "pages");

        Assert.Contains("ascending", (string?)pages["help"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_and_convert_publish_output_options_and_written_formats()
    {
        JsonObject create = Expect.Success(Cli.Run("schema", "pdf/create"));
        Assert.Equal("file", (string?)create["output"]);
        Assert.Equal(
            [("--out", "text", true), ("--overwrite", "flag", false)],
            Cli.Objects(create["outputOptions"]).Select(option => ((string)option["option"]!, (string)option["kind"]!, Flag(option, "required"))));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "pdf", "extensions": [".pdf"]}]"""), create["writes"]), create.ToJsonString());

        JsonObject convert = Expect.Success(Cli.Run("schema", "pdf/convert"));
        Assert.Equal("fileOrDirectory", (string?)convert["output"]);
        Assert.Equal(
            [("--out", "text", false), ("--overwrite", "flag", false), ("--out-dir", "text", false)],
            Cli.Objects(convert["outputOptions"]).Select(option => ((string)option["option"]!, (string)option["kind"]!, Flag(option, "required"))));
        Assert.False(convert.ContainsKey("writes"));
        string[] parameterOptions = [.. Cli.Objects(convert["parameters"]).Select(parameter => (string)parameter["option"]!)];
        Assert.DoesNotContain("--out", parameterOptions);
        Assert.DoesNotContain("--overwrite", parameterOptions);
        Assert.DoesNotContain("--out-dir", parameterOptions);
    }

    private static JsonObject Parameter(JsonObject document, string name) =>
        Assert.Single(Cli.Objects(document["parameters"]), parameter => (string?)parameter["name"] == name);

    /// <summary>The CLI writes a boolean only when it is true.</summary>
    private static bool Flag(JsonObject entry, string name) => entry.ContainsKey(name) && (bool)entry[name]!;
}

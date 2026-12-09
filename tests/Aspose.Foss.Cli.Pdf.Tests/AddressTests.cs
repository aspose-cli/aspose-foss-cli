using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class AddressTests
{
    // One past the largest 32-bit and one past the largest 64-bit integer.
    private static readonly string[] Huge = ["2147483648", "9223372036854775808"];

    // Every kind named by position, in the rich document, with N for the position.
    private static readonly string[] Deletable = ["page/N", "page/1/annotation/N", "bookmark/N", "bookmark/1/bookmark/N"];

    public static TheoryData<string> ReadForms => [.. Deletable.Append("attachment/N").SelectMany(form => Huge.Select(number => form.Replace("N", number)))];

    public static TheoryData<string> DeleteForms => [.. Deletable.SelectMany(form => Huge.Select(number => form.Replace("N", number)))];

    [Theory]
    [MemberData(nameof(ReadForms))]
    public void A_position_of_any_length_in_at_is_well_formed_and_not_found(string at)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));

        Expect.Failure(Cli.Run("pdf", "read", input, "--at", at), "ADDRESS_NOT_FOUND", 4);
    }

    [Theory]
    [MemberData(nameof(DeleteForms))]
    public void A_position_of_any_length_in_an_operation_is_well_formed_and_not_found(string at)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"set": "document", "props": {"title": "T"}}, {"delete": "{{{at}}}"}]}""", "--out", output),
            "ADDRESS_NOT_FOUND",
            4);

        Assert.Equal((1, at), ((int)error["details"]!["index"]!, (string?)error["details"]!["at"]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_field_named_with_a_line_break_is_listed_at_an_address_that_reads_it_back()
    {
        using var workspace = new Workspace();
        string input = new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R] >>")
            .Object(4, @"<< /Type /Annot /Subtype /Widget /FT /Tx /T (First\nLast) /V (Ann) /Rect [72 700 272 720] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
            .Save(workspace.PathOf("in.pdf"));
        Assert.Equal(["First\nLast"], Engine.FieldNames(input));

        JsonObject listed = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", input, "--kind", "field"))["objects"]));
        string at = (string)listed["at"]!;
        JsonObject found = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", input, "--at", at))["objects"]));

        Assert.Equal("field/First\nLast", at);
        Assert.Equal(at, (string?)found["at"]);
        Assert.Equal("Ann", (string?)found["props"]!["value"]);
    }

    [Fact]
    public void A_bookmark_has_one_address_form_at_the_top_and_one_below_any_bookmark()
    {
        JsonNode bookmark = Assert.Single(Expect.Success(Cli.Run("schema", "pdf/ops"))["kinds"]!.AsArray(), kind => (string?)kind!["name"] == "bookmark")!;

        Assert.Equal(["bookmark/<ordinal>", "{bookmark}/bookmark/<ordinal>"], Expect.Strings(bookmark["addresses"]).Order(StringComparer.Ordinal));
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ValidateTests
{
    [Theory]
    [InlineData("pdfa-1b")]
    [InlineData("pdfa-2b")]
    [InlineData("pdfa-3b")]
    public void A_document_that_does_not_conform_is_a_result_with_valid_false_and_the_engines_log(string profile)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        PdfFormat format = profile switch { "pdfa-1b" => PdfFormat.PDF_A_1B, "pdfa-2b" => PdfFormat.PDF_A_2B, _ => PdfFormat.PDF_A_3B };
        bool engine;
        using (Document document = Engine.Open(input))
        {
            engine = document.Validate(Stream.Null, format);
        }

        CliRun run = Cli.Run("pdf", "validate", input, "--profile", profile);

        JsonObject result = Expect.Success(run);
        Assert.False(engine, "the fixture must not conform, as the engine itself judges it");
        Assert.Equal((profile, false), ((string?)result["profile"], (bool)result["valid"]!));
        Assert.False(string.IsNullOrEmpty((string?)result["log"]), result.ToJsonString());
        Assert.False(result.ContainsKey("output"));
    }

    [Fact]
    public void A_profile_it_lacks_is_OPTION_INVALID_naming_the_three()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "validate", input, "--profile", "pdfa-4"), "OPTION_INVALID", 2);

        Assert.Equal(["pdfa-1b", "pdfa-2b", "pdfa-3b"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }
}

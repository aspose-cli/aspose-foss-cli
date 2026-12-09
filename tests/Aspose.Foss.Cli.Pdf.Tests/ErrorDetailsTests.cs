using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ErrorDetailsTests
{
    // --page declares a lower bound only.
    [Fact]
    public void A_sign_page_below_1_is_OPTION_INVALID_giving_the_lower_bound_and_nothing_for_the_upper()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string certificate = workspace.Write("signer.pfx", Certificates.Pfx(null));

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "sign", input, "--certificate", certificate, "--page", "0", "--out", workspace.PathOf("out.pdf")),
            "OPTION_INVALID",
            2);

        JsonObject details = error["details"]!.AsObject();
        Assert.Equal(["min", "requested"], details.Select(fact => fact.Key).Order(StringComparer.Ordinal));
        Assert.Equal(1, (double)details["min"]!);
    }

    [Fact]
    public void A_pattern_that_is_no_regular_expression_is_OPTION_INVALID_with_no_details()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "search", input, "--pattern", "(", "--regex"), "OPTION_INVALID", 2);

        Assert.False(error.ContainsKey("details"), error.ToJsonString());
    }
}

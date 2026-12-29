using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ResultSchemaTests
{
    public static TheoryData<string> Runs => [
        "read", "read signed", "read with next", "search", "search with next", "create", "edit", "edit with a warning", "render", "merge", "split",
        "extract images", "extract attachments", "extract nothing", "sign", "validate", "convert to a file", "convert to a directory"];

    [Fact]
    public void Every_declared_pdf_command_is_covered() =>
        PublishedSchema.AssertAllCommandsCovered(Cli.Run, "pdf", Runs.Select(row => row.Data.Split(' ')[0]));

    [Theory]
    [MemberData(nameof(Runs))]
    public void A_successful_result_satisfies_the_result_schema_its_command_publishes(string run)
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("cert-secret");
        string rich = Engine.Rich(workspace.PathOf("rich.pdf"));
        string certificate = workspace.Write("signer.pfx", Certificates.Pfx(password.Value));
        string[] sign = ["pdf", "sign", rich, "--certificate", certificate, "--certificate-password-env", password.Name, "--reason", "R"];
        string output = workspace.PathOf("out");

        string[] args = run switch
        {
            "read" => ["pdf", "read", rich],
            "read signed" => ["pdf", "read", SignedCopy(sign, workspace)],
            "read with next" => ["pdf", "read", rich, "--limit", "2"],
            "search" => ["pdf", "search", rich, "--pattern", "page"],
            "search with next" => ["pdf", "search", rich, "--pattern", "page", "--limit", "1"],
            "create" => ["pdf", "create", "--ops", """{"ops": [{"add": "page", "in": "document"}]}""", "--out", output + ".pdf"],
            "edit" => ["pdf", "edit", rich, "--ops", """{"ops": [{"set": "document", "props": {"title": "T"}}, {"delete": "page/2"}, {"do": "decrypt"}]}""", "--out", output + ".pdf"],
            "edit with a warning" => ["pdf", "edit", SignedCopy(sign, workspace), "--ops", """{"ops": [{"set": "document", "props": {"title": "T"}}]}""", "--out", output + ".pdf"],
            "render" => ["pdf", "render", rich, "--to", "png", "--dpi", "72", "--out-dir", output],
            "merge" => ["pdf", "merge", rich, rich, "--out", output + ".pdf"],
            "split" => ["pdf", "split", rich, "--pages", "1", "--pages", "2", "--out-dir", output],
            "extract images" => ["pdf", "extract", Samples.Pictures(workspace.PathOf("pictures.pdf")), "--what", "images", "--out-dir", output],
            "extract attachments" => ["pdf", "extract", rich, "--what", "attachments", "--out-dir", output],
            "extract nothing" => ["pdf", "extract", Engine.Make(workspace.PathOf("plain.pdf"), "Plain"), "--what", "form-xfdf", "--out-dir", output],
            "sign" => [.. sign, "--out", output + ".pdf"],
            "validate" => ["pdf", "validate", rich, "--profile", "pdfa-2b"],
            "convert to a file" => ["pdf", "convert", rich, "--to", "pdfa-2b", "--out", output + ".pdf"],
            _ => ["pdf", "convert", rich, "--to", "svg", "--out-dir", output],
        };

        JsonObject result = Expect.Success(Cli.Run(args));

        PublishedSchema.AssertResultSatisfies(Cli.Run, "pdf/" + args[1], result);
        PublishedSchema.AssertPropsSatisfyOps(Cli.Run, "pdf", result);
        Assert.Equal(run.EndsWith("with next", StringComparison.Ordinal), result.ContainsKey("next"));
        Assert.Equal(run == "edit with a warning", result.ContainsKey("warnings"));
    }

    private static string SignedCopy(string[] sign, Workspace workspace)
    {
        string signed = workspace.PathOf("signed.pdf");
        Expect.Success(Cli.Run([.. sign, "--out", signed]));
        return signed;
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// Every command, run by the real executable on a document whose every way out points at a canary:
// none may follow a reference the document makes (plan.md section 6).
public class CanaryTests
{
    private static readonly string[] Targets = ["pdf", "html", "txt", "tiff", "pdfa-1b", "pdfa-2b", "pdfa-3b", "md", "svg"];

    public static TheoryData<string> Commands => [
        "read", "search", "render", "merge", "split", "sign", "validate", "edit", "edit insert_pages", "create insert_pages",
        "extract images", "extract attachments", "extract form-json", "extract form-fdf", "extract form-xfdf",
        .. Targets.Select(target => "convert " + target)];

    [Fact]
    public void The_document_really_refers_to_the_canaries()
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "canary.pdf");
        string document = Samples.Referencing(workspace.PathOf("document.pdf"), canaries);

        JsonObject result = Cli.Success(RealCli.Run("pdf", "read", document));

        string text = result.ToJsonString();
        Assert.Contains(Cli.Objects(result["objects"]), item => (string?)item["props"]!["uri"] == canaries.Url);
        Assert.Contains("Canary page", text);
        Assert.Contains(Cli.Objects(result["objects"]), item => (string?)item["kind"] == "attachment");
        canaries.AssertUntouched();
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void A_command_follows_no_reference_the_document_makes(string command)
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "canary.pdf");
        using var password = new PasswordVariable("cert-secret");
        string document = Samples.Referencing(workspace.PathOf("document.pdf"), canaries);
        string plain = Engine.Make(workspace.PathOf("plain.pdf"), "Plain");
        string output = workspace.PathOf("output");
        string[] words = command.Split(' ');

        string[] args = words[0] switch
        {
            "read" => ["pdf", "read", document],
            "search" => ["pdf", "search", document, "--pattern", "Canary"],
            "render" => ["pdf", "render", document, "--to", "png", "--out-dir", output],
            "merge" => ["pdf", "merge", plain, document, "--out", output + ".pdf"],
            "split" => ["pdf", "split", document, "--pages", "1", "--out-dir", output],
            "sign" => ["pdf", "sign", document, "--certificate", Engine.Certificate(workspace.PathOf("signer.pfx"), password.Value),
                "--certificate-password-env", password.Name, "--rect", "10 10 100 50", "--out", output + ".pdf"],
            "validate" => ["pdf", "validate", document, "--profile", "pdfa-1b"],
            "edit" when words.Length == 1 => ["pdf", "edit", document, "--ops", """{"ops": [{"set": "document", "props": {"title": "Edited"}}]}""", "--out", output + ".pdf"],
            "edit" => ["pdf", "edit", plain, "--ops", InsertPages(document), "--out", output + ".pdf"],
            "create" => ["pdf", "create", "--ops", InsertPages(document), "--out", output + ".pdf"],
            "extract" => ["pdf", "extract", document, "--what", words[1], "--out-dir", output],
            _ => Convert(document, words[1], output),
        };
        CliRun run = RealCli.Run(args);

        canaries.AssertUntouched();
        AssertRanOrWasRefusedByContract(run, command);
    }

    [Theory]
    [MemberData(nameof(TextTargets))]
    public void Converting_a_text_that_names_paths_and_addresses_follows_none_of_them(string target)
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "canary.png");
        string[] references = [canaries.Url, canaries.Sibling, canaries.Outside, .. canaries.Unc is null ? [] : new[] { canaries.Unc }];
        string text = string.Join('\n', references.SelectMany(reference => new[]
        {
            reference,
            new Uri(reference).AbsoluteUri,
            $"<img src=\"{reference}\">",
            $"![picture]({reference})",
            $"<link rel=\"stylesheet\" href=\"{reference}\">",
            $"@import url({reference});",
        }));
        string input = workspace.Write("notes.txt", text);

        CliRun run = RealCli.Run(Convert(input, target, workspace.PathOf("output")));

        canaries.AssertUntouched();
        Assert.True(run.ExitCode == 0, run.ToString());
    }

    public static TheoryData<string> TextTargets => [.. Targets];

    private static string[] Convert(string input, string target, string output) => target is "md" or "svg"
        ? ["pdf", "convert", input, "--to", target, "--out-dir", output]
        : ["pdf", "convert", input, "--to", target, "--out", output + (target == "tiff" ? ".tiff" : target is "html" or "txt" ? "." + target : ".pdf")];

    private static string InsertPages(string source) => $$$"""{"ops": [{"do": "insert_pages", "args": {"source": {{{Cli.Json(source)}}}}}]}""";

    /// <summary>
    /// A run must do its work, or the test would pass by failing early. Two refusals are the contract's:
    /// a PDF/A conversion of a document it cannot make conform, and an attachment whose bytes are not in
    /// the document ("有一处导不出来，整个命令是 ENGINE_ERROR").
    /// </summary>
    private static void AssertRanOrWasRefusedByContract(CliRun run, string command) => Assert.True(
        run.ExitCode == 0
            || ((command.StartsWith("convert pdfa-", StringComparison.Ordinal) || command == "extract attachments") && (string?)run.Error["code"] == "ENGINE_ERROR"),
        run.ToString());
}

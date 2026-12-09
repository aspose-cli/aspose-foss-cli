using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class PageListTests
{
    // Opening either file fails, so only a refusal made before the open is OPTION_INVALID.
    [Theory]
    [InlineData("render", "corrupt")]
    [InlineData("render", "encrypted")]
    [InlineData("split", "corrupt")]
    [InlineData("split", "encrypted")]
    public void A_malformed_page_list_is_OPTION_INVALID_before_the_file_is_opened(string command, string file)
    {
        using var workspace = new Workspace();
        string input = file == "corrupt"
            ? workspace.Write("in.pdf", "This is plain text, not a PDF document.")
            : Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("One")], password: "secret");
        string pages = workspace.PathOf("pages");
        string[] args = command == "render"
            ? ["pdf", "render", input, "--to", "png", "--pages", "3-1", "--out-dir", pages]
            : ["pdf", "split", input, "--pages", "3-1", "--out-dir", pages];

        Expect.Failure(Cli.Run(args), "OPTION_INVALID", 2);

        Assert.False(Directory.Exists(pages));
    }
}

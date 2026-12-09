using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class CorruptFileTests
{
    [Theory]
    [InlineData("read")]
    [InlineData("search")]
    [InlineData("edit")]
    [InlineData("render")]
    [InlineData("merge")]
    public void A_file_that_is_not_a_pdf_is_FILE_CORRUPT(string command)
    {
        using var workspace = new Workspace();
        string broken = workspace.Write("broken.pdf", "This is plain text, not a PDF document.");
        string good = Engine.Make(workspace.PathOf("good.pdf"), "Alpha");

        string[] args = command switch
        {
            "read" => ["pdf", "read", broken],
            "search" => ["pdf", "search", broken, "--pattern", "plain"],
            "edit" => ["pdf", "edit", broken, "--ops", """{"ops": [{"set": "document", "props": {"title": "x"}}]}""", "--out", workspace.PathOf("out.pdf")],
            "render" => ["pdf", "render", broken, "--to", "png", "--out-dir", workspace.PathOf("pages")],
            _ => ["pdf", "merge", good, broken, "--out", workspace.PathOf("out.pdf")],
        };

        Expect.Failure(Cli.Run(args), "FILE_CORRUPT", 3);
        Assert.False(File.Exists(workspace.PathOf("out.pdf")));
        Assert.False(Directory.Exists(workspace.PathOf("pages")));
    }
}

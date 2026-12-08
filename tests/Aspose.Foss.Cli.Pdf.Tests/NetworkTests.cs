using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Annotations;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class NetworkTests
{
    [Theory]
    [InlineData("read")]
    [InlineData("search")]
    [InlineData("render")]
    public void A_document_that_names_a_web_address_is_handled_without_connecting_to_it(string command)
    {
        using var workspace = new Workspace();
        using var listener = new LoopbackListener();
        string file = LinkedDocument(workspace.PathOf("linked.pdf"), listener.Url);

        string[] args = command switch
        {
            "read" => ["pdf", "read", file],
            "search" => ["pdf", "search", file, "--pattern", "Visit"],
            _ => ["pdf", "render", file, "--to", "png", "--out-dir", workspace.PathOf("pages")],
        };
        Cli.Success(Cli.Run(args));

        Assert.Equal(0, listener.Connections);
    }

    /// <summary>A page whose text is covered by a link to the address, and a document that opens the address when it is opened.</summary>
    private static string LinkedDocument(string path, string url) => Engine.Make(path, [new PageSpec("Visit the site")], also: document =>
    {
        Page page = document.Pages[1];
        page.Annotations.Add(new LinkAnnotation(page, new Rectangle(50, 650, 400, 720)) { Action = new GoToURIAction(url + "link") });
        document.OpenAction = new GoToURIAction(url + "open");
    });
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// Merge takes many inputs and no password, so a caller must hear which one it could not open.
public class MergeInputErrorTests
{
    [Theory]
    [InlineData("encrypted", "PASSWORD_REQUIRED")]
    [InlineData("damaged", "FILE_CORRUPT")]
    public void Merge_names_the_input_it_cannot_open_in_details_path_and_writes_nothing(string second, string code)
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one");
        string unopenable = second == "encrypted"
            ? Engine.Make(workspace.PathOf("b.pdf"), [new PageSpec("B one")], "secret")
            : workspace.Write("b.pdf", "This is plain text, not a PDF document.");
        string third = Engine.Make(workspace.PathOf("c.pdf"), "C one");
        string target = workspace.PathOf("merged.pdf");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "merge", first, unopenable, third, "--out", target), code, 3);

        Assert.Equal(unopenable, (string?)error["details"]?["path"]);
        Assert.False(File.Exists(target));
    }
}

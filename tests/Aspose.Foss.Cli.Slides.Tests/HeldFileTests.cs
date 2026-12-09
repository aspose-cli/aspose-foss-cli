using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

public class HeldFileTests
{
    // The edit reads its input and the picture its add names.
    [Theory]
    [InlineData("deck.pptx")]
    [InlineData("logo.png")]
    public void A_file_another_program_holds_open_for_writing_is_FILE_ACCESS_DENIED_in_the_system_s_words(string held)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to open a file that another program holds open for writing.");
        }

        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string logo = workspace.Write("logo.png", Png.Red(4, 4));
        string output = workspace.PathOf("out.pptx");
        string ops = $$$"""
            {"ops": [{"set": "slide/1", "props": {"name": "Changed"}},
                     {"add": "pictureFrame", "in": "slide/1", "args": {"image": {{{System.Text.Json.JsonSerializer.Serialize(logo)}}}, "x": 10, "y": 10, "width": 40, "height": 40}}]}
            """;
        CliRun run;
        using (new FileStream(workspace.PathOf(held), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            run = Slides.Run("slides", "edit", deck, "--ops", ops, "--out", output);
        }

        JsonObject error = Expect.Failure(run, "FILE_ACCESS_DENIED", 3);
        Assert.False(string.IsNullOrWhiteSpace((string?)error["details"]?["os"]), error.ToJsonString());
        Assert.Equal(held == "logo.png" ? 1 : null, (int?)error["details"]?["index"]);
        Assert.False(File.Exists(output));
    }
}

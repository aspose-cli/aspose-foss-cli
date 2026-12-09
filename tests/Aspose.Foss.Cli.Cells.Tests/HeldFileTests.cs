using System.Text.Json;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class HeldFileTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    // A read reads its book; a create reads the picture its add names.
    [Theory]
    [InlineData("book")]
    [InlineData("picture")]
    public void A_file_another_program_holds_open_for_writing_is_FILE_ACCESS_DENIED_in_the_system_s_words(string held)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to open a file that another program holds open for writing.");
        }

        string book = RichBook.Write(workspace.PathOf("rich.xlsx"));
        string picture = workspace.Write("picture.png", Png.Red(2, 3));
        string output = workspace.PathOf("new.xlsx");
        CliRun run;
        using (new FileStream(held == "book" ? book : picture, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            run = held == "book"
                ? Cli.Run("cells", "read", book)
                : Cli.Run("cells", "create", "--ops", Cli.OpsDocument(
                    """{"set": "sheet/Sheet1/cell/A1", "props": {"value": 1}}""",
                    $$$"""{"add": "picture", "in": "sheet/Sheet1", "args": {"image": {{{JsonSerializer.Serialize(picture)}}}, "area": "C3:D4"}}"""), "--out", output);
        }

        Assert.True(run.ExitCode == 3 && (string?)run.Error["code"] == "FILE_ACCESS_DENIED", $"expected FILE_ACCESS_DENIED with exit code 3; {run}");
        Assert.False(string.IsNullOrWhiteSpace((string?)run.Error["details"]?["os"]), run.Error.ToJsonString());
        Assert.Equal(held == "picture" ? 1 : null, (int?)run.Error["details"]?["index"]);
        Assert.False(File.Exists(output));
    }
}

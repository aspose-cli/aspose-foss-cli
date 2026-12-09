using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class HeldFileTests
{
    // Another program writing the file lets others open it too, so only the host's own refusal to read
    // a file that is being written keeps a half-written input out.
    [Theory]
    [InlineData("take")]
    [InlineData("admit")]
    public void A_file_another_program_holds_open_for_writing_is_FILE_ACCESS_DENIED_in_the_system_s_words(string command)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to open a file that another program holds open for writing.");
        }

        using var workspace = new Workspace();
        string path = workspace.Write("held.txt", "a");
        CliRun run;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            run = command == "take" ? Toy.Run("toy", "take", path) : Toy.Run("toy", "admit", "--path", path);
        }

        JsonObject error = Expect.Failure(run, "FILE_ACCESS_DENIED", 3);
        Assert.False(string.IsNullOrWhiteSpace((string?)error["details"]?["os"]), error.ToJsonString());
    }
}

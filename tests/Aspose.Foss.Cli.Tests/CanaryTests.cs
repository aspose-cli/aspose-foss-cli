using System.Net.Sockets;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Tests;

// Positive controls: a canary that did not notice an open would make every "nothing was read" test pass.
public class CanaryTests
{
    public static TheoryData<string> Files => OperatingSystem.IsWindows() ? ["sibling", "outside", "unc"] : ["sibling", "outside"];

    [Theory]
    [MemberData(nameof(Files))]
    public void A_file_canary_notices_an_open_by_this_process(string which)
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "picture.png");
        string path = which switch
        {
            "sibling" => canaries.Sibling,
            "outside" => canaries.Outside,
            _ => canaries.Unc!,
        };

        if (OperatingSystem.IsMacOS())
        {
            // macOS tracks file reads via atime; a bare open without reading does not update atime.
            using FileStream stream = File.OpenRead(path);
            _ = stream.ReadByte();
        }
        else
        {
            File.OpenHandle(path).Dispose();
        }

        // The pipe server sees the connection on a pool thread, which a loaded machine delays past its settle time.
        Assert.True(SpinWait.SpinUntil(() => canaries.Touched().Count > 0, TimeSpan.FromSeconds(5)));
        Assert.Equal([path], canaries.Touched());
    }

    [Fact]
    public void The_web_canary_notices_a_connection()
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "picture.png");
        var url = new Uri(canaries.Url);

        using (var client = new TcpClient())
        {
            client.Connect(url.Host, url.Port);
        }

        Assert.True(SpinWait.SpinUntil(() => canaries.Touched().Count > 0, TimeSpan.FromSeconds(5)));
        Assert.Equal([canaries.Url], canaries.Touched());
    }

    [Fact]
    public void File_canaries_notice_the_real_executable_opening_them_and_let_it_finish()
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "canary.pdf");

        CliRun sibling = RealCli.Run("pdf", "read", canaries.Sibling);
        CliRun outside = RealCli.Run("pdf", "read", canaries.Outside);

        Assert.Equal("FILE_CORRUPT", (string?)sibling.Error["code"]);
        Assert.Equal("FILE_CORRUPT", (string?)outside.Error["code"]);
        Assert.Equal([canaries.Sibling, canaries.Outside], canaries.Touched());
    }

    [Fact]
    public void Canaries_stay_silent_while_the_real_executable_works_beside_them_and_their_attributes_are_asked()
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "picture.png");
        string document = workspace.PathOf("document.pdf");

        CliRun create = RealCli.Run("pdf", "create", "--ops", """{"ops": [{"add": "page", "in": "document"}]}""", "--out", document);
        CliRun render = RealCli.Run("pdf", "render", document, "--to", "png", "--out-dir", workspace.PathOf("pages"));
        bool[] exist = [File.Exists(canaries.Sibling), File.Exists(canaries.Outside)];
        long length = new FileInfo(canaries.Sibling).Length;

        Assert.True(create.ExitCode == 0 && render.ExitCode == 0, $"{create}{Environment.NewLine}{render}");
        Assert.Equal([true, true], exist);
        Assert.Equal(6, length);
        canaries.AssertUntouched();
    }
}

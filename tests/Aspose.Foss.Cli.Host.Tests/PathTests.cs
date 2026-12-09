using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

// No process can pass a NUL on its command line, but an operation document can hold one, and the
// host is called in process.
public class PathTests
{
    [Theory]
    [InlineData("input file")]
    [InlineData("--out")]
    [InlineData("--out-dir")]
    [InlineData("json")]
    [InlineData("operation document")]
    public void A_path_holding_a_NUL_is_OPTION_INVALID_and_nothing_is_written(string given)
    {
        using var workspace = new Workspace();
        workspace.Write("a.txt", "a");
        string path = workspace.PathOf("a.txt\0.txt");
        string[] args = given switch
        {
            "input file" => ["toy", "take", path],
            "--out" => ["toy", "write", "--out", path],
            "--out-dir" => ["toy", "render", "--out-dir", workspace.PathOf("pages\0")],
            "json" => ["toy", "bind", "--spec", workspace.PathOf("spec\0.json")],
            _ => ["toy", "admit", "--path", path],
        };

        Expect.Failure(Toy.Run(args), "OPTION_INVALID", 2);

        Assert.Equal([workspace.PathOf("a.txt")], Directory.GetFileSystemEntries(workspace.Root));
    }
}

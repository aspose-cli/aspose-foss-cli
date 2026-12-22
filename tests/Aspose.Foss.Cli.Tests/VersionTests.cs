using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Tests;

public class VersionTests
{
    [Fact]
    public void Installed_cli_reports_the_declared_version_in_both_version_flag_and_schema()
    {
        CliRun flag = RealCli.Run("--version");
        JsonObject schema = Expect.Success(RealCli.Run("schema"));

        Assert.Equal(0, flag.ExitCode);
        Assert.Equal(RealCli.DeclaredVersion, flag.Stdout.TrimEnd('\r', '\n'));
        Assert.Equal(RealCli.DeclaredVersion, (string?)schema["version"]);
    }
}

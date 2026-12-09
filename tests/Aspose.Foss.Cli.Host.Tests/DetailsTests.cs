using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class DetailsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_error_without_facts_has_no_details_member(bool emptyDetails)
    {
        var command = new CommandSpec<Done>("bare", "Fails with no facts.", [], OutputKind.None,
            _ => throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, "No facts.", emptyDetails ? new JsonObject() : null));

        JsonObject error = Expect.Failure(InProcessCli.Run([Toy.Product with { Commands = [command] }], "toy", "bare"), "FEATURE_UNSUPPORTED", 6);

        Assert.False(error.ContainsKey("details"), error.ToJsonString());
    }
}

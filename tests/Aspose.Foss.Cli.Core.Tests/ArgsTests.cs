namespace Aspose.Foss.Cli.Core.Tests;

public class ArgsTests
{
    [Fact]
    public void Has_returns_true_for_an_explicit_null_while_Find_returns_default()
    {
        Args args = new(new Dictionary<string, object?> { ["nullable"] = null, ["present"] = "ok" });

        Assert.True(args.Has("nullable"));
        Assert.Null(args.Find<string>("nullable"));
        Assert.Null(args.Find<int?>("nullable"));
        Assert.False(args.Has("missing"));
        Assert.Null(args.Find<string>("missing"));
        Assert.Equal("ok", args.Find<string>("present"));
    }
}

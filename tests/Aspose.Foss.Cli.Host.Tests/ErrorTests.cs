using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class ErrorTests
{
    [Fact]
    public void A_failure_is_one_line_of_json_on_stderr_and_nothing_on_stdout()
    {
        CliRun run = Toy.Run("toy", "raise", "--as", "PAGE_NOT_FOUND");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Empty(run.Stdout);
        Assert.DoesNotContain('\n', run.Stderr.TrimEnd('\r', '\n'));
        Assert.NotNull(run.Error);
    }

    [Theory]
    [InlineData("INTERNAL_ERROR", 1)]
    [InlineData("USAGE_ERROR", 2)]
    [InlineData("OPTION_INVALID", 2)]
    [InlineData("FILE_NOT_FOUND", 3)]
    [InlineData("FILE_ACCESS_DENIED", 3)]
    [InlineData("FILE_CORRUPT", 3)]
    [InlineData("FILE_TOO_LARGE", 3)]
    [InlineData("PASSWORD_REQUIRED", 3)]
    [InlineData("PASSWORD_INVALID", 3)]
    [InlineData("OPS_INVALID", 4)]
    [InlineData("ADDRESS_NOT_FOUND", 4)]
    [InlineData("ADDRESS_AMBIGUOUS", 4)]
    [InlineData("PAGE_NOT_FOUND", 4)]
    [InlineData("OUTPUT_EXISTS", 5)]
    [InlineData("OUTPUT_UNWRITABLE", 5)]
    [InlineData("FORMAT_UNSUPPORTED", 6)]
    [InlineData("FEATURE_UNSUPPORTED", 6)]
    [InlineData("ENGINE_ERROR", 6)]
    public void Each_error_code_exits_with_the_code_of_its_family(string code, int exitCode)
    {
        Expect.Failure(Toy.Run("toy", "raise", "--as", code), code, exitCode);
    }

    [Fact]
    public void A_cli_error_reaches_the_caller_with_its_message_and_details()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "raise", "--as", "ADDRESS_NOT_FOUND"), "ADDRESS_NOT_FOUND", 4);

        Assert.Equal("Raised by the toy.", (string?)error["message"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"index": 1, "at": "page/9"}"""), error["details"]), error.ToJsonString());
    }

    [Fact]
    public void An_exception_the_product_does_not_name_is_ENGINE_ERROR_with_its_type_and_message()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "raise", "--as", "plain"), "ENGINE_ERROR", 6);

        Assert.Equal("System.InvalidOperationException", (string?)error["details"]!["type"]);
        Assert.Equal("A plain failure.", (string?)error["details"]!["message"]);
        Assert.False(error["details"]!.AsObject().ContainsKey("cause"));
        Assert.False(error["details"]!.AsObject().ContainsKey("index"));
    }

    [Theory]
    [InlineData(null, "raise", "--as", "wrapped")]
    [InlineData(Toy.OperationIndex, "fail-op", "--cause", "wrapped", "--out", "out.txt")]
    public void An_ENGINE_ERROR_whose_exception_wraps_others_gives_the_innermost_message_as_its_cause(int? index, params string[] command)
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Toy.RunIn(workspace.Root, ["toy", .. command]), "ENGINE_ERROR", 6);

        Assert.Equal("System.InvalidOperationException", (string?)error["details"]!["type"]);
        Assert.Equal("Failed to save.", (string?)error["details"]!["message"]);
        Assert.Equal(index, (int?)error["details"]!["index"]);
        Assert.Equal("The library libtoy is missing.", (string?)error["details"]!["cause"]);
    }

    [Fact]
    public void An_exception_the_product_names_takes_the_products_code()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "raise", "--as", "corrupt"), "FILE_CORRUPT", 3);

        Assert.False(error["details"]?.AsObject().ContainsKey("index") ?? false);
    }

    [Fact]
    public void A_failed_operation_the_product_does_not_name_is_ENGINE_ERROR_of_its_cause_naming_the_operation()
    {
        using var workspace = new Workspace();
        string target = workspace.Write("out.txt", "old");

        JsonObject error = Expect.Failure(Toy.Run("toy", "fail-op", "--cause", "plain", "--out", target, "--overwrite"), "ENGINE_ERROR", 6);

        Assert.Equal("System.InvalidOperationException", (string?)error["details"]!["type"]);
        Assert.Equal("A plain failure.", (string?)error["details"]!["message"]);
        Assert.False(error["details"]!.AsObject().ContainsKey("cause"));
        Assert.Equal(Toy.OperationIndex, (int)error["details"]!["index"]!);
        Assert.StartsWith($"ops[{Toy.OperationIndex}]: ", (string?)error["message"], StringComparison.Ordinal);
        Assert.Equal("old", File.ReadAllText(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_failed_operation_the_product_names_takes_the_products_code_naming_the_operation()
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Toy.Run("toy", "fail-op", "--cause", "corrupt", "--out", workspace.PathOf("out.txt")), "FILE_CORRUPT", 3);

        Assert.Equal(Toy.OperationIndex, (int)error["details"]!["index"]!);
        Assert.StartsWith($"ops[{Toy.OperationIndex}]: ", (string?)error["message"], StringComparison.Ordinal);
    }

    [Fact]
    public void Non_ascii_text_in_an_error_message_is_written_as_it_is()
    {
        CliRun run = Toy.Run("toy", "raise", "--as", "chinese");

        Assert.Contains(Toy.ChineseMessage, run.Stderr);
        Assert.DoesNotContain(@"\u",run.Stderr);
        Assert.Equal(Toy.ChineseMessage, (string?)Expect.Failure(run, "FEATURE_UNSUPPORTED", 6)["message"]);
    }
}

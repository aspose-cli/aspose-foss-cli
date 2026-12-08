using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class ResultTests
{
    [Fact]
    public void Success_is_one_line_of_json_on_stdout_and_nothing_on_stderr()
    {
        CliRun run = Toy.Run("toy", "shape");

        Assert.Equal(0, run.ExitCode);
        Assert.Empty(run.Stderr);
        Assert.DoesNotContain('\n', run.Stdout.TrimEnd('\r', '\n'));
        Assert.NotNull(run.Result);
    }

    [Fact]
    public void The_result_has_the_commands_properties_in_camel_case_without_nulls_at_any_depth()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "shape"));

        Assert.Equal("Toy", (string?)result["displayName"]);
        Assert.Equal(3, (int)result["pageCount"]!);
        Assert.True((bool)result["inner"]!["isReady"]!);
        Assert.False(result.ContainsKey("missing"));
        Assert.False(result["inner"]!.AsObject().ContainsKey("note"));
    }

    [Fact]
    public void A_command_without_output_or_warnings_adds_nothing_to_its_result()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "shape"));

        Assert.False(result.ContainsKey("output"));
        Assert.False(result.ContainsKey("outputs"));
        Assert.False(result.ContainsKey("warnings"));
    }

    [Fact]
    public void A_file_output_adds_output_with_its_full_path_and_size_and_no_outputs()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");

        JsonObject result = Expect.Success(Toy.Run("toy", "write", "--text", "hello", "--out", target));

        Assert.Equal(target, (string?)result["output"]!["path"]);
        Assert.Equal(5, (long)result["output"]!["sizeBytes"]!);
        Assert.False(result.ContainsKey("outputs"));
    }

    [Fact]
    public void A_directory_output_adds_every_file_under_it_to_outputs_sorted_with_full_paths_and_sizes_and_no_output()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Toy.Run("toy", "render", "--out-dir", target));

        Assert.Equal(
            [
                (Path.Combine(target, "a.bin"), 1L),
                (Path.Combine(target, "b.bin"), 2L),
                (Path.Combine(target, "c.bin"), 3L),
                (Path.Combine(target, "sub", "d.bin"), 4L),
            ],
            result["outputs"]!.AsArray().Select(item => ((string)item!["path"]!, (long)item["sizeBytes"]!)));
        Assert.False(result.ContainsKey("output"));
    }

    [Fact]
    public void Warnings_reach_the_result_as_the_command_reported_them()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "warn"));

        JsonNode expected = JsonNode.Parse("""
            [{"code": "TOY_FIRST", "message": "The first warning."}, {"code": "TOY_SECOND", "message": "The second warning."}]
            """)!;
        Assert.True(JsonNode.DeepEquals(expected, result["warnings"]), result.ToJsonString());
    }

    [Fact]
    public void Non_ascii_text_in_a_result_is_written_as_it_is()
    {
        const string text = "你好，世界";

        CliRun run = Toy.Run("toy", "bind", "--text", text);

        Assert.Contains(text, run.Stdout);
        Assert.DoesNotContain(@"\u",run.Stdout);
        Assert.Equal(text, (string?)Expect.Success(run)["text"]);
    }

    [Fact]
    public void A_quote_a_backslash_and_control_characters_in_a_value_are_escaped_as_json_requires()
    {
        const string text = "a\"b\\c\td\ne";

        CliRun run = Toy.Run("toy", "bind", "--text", text);

        Assert.Contains(@"""a\""b\\c\td\ne""", run.Stdout);
        Assert.Equal(text, (string?)Expect.Success(run)["text"]);
    }

    [Fact]
    public void Characters_outside_the_basic_plane_are_written_as_they_are()
    {
        const string text = "𠮷 and 😀";

        CliRun run = Toy.Run("toy", "bind", "--text", text);

        Assert.Contains(text, run.Stdout);
        Assert.DoesNotContain(@"\u", run.Stdout);
        Assert.Equal(text, (string?)Expect.Success(run)["text"]);
    }
}

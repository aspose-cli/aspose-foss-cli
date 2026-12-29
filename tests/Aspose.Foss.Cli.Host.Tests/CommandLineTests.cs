using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class CommandLineTests
{
    [Theory]
    [InlineData("--text", "hi", "text", "\"hi\"")]
    [InlineData("--count", "7", "count", "7")]
    [InlineData("--loud", null, "loud", "true")]
    [InlineData("--color", "green", "color", "\"green\"")]
    [InlineData("--to", "csv", "to", "\"csv\"")]
    public void Each_kind_binds_to_its_type_under_the_parameter_name(string option, string? value, string name, string expected)
    {
        string[] args = value is null ? ["toy", "bind", option] : ["toy", "bind", option, value];

        JsonObject result = Expect.Success(Toy.Run(args));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), result[name]), result.ToJsonString());
    }

    [Fact]
    public void An_input_file_binds_as_its_full_path_in_the_order_given()
    {
        using var workspace = new Workspace();
        workspace.Write("b.txt", "b");
        workspace.Write("a.txt", "a");

        JsonObject result = Expect.Success(Toy.RunIn(workspace.Root, "toy", "take", "b.txt", "a.txt"));

        Assert.Equal([workspace.PathOf("b.txt"), workspace.PathOf("a.txt")], Expect.Strings(result["files"]));
    }

    [Fact]
    public void A_flag_not_given_is_false()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind"));

        Assert.False((bool)result["loud"]!);
    }

    [Fact]
    public void An_optional_parameter_not_given_without_a_default_is_absent()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind"));

        Assert.Empty(Expect.Strings(result["present"]).Except(["loud", "level"]));
    }

    [Fact]
    public void An_optional_parameter_not_given_takes_its_default()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind"));

        Assert.Equal(3, (int)result["level"]!);
    }

    [Fact]
    public void Repeated_values_keep_their_order()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--tag", "b", "--tag", "a", "--tag", "c"));

        Assert.Equal(["b", "a", "c"], Expect.Strings(result["tag"]));
    }

    [Fact]
    public void A_secret_is_read_from_the_named_variable_and_never_shown()
    {
        string variable = "ASPOSE_FOSS_TEST_" + Guid.NewGuid().ToString("N");
        string secret = "s3cret-" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, secret);
        CliRun run;
        try
        {
            run = Toy.Run("toy", "bind", "--password-env", variable);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        Assert.Equal(secret.Length, (int)Expect.Success(run)["passwordLength"]!);
        Assert.DoesNotContain(secret, run.Stdout);
        Assert.DoesNotContain(secret, run.Stderr);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Json_binds_from_a_path_or_from_inline_text(bool fromPath)
    {
        using var workspace = new Workspace();
        string spec = """{"a":[1,"two"]}""";
        string value = fromPath ? workspace.Write("spec.json", spec) : spec;

        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--spec", value));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(spec), result["spec"]), result.ToJsonString());
    }

    [Theory]
    [InlineData("--count", "seven")]
    [InlineData("--count", "1.5")]
    public void A_value_that_is_not_a_number_is_OPTION_INVALID(string option, string value)
    {
        Expect.Failure(Toy.Run("toy", "bind", option, value), "OPTION_INVALID", 2);
    }

    [Theory]
    [InlineData("--count", "0")]
    [InlineData("--count", "11")]
    public void A_number_outside_min_and_max_is_OPTION_INVALID(string option, string value)
    {
        Expect.Failure(Toy.Run("toy", "bind", option, value), "OPTION_INVALID", 2);
    }

    [Fact]
    public void A_choice_not_declared_is_OPTION_INVALID_naming_all_of_a_few_choices_without_a_count()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "bind", "--color", "blue"), "OPTION_INVALID", 2);

        Assert.Equal("blue", (string?)error["details"]!["requested"]);
        Assert.Equal(["green", "red"], Expect.Strings(error["details"]!["available"]).Order());
        Assert.False(error["details"]!.AsObject().ContainsKey("availableCount"));
    }

    [Fact]
    public void A_refusal_names_at_most_50_available_and_counts_them_all()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "pick", "--value", "nope"), "OPTION_INVALID", 2);

        string[] available = Expect.Strings(error["details"]!["available"]);
        Assert.Equal(50, available.Distinct().Count());
        Assert.All(available, name => Assert.Contains(name, Toy.ManyChoices));
        Assert.Equal(51, (int)error["details"]!["availableCount"]!);
    }

    [Fact]
    public void A_format_not_declared_is_FORMAT_UNSUPPORTED_naming_the_formats()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "bind", "--to", "pdf"), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal("pdf", (string?)error["details"]!["requested"]);
        Assert.Equal(["csv", "txt"], Expect.Strings(error["details"]!["available"]).Order());
    }

    [Fact]
    public void A_secret_variable_that_does_not_exist_is_OPTION_INVALID()
    {
        string variable = "ASPOSE_FOSS_TEST_" + Guid.NewGuid().ToString("N");

        Expect.Failure(Toy.Run("toy", "bind", "--password-env", variable), "OPTION_INVALID", 2);
    }

    [Fact]
    public void A_json_path_that_does_not_exist_is_FILE_NOT_FOUND()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "bind", "--spec", workspace.PathOf("missing.json")), "FILE_NOT_FOUND", 3);
    }

    [Fact]
    public void A_json_value_that_does_not_start_with_a_brace_is_read_as_a_path()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.RunIn(workspace.Root, "toy", "bind", "--spec", "[1]"), "FILE_NOT_FOUND", 3);
    }

    [Fact]
    public void Inline_json_that_does_not_parse_is_OPTION_INVALID()
    {
        Expect.Failure(Toy.Run("toy", "bind", "--spec", "{\"a\":"), "OPTION_INVALID", 2);
    }

    [Fact]
    public void Inline_json_with_leading_whitespace_and_newline_binds_as_inline_json()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--spec", " \n  {\"k\": 1}"));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"k": 1}"""), result["spec"]), result.ToJsonString());
    }

    [Theory]
    [InlineData("""{"\uD800": []}""")]
    [InlineData("""{"ops": [{"text": "bad\uD800char"}]}""")]
    public void Json_with_a_lone_surrogate_in_a_key_or_nested_string_is_OPTION_INVALID(string spec)
    {
        Expect.Failure(Toy.Run("toy", "bind", "--spec", spec), "OPTION_INVALID", 2);
    }

    [Theory]
    [InlineData("take")]
    [InlineData("admit")]
    public void A_required_parameter_not_given_is_USAGE_ERROR(string command)
    {
        Expect.Failure(Toy.Run("toy", command), "USAGE_ERROR", 2);
    }

    [Fact]
    public void An_unknown_product_is_USAGE_ERROR_naming_it_and_every_top_level_name()
    {
        JsonObject error = Expect.Failure(Toy.Run("nope", "bind"), "USAGE_ERROR", 2);

        Assert.Equal("nope", (string?)error["details"]!["requested"]);
        Assert.Equal(["schema", "skill", "toy"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_unknown_command_is_USAGE_ERROR_naming_it_and_the_commands()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "nope"), "USAGE_ERROR", 2);

        Assert.Equal("nope", (string?)error["details"]!["requested"]);
        Assert.Equal(
            Toy.Commands.Select(command => command.Name).Order(StringComparer.Ordinal),
            Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    public static TheoryData<string[], string[]> IncompleteLines => new()
    {
        { [], ["schema", "skill", "toy"] },
        { ["toy"], [.. Toy.Commands.Select(command => command.Name)] },
        { ["skill"], ["install"] },
    };

    [Theory]
    [MemberData(nameof(IncompleteLines))]
    public void A_line_that_stops_before_a_command_is_USAGE_ERROR_naming_what_can_follow(string[] args, string[] names)
    {
        JsonObject error = Expect.Failure(Toy.Run(args), "USAGE_ERROR", 2);

        Assert.Equal(names.Order(StringComparer.Ordinal), Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.False(error["details"]!.AsObject().ContainsKey("requested"));
    }

    [Fact]
    public void A_product_without_commands_has_nothing_that_can_follow_but_still_has_help()
    {
        ProductDefinition hollow = Toy.Product with { Commands = [] };

        JsonObject error = Expect.Failure(InProcessCli.Run([hollow], "toy"), "USAGE_ERROR", 2);
        CliRun help = InProcessCli.Run([hollow], "toy", "--help");

        Assert.Empty(error["details"]!["available"]!.AsArray());
        Assert.False(error["details"]!.AsObject().ContainsKey("requested"));
        Assert.Equal(0, help.ExitCode);
        Assert.Contains(hollow.Description, help.Stdout);
    }

    [Theory]
    [InlineData("bind", new[] { "--text", "--count", "--loud", "--color", "--to", "--password-env", "--spec", "--tag", "--level" })]
    [InlineData("write", new[] { "--text", "--out", "--overwrite" })]
    [InlineData("render", new[] { "--out-dir" })]
    [InlineData("convert", new[] { "--to", "--out", "--overwrite", "--out-dir" })]
    public void An_unknown_option_is_USAGE_ERROR_naming_it_and_every_option_the_command_takes(string command, string[] options)
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", command, "--nope", "1"), "USAGE_ERROR", 2);

        Assert.Equal("--nope", (string?)error["details"]!["requested"]);
        Assert.Equal(options.Order(StringComparer.Ordinal), Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    // --version exists only at the top level, so inside a command it is as unknown as any other word.
    [Theory]
    [InlineData("--bad", new[] { "toy", "bind", "--text", "--bad" })]
    [InlineData("--version", new[] { "toy", "bind", "--text", "--version" })]
    [InlineData("--version", new[] { "toy", "bind", "--version" })]
    public void An_unknown_option_is_refused_on_its_own_and_after_an_option_that_takes_a_value(string unknown, string[] args)
    {
        JsonObject error = Expect.Failure(Toy.Run(args), "USAGE_ERROR", 2);

        Assert.Equal(unknown, (string?)error["details"]!["requested"]);
        string[] options = ["--text", "--count", "--loud", "--color", "--to", "--password-env", "--spec", "--tag", "--level"];
        Assert.Equal(options.Order(StringComparer.Ordinal), Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("--bad")]
    [InlineData("--version")]
    public void A_value_that_starts_with_two_dashes_is_given_with_an_equals_sign(string value)
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--text=" + value));

        Assert.Equal(value, (string?)result["text"]);
    }

    [Fact]
    public void Words_after_a_lone_double_dash_are_positional_values()
    {
        using var workspace = new Workspace();
        string path = workspace.Write("--document.txt", "a");

        JsonObject result = Expect.Success(Toy.RunIn(workspace.Root, "toy", "take", "--", "--document.txt"));

        Assert.Equal([path], Expect.Strings(result["files"]));
    }

    [Theory]
    [InlineData("toy", new[] { "--help" })]
    [InlineData("bind", new[] { "toy", "--help" })]
    [InlineData("--count", new[] { "toy", "bind", "--help" })]
    [InlineData("skill", new[] { "--help" })]
    [InlineData("install", new[] { "skill", "--help" })]
    [InlineData("--dir", new[] { "skill", "install", "--help" })]
    public void Help_is_text_that_names_what_is_below_and_exits_0(string named, string[] args)
    {
        CliRun run = Toy.Run(args);

        Assert.Equal(0, run.ExitCode);
        Assert.Contains(named, run.Stdout);
    }

    private static readonly IReadOnlyList<Parameter> LimitedParameters =
    [
        new("both", "Help.", ParameterKind.Integer) { Min = 72, Max = 600, Default = 150 },
        new("range", "Help.", ParameterKind.Integer) { Min = 1, Max = 2 },
        new("lower", "Help.", ParameterKind.Integer) { Min = 1 },
        new("lower-default", "Help.", ParameterKind.Integer) { Min = 1, Default = 1 },
        new("upper", "Help.", ParameterKind.Integer) { Max = 9 },
        new("default", "Help.", ParameterKind.Choice) { Choices = ["red", "green"], Default = "green" },
        new("none", "Help.", ParameterKind.Integer),
    ];

    [Theory]
    [InlineData("both", "Help. (72 to 600; default 150)")]
    [InlineData("range", "Help. (1 to 2)")]
    [InlineData("lower", "Help. (min 1)")]
    [InlineData("lower-default", "Help. (min 1; default 1)")]
    [InlineData("upper", "Help. (max 9)")]
    [InlineData("default", "Help. (default green)")]
    [InlineData("none", "Help.")]
    public void Help_states_the_range_and_default_of_a_parameter_after_its_text(string name, string expected)
    {
        var command = new CommandSpec<Done>("limits", "Has limited parameters.", LimitedParameters, OutputKind.None, _ => new Done());

        CliRun run = InProcessCli.Run([Toy.Product with { Commands = [command] }], "toy", "limits", "--help");

        // What follows the option and its value placeholder is all the help says about it.
        string line = Assert.Single(run.Stdout.Split('\n'), text => text.TrimStart().StartsWith($"--{name} ", StringComparison.Ordinal)).TrimEnd();
        Assert.Equal(expected, line[line.IndexOf("Help.", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void Version_is_one_line_holding_the_declared_version_that_schema_also_reports_and_exits_0()
    {
        string version = (string)Expect.Success(Toy.Run("schema"))["version"]!;

        CliRun run = Toy.Run("--version");

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(RealCli.DeclaredVersion, version);
        Assert.Equal(RealCli.DeclaredVersion, run.Stdout.TrimEnd('\r', '\n'));
    }

    [Theory]
    [InlineData("[suggest:4]", new[] { "[suggest:4]", "toy", "bind" })]
    [InlineData("[suggest:4]", new[] { "[suggest:4]", "--version" })]
    [InlineData("[parse]", new[] { "[parse]", "toy", "bind" })]
    [InlineData("[bogus]", new[] { "[bogus]", "schema" })]
    public void Leading_directives_are_refused_as_json_USAGE_ERROR(string directive, string[] args)
    {
        CliRun run = Toy.Run(args);

        JsonObject error = Expect.Failure(run, "USAGE_ERROR", 2);
        Assert.Empty(run.Stdout);
        Assert.Equal(directive, (string?)error["details"]!["requested"]);
        Assert.Empty(error["details"]!["available"]!.AsArray());
    }

    [Fact]
    public void A_bracketed_positional_argument_is_not_treated_as_a_directive()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.RunIn(workspace.Root, "toy", "take", "[bracketed].txt"), "FILE_NOT_FOUND", 3);
    }

    [Theory]
    [InlineData("/h")]
    [InlineData("/?")]
    public void Slash_help_aliases_are_treated_as_file_paths_not_help(string path)
    {
        Expect.Failure(Toy.Run("toy", "take", path), "FILE_NOT_FOUND", 3);
    }

    [Theory]
    [InlineData("toy bind --loud false")]
    [InlineData("toy bind --loud=false")]
    [InlineData("--version --nope")]
    public void Undeclared_flag_values_and_extra_options_with_version_are_USAGE_ERROR(string line)
    {
        Expect.Failure(Toy.Run(line.Split(' ')), "USAGE_ERROR", 2);
    }

    [Fact]
    public void Overwrite_flag_with_a_value_is_USAGE_ERROR_on_file_and_directory_commands()
    {
        using var workspace = new Workspace();
        string input = workspace.Write("in.txt", "a");

        Expect.Failure(Toy.Run("toy", "write", "--out", workspace.PathOf("out.txt"), "--overwrite=false"), "USAGE_ERROR", 2);
        Expect.Failure(Toy.Run("toy", "render", "--out-dir", workspace.PathOf("pages"), "--overwrite=false"), "USAGE_ERROR", 2);
        Expect.Failure(Toy.Run("toy", "convert", input, "--to", "pages", "--out-dir", workspace.PathOf("conv"), "--overwrite=false"), "USAGE_ERROR", 2);
    }

    [Fact]
    public void A_json_option_refuses_http_and_file_uris_as_OPTION_INVALID()
    {
        using var listener = new LoopbackListener();
        using var workspace = new Workspace();
        string existing = workspace.Write("ops.json", "{}");

        Expect.Failure(Toy.Run("toy", "bind", "--spec", listener.Url + "ops.json"), "OPTION_INVALID", 2);
        Assert.Equal(0, listener.Connections);
        Expect.Failure(Toy.Run("toy", "bind", "--spec", new Uri(existing).AbsoluteUri), "OPTION_INVALID", 2);
    }

    [Fact]
    public void A_json_option_pointing_to_a_directory_or_locked_file_is_FILE_ACCESS_DENIED()
    {
        using var workspace = new Workspace();
        string directory = Directory.CreateDirectory(workspace.PathOf("ops-dir")).FullName;
        string locked = workspace.Write("locked.json", "{}");

        Expect.Failure(Toy.Run("toy", "bind", "--spec", directory), "FILE_ACCESS_DENIED", 3);

        CliRun run;
        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            run = Toy.Run("toy", "bind", "--spec", locked);
        }

        Expect.Failure(run, "FILE_ACCESS_DENIED", 3);
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class OutputTests
{
    [Fact]
    public void An_existing_target_without_overwrite_is_OUTPUT_EXISTS_and_stays_as_it_was()
    {
        using var workspace = new Workspace();
        string target = workspace.Write("out.txt", "old");

        Expect.Failure(Toy.Run("toy", "write", "--text", "new", "--out", target), "OUTPUT_EXISTS", 5);

        Assert.Equal("old", File.ReadAllText(target));
    }

    [Fact]
    public void An_existing_target_with_overwrite_is_replaced()
    {
        using var workspace = new Workspace();
        string target = workspace.Write("out.txt", "old");

        Expect.Success(Toy.Run("toy", "write", "--text", "new", "--out", target, "--overwrite"));

        Assert.Equal("new", File.ReadAllText(target));
    }

    [Fact]
    public void An_out_extension_that_is_not_the_chosen_formats_is_FORMAT_UNSUPPORTED_and_nothing_runs()
    {
        using var workspace = new Workspace();
        string input = workspace.Write("in.txt", "x");
        string target = workspace.PathOf("out.csv");

        JsonObject error = Expect.Failure(Toy.Run("toy", "convert", input, "--to", "txt", "--out", target), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(".csv", (string?)error["details"]!["requested"]);
        Assert.Equal([".txt"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("out.txt", ".txt")]
    [InlineData("noextension", "")]
    public void An_out_extension_that_is_not_the_declared_written_formats_is_FORMAT_UNSUPPORTED_and_nothing_runs(string name, string extension)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf(name);

        JsonObject error = Expect.Failure(Toy.Run("toy", "pack", "--out", target), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(extension, (string?)error["details"]!["requested"]);
        Assert.Equal([".csv"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void An_out_extension_matches_the_written_format_whatever_its_case()
    {
        using var workspace = new Workspace();

        Expect.Success(Toy.Run("toy", "pack", "--out", workspace.PathOf("OUT.CSV")));
    }

    [Fact]
    public void Without_a_format_parameter_or_a_written_format_any_out_extension_is_accepted()
    {
        using var workspace = new Workspace();

        Expect.Success(Toy.Run("toy", "write", "--out", workspace.PathOf("out.anything")));
    }

    [Fact]
    public void A_wrong_out_extension_is_refused_before_an_existing_target_is()
    {
        using var workspace = new Workspace();
        string target = workspace.Write("out.txt", "old");

        Expect.Failure(Toy.Run("toy", "pack", "--out", target), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal("old", File.ReadAllText(target));
    }

    [Fact]
    public void An_existing_directory_at_out_is_OUTPUT_EXISTS_before_the_extension_check()
    {
        using var workspace = new Workspace();
        string target = Directory.CreateDirectory(workspace.PathOf("existing.txt")).FullName;

        Expect.Failure(Toy.Run("toy", "pack", "--out", target), "OUTPUT_EXISTS", 5);

        Assert.True(Directory.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Multi_format_writes_refuses_an_unsupported_extension_before_OUTPUT_EXISTS_staging_or_ops_parsing()
    {
        using var workspace = new Workspace();
        bool ran = false;
        var command = new CommandSpec<Done>(
            "multi",
            "Writes txt or csv.",
            [new("ops", "Operations.", ParameterKind.Json)],
            OutputKind.File,
            call =>
            {
                ran = true;
                throw new CliError(ErrorCode.OPS_INVALID, "Bad ops.");
            })
        {
            Writes = [Toy.Txt, Toy.Csv],
        };
        ProductDefinition product = Toy.Product with { Commands = [command] };

        string existing = workspace.Write("existing.doc", "keep");
        JsonObject error = Expect.Failure(
            InProcessCli.Run([product], "toy", "multi", "--ops", """{"ops":[]}""", "--out", existing),
            "FORMAT_UNSUPPORTED",
            6);

        Assert.Equal(".doc", (string?)error["details"]!["requested"]);
        Assert.Equal([".csv", ".txt"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.False(ran);
        Assert.Equal("keep", File.ReadAllText(existing));
        Assert.Empty(Expect.Stages(workspace.Root));

        // Even under a missing parent directory, format validation fires before staging or OUTPUT_UNWRITABLE.
        Expect.Failure(
            InProcessCli.Run([product], "toy", "multi", "--out", workspace.PathOf(Path.Combine("missing", "out.doc"))),
            "FORMAT_UNSUPPORTED",
            6);
        Assert.False(ran);
    }

    [Fact]
    public void A_target_that_appears_while_the_command_runs_is_not_replaced_without_overwrite()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");

        Expect.Failure(Toy.Run("toy", "race", "--out", target), "OUTPUT_EXISTS", 5);

        // The other writer's file is whole: never replaced, truncated or left as an empty placeholder.
        Assert.Equal(Toy.RaceRival.Length, new FileInfo(target).Length);
        Assert.Equal(Toy.RaceRival, File.ReadAllText(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void An_empty_target_directory_that_appears_while_the_command_runs_is_not_replaced()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("pages");

        Expect.Failure(Toy.Run("toy", "race-dir", "--rival", target, "--out-dir", target), "OUTPUT_EXISTS", 5);

        Assert.True(Directory.Exists(target));
        Assert.Empty(Directory.GetFileSystemEntries(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_target_directory_with_a_file_that_appears_while_the_command_runs_is_not_replaced()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("pages");

        Expect.Failure(Toy.Run("toy", "race-dir", "--rival", target, "--with-file", "--out-dir", target), "OUTPUT_EXISTS", 5);

        Assert.Equal(["rival.bin"], Directory.GetFileSystemEntries(target).Select(Path.GetFileName));
        Assert.Equal(Toy.RaceRival, File.ReadAllText(Path.Combine(target, "rival.bin")));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_target_that_appears_while_the_command_runs_is_replaced_with_overwrite()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");

        Expect.Success(Toy.Run("toy", "race", "--out", target, "--overwrite"));

        Assert.Equal(Toy.RaceStaged, File.ReadAllText(target));
    }

    public static TheoryData<char> Separators => [.. new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }.Distinct()];

    [Theory]
    [MemberData(nameof(Separators))]
    public void An_out_dir_with_a_trailing_separator_publishes_into_the_same_directory(char separator)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Toy.Run("toy", "render", "--out-dir", target + separator));

        Assert.Equal(
            [Path.Combine(target, "a.bin"), Path.Combine(target, "b.bin"), Path.Combine(target, "c.bin"), Path.Combine(target, "sub", "d.bin")],
            result["outputs"]!.AsArray().Select(item => (string)item!["path"]!));
        Assert.Equal("333", File.ReadAllText(Path.Combine(target, "c.bin")));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    public static TheoryData<string, char> FileParametersAndSeparators =>
    [
        .. new[] { "input file", "json" }.SelectMany(given => Separators.Select(row => (given, row.Data))),
    ];

    [Theory]
    [MemberData(nameof(FileParametersAndSeparators))]
    public void A_file_path_ending_in_a_separator_is_OPTION_INVALID(string given, char separator)
    {
        using var workspace = new Workspace();
        string[] args = given == "json"
            ? ["toy", "bind", "--spec", workspace.Write("spec.json", "{}") + separator]
            : ["toy", "take", workspace.Write("a.txt", "a") + separator];

        Expect.Failure(Toy.Run(args), "OPTION_INVALID", 2);
    }

    [Theory]
    [MemberData(nameof(Separators))]
    public void An_out_ending_in_a_separator_is_OPTION_INVALID_and_replaces_nothing(char separator)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("x.txt");
        byte[] before = [0, 1, 2, 0xFF];
        File.WriteAllBytes(target, before);

        Expect.Failure(Toy.Run("toy", "write", "--text", "new", "--out", target + separator, "--overwrite"), "OPTION_INVALID", 2);

        Assert.Equal(before, File.ReadAllBytes(target));
    }

    [Theory]
    [InlineData("input file", "")]
    [InlineData("--out", "")]
    [InlineData("--out-dir", "")]
    [InlineData("json", "")]
    [InlineData("input file", "  ")]
    [InlineData("--out", "  ")]
    [InlineData("--out-dir", "  ")]
    [InlineData("json", "  ")]
    public void An_empty_or_blank_path_is_OPTION_INVALID(string given, string path)
    {
        string[] args = given switch
        {
            "input file" => ["toy", "take", path],
            "--out" => ["toy", "write", "--out", path],
            "--out-dir" => ["toy", "render", "--out-dir", path],
            _ => ["toy", "bind", "--spec", path],
        };

        Expect.Failure(Toy.Run(args), "OPTION_INVALID", 2);
    }

    [Fact]
    public void An_existing_out_dir_is_OUTPUT_EXISTS()
    {
        using var workspace = new Workspace();
        string target = Directory.CreateDirectory(workspace.PathOf("pages")).FullName;

        Expect.Failure(Toy.Run("toy", "render", "--out-dir", target), "OUTPUT_EXISTS", 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_dangling_symlink_at_out_or_out_dir_is_OUTPUT_EXISTS_before_anything_runs(bool directory)
    {
        using var workspace = new Workspace();
        string link = LinkOrSkip(
            workspace.PathOf(directory ? "pages-link" : "out-link.txt"),
            workspace.PathOf(directory ? "missing-dir" : "missing.txt"),
            directory);
        bool ran = false;
        var command = new CommandSpec<Done>(
            "probe",
            "Notes whether it ran.",
            [],
            directory ? OutputKind.Directory : OutputKind.File,
            _ =>
            {
                ran = true;
                return new Done();
            });
        ProductDefinition product = Toy.Product with { Commands = [command] };

        Expect.Failure(
            InProcessCli.Run([product], "toy", "probe", directory ? "--out-dir" : "--out", link),
            "OUTPUT_EXISTS",
            5);

        Assert.False(ran);
        Assert.Empty(Expect.Stages(workspace.Root));
        FileSystemInfo info = directory ? new DirectoryInfo(link) : new FileInfo(link);
        Assert.NotNull(info.LinkTarget);
    }

    private static string LinkOrSkip(string link, string target, bool directory)
    {
        try
        {
            FileSystemInfo created = directory
                ? Directory.CreateSymbolicLink(link, target)
                : File.CreateSymbolicLink(link, target);
            return created.FullName;
        }
        catch (Exception refused) when (OperatingSystem.IsWindows() && refused is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This Windows user may not create symbolic links.");
            throw;
        }
    }

    [Fact]
    public void A_target_in_a_directory_that_does_not_exist_is_OUTPUT_UNWRITABLE()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "write", "--out", workspace.PathOf(Path.Combine("missing", "out.txt"))), "OUTPUT_UNWRITABLE", 5);
    }

    // 300 characters is past one name on NTFS (255 UTF-16 characters) and on ext4 (255 bytes), and the system
    // says so; only Windows refuses a character that Linux takes in a name, and on NTFS a colon would name a stream.
    public static TheoryData<string, bool> NamesNoFileSystemTakes =>
    [
        (new string('a', 300) + ".txt", true),
        .. OperatingSystem.IsWindows() ? new[] { ("a|b.txt", false), ("bad:name.txt", false) } : [],
    ];

    [Theory]
    [MemberData(nameof(NamesNoFileSystemTakes))]
    public void A_file_name_the_file_system_cannot_create_is_OUTPUT_UNWRITABLE_naming_the_full_target_before_anything_runs(string name, bool systemSays)
    {
        using var workspace = new Workspace();
        bool ran = false;
        var command = new CommandSpec<Done>("note", "Writes its file and notes that it ran.", [], OutputKind.File, call =>
        {
            ran = true;
            File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), "x");
            return new Done();
        });

        CliRun run = Toy.RunIn(workspace.Root, [Toy.Product with { Commands = [command] }], "toy", "note", "--out", name);

        JsonObject error = Expect.Failure(run, "OUTPUT_UNWRITABLE", 5);
        Assert.Equal(workspace.PathOf(name), (string?)error["details"]!["path"]);
        Assert.Equal(systemSays, !string.IsNullOrWhiteSpace((string?)error["details"]!["os"]));
        Assert.DoesNotContain(".aspose-foss-", run.Stderr, StringComparison.Ordinal);
        Assert.False(ran);
        Assert.False(File.Exists(workspace.PathOf(name)));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("write")]
    [InlineData("render")]
    public void A_command_that_writes_requires_its_output_option(string command)
    {
        Expect.Failure(Toy.Run("toy", command), "USAGE_ERROR", 2);
    }

    [Fact]
    public void A_file_command_writes_into_an_empty_stage_beside_the_target_under_the_target_name()
    {
        using var workspace = new Workspace();

        JsonObject result = Expect.Success(Toy.Run("toy", "write", "--out", workspace.PathOf("report.txt")));

        string stage = (string)result["stage"]!;
        Assert.Equal(workspace.Root, Path.GetDirectoryName(stage));
        Assert.StartsWith(".aspose-foss-", Path.GetFileName(stage), StringComparison.Ordinal);
        Assert.True((bool)result["stageWasEmpty"]!);
        Assert.Equal("report.txt", (string?)result["fileName"]);
    }

    [Fact]
    public void A_directory_command_writes_into_an_empty_stage_beside_the_target_without_a_file_name()
    {
        using var workspace = new Workspace();

        JsonObject result = Expect.Success(Toy.Run("toy", "render", "--out-dir", workspace.PathOf("pages")));

        string stage = (string)result["stage"]!;
        Assert.Equal(workspace.Root, Path.GetDirectoryName(stage));
        Assert.StartsWith(".aspose-foss-", Path.GetFileName(stage), StringComparison.Ordinal);
        Assert.True((bool)result["stageWasEmpty"]!);
        Assert.False(result.ContainsKey("fileName"));
    }

    [Fact]
    public void After_success_the_target_holds_what_the_command_staged_and_no_stage_remains()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");

        Expect.Success(Toy.Run("toy", "write", "--text", "hello", "--out", target));

        Assert.Equal("hello", File.ReadAllText(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void After_success_the_out_dir_holds_what_the_command_staged_and_no_stage_remains()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("pages");

        Expect.Success(Toy.Run("toy", "render", "--out-dir", target));

        Assert.Equal(
            ["a.bin", "b.bin", "c.bin", Path.Combine("sub", "d.bin")],
            Directory.GetFiles(target, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(target, path)).Order(StringComparer.Ordinal));
        Assert.Equal("4444", File.ReadAllText(Path.Combine(target, "sub", "d.bin")));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_format_that_is_a_file_set_writes_to_out_dir()
    {
        using var workspace = new Workspace();
        string input = workspace.Write("in.txt", "x");
        string target = workspace.PathOf("pages");

        Expect.Success(Toy.Run("toy", "convert", input, "--to", "pages", "--out-dir", target));

        Assert.Equal(["page-1.page", "page-2.page"], Directory.GetFiles(target).Select(Path.GetFileName).Order());
    }

    [Theory]
    [InlineData("pages", "--out", "out.page")]
    [InlineData("txt", "--out-dir", "out")]
    public void An_output_option_that_does_not_fit_the_chosen_format_is_OPTION_INVALID(string format, string option, string target)
    {
        using var workspace = new Workspace();
        string input = workspace.Write("in.txt", "x");

        Expect.Failure(Toy.Run("toy", "convert", input, "--to", format, option, workspace.PathOf(target)), "OPTION_INVALID", 2);
    }

    [Fact]
    public void After_a_failure_an_existing_target_is_byte_identical()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.bin");
        byte[] before = [0, 1, 2, 0xFF, 0xFE];
        File.WriteAllBytes(target, before);

        Expect.Failure(Toy.Run("toy", "fail", "--out", target, "--overwrite"), "ENGINE_ERROR", 6);

        Assert.Equal(before, File.ReadAllBytes(target));
    }

    [Fact]
    public void After_a_failure_a_target_that_did_not_exist_still_does_not()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");

        Expect.Failure(Toy.Run("toy", "fail", "--out", target), "ENGINE_ERROR", 6);

        Assert.False(File.Exists(target));
        Assert.False(Directory.Exists(target));
    }

    [Fact]
    public void After_a_failure_no_stage_remains()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "fail", "--out", workspace.PathOf("out.txt")), "ENGINE_ERROR", 6);

        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_command_that_succeeded_still_succeeds_when_its_stage_cannot_be_removed()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("out.txt");
        try
        {
            CliRun run = Toy.Run("toy", "hold", "--out", target);

            Assert.Single(Expect.Stages(workspace.Root));
            Assert.Equal(target, (string?)Expect.Success(run)["output"]!["path"]);
            Assert.Empty(run.Stderr);
            Assert.Equal(Toy.RaceStaged, File.ReadAllText(target));
        }
        finally
        {
            Toy.Release();
        }
    }

    [Theory]
    [InlineData("fail", "ADDRESS_NOT_FOUND", 4)]
    [InlineData("rival", "OUTPUT_EXISTS", 5)]
    public void A_command_that_failed_still_reports_its_own_error_when_its_stage_cannot_be_removed(string then, string code, int exitCode)
    {
        using var workspace = new Workspace();
        try
        {
            CliRun run = Toy.Run("toy", "hold", "--then", then, "--out", workspace.PathOf("out.txt"));

            Assert.Single(Expect.Stages(workspace.Root));
            Expect.Failure(run, code, exitCode);
        }
        finally
        {
            Toy.Release();
        }
    }
}

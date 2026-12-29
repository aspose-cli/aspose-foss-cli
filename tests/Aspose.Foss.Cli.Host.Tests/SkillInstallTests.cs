using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class SkillInstallTests
{
    private const string Index = "SKILL.md";

    private const string ZetaPage = "# zeta\n\nRead it first: 第一页 😀.\n", AlphaPage = "# alpha\n\n- one\n- two\n";

    // The descriptions hold what YAML would read as syntax in an unquoted value.
    private static readonly ProductDefinition Zeta = Product("zeta", "Read Zeta files (.zeta): \"quoted\" words and 'single' ones.", ZetaPage);
    private static readonly ProductDefinition Alpha = Product("alpha", "Edit Alpha notes #1 # and their tables.", AlphaPage);
    private static readonly ProductDefinition WithoutCommands = Product("hollow", "Does nothing yet.", "# hollow\n") with { Commands = [] };
    private static readonly ProductDefinition WithoutPage = Toy.Product;

    // Not in alphabetical order: the index follows the products, the result follows the paths.
    private static readonly IReadOnlyList<ProductDefinition> Products = [Zeta, WithoutCommands, Alpha, WithoutPage];

    private static readonly string[] InstalledFiles = [Index, "alpha.md", "zeta.md"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_first_install_creates_the_dir_and_holds_the_index_and_the_page_of_each_product_with_commands_and_a_page(bool overwrite)
    {
        using var workspace = new Workspace();
        string dir = workspace.PathOf(Path.Combine("project", ".agent", "skills"));

        Expect.Success(overwrite ? Install(dir, "--overwrite") : Install(dir));

        Assert.Equal(["aspose-foss", .. InstalledFiles.Select(name => Path.Combine("aspose-foss", name))], Contents(dir).Keys);
        Assert.Equal(Encoding.UTF8.GetBytes(ZetaPage), File.ReadAllBytes(InSkill(dir, "zeta.md")));
        Assert.Equal(Encoding.UTF8.GetBytes(AlphaPage), File.ReadAllBytes(InSkill(dir, "alpha.md")));
    }

    [Fact]
    public void The_result_is_the_skills_name_and_each_installed_file_with_its_size_sorted_by_path()
    {
        using var workspace = new Workspace();

        CliRun run = Install(workspace.Root);

        JsonObject result = Expect.Success(run);
        Assert.Empty(run.Stderr);
        Assert.DoesNotContain('\n', run.Stdout.TrimEnd('\r', '\n'));
        Assert.Equal(["skill", "outputs"], result.Select(property => property.Key));
        Assert.Equal("aspose-foss", (string?)result["skill"]);
        Assert.Equal(
            InstalledFiles.Select(name => InSkill(workspace.Root, name)).Select(path => (path, new FileInfo(path).Length)),
            result["outputs"]!.AsArray().Select(file => ((string)file!["path"]!, (long)file["sizeBytes"]!)));
    }

    [Fact]
    public void The_index_is_utf8_without_a_bom_with_lf_line_ends_and_no_marker_left()
    {
        using var workspace = new Workspace();
        Expect.Success(Install(workspace.Root));

        byte[] bytes = File.ReadAllBytes(InSkill(workspace.Root, Index));

        string text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        Assert.StartsWith("---\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain("{{", text);
    }

    [Fact]
    public void The_index_names_the_skill_and_describes_it_with_the_installed_products_descriptions()
    {
        using var workspace = new Workspace();
        Expect.Success(Install(workspace.Root));

        Dictionary<string, string> header = ReadIndex(workspace.Root).Header;

        Assert.Equal("aspose-foss", header["name"]);
        string description = header["description"];
        Assert.All([Zeta, Alpha], product => Assert.Contains(product.Description.TrimEnd('.'), description));
        Assert.All([WithoutCommands, WithoutPage], product => Assert.DoesNotContain(product.Description.TrimEnd('.'), description));
        Assert.InRange(description.Length, 1, 1024);
        Assert.DoesNotContain('<', description);
        Assert.DoesNotContain('>', description);
    }

    [Fact]
    public void The_index_points_to_each_installed_page_in_the_products_order_and_to_no_other()
    {
        using var workspace = new Workspace();
        Expect.Success(Install(workspace.Root));

        string body = ReadIndex(workspace.Root).Body;

        Assert.Equal(["zeta.md", "alpha.md"], Regex.Matches(body, @"[\w-]+\.md\b").Select(match => match.Value).Where(name => name != Index).Distinct());
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("schema")]
    [InlineData("schema toy/shape")]
    [InlineData("toy --help")]
    [InlineData("toy shape")]
    public void Nothing_but_skill_install_reads_a_products_page(string line)
    {
        ProductDefinition product = Toy.Product with { SkillPage = () => throw new InvalidOperationException("The page was read.") };

        CliRun run = InProcessCli.Run([product], line.Split(' '));

        Assert.True(run.ExitCode == 0, run.ToString());
    }

    [Theory]
    [MemberData(nameof(OutputTests.Separators), MemberType = typeof(OutputTests))]
    public void A_relative_dir_with_a_trailing_separator_is_that_directory_under_the_current_one(char separator)
    {
        using var workspace = new Workspace();

        JsonObject result = Expect.Success(Toy.RunIn(workspace.Root, Products, "skill", "install", "--dir", "skills" + separator));

        Assert.Equal(InstalledFiles.Select(name => InSkill(workspace.PathOf("skills"), name)), OutputPaths(result));
        Assert.All(OutputPaths(result), path => Assert.True(File.Exists(path), path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_or_blank_dir_is_OPTION_INVALID_and_writes_nothing(string dir)
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.RunIn(workspace.Root, Products, "skill", "install", "--dir", dir), "OPTION_INVALID", 2);

        Assert.Empty(Contents(workspace.Root));
    }

    [Fact]
    public void An_installed_skill_without_overwrite_is_OUTPUT_EXISTS_naming_the_folder_and_stays_as_it_was()
    {
        using var workspace = new Workspace();
        Expect.Success(Install(workspace.Root));
        File.AppendAllText(InSkill(workspace.Root, "zeta.md"), "The user's own line.\n");
        File.Delete(InSkill(workspace.Root, "alpha.md"));
        SortedDictionary<string, string> before = Contents(workspace.Root);

        JsonObject error = Expect.Failure(Install(workspace.Root), "OUTPUT_EXISTS", 5);

        Assert.Equal(workspace.PathOf("aspose-foss"), (string?)error["details"]!["path"]);
        Assert.Equal(before, Contents(workspace.Root));
    }

    [Fact]
    public void Overwrite_renews_every_file_of_this_install_and_leaves_every_other_file_alone()
    {
        using var fresh = new Workspace();
        Expect.Success(Install(fresh.Root));
        using var workspace = new Workspace();
        ProductDefinition old = Product("old", "A product an older version had.", "# old\n");
        Expect.Success(InProcessCli.Run([.. Products, old], "skill", "install", "--dir", workspace.Root));
        File.AppendAllText(InSkill(workspace.Root, "zeta.md"), "The user's own line.\n");
        File.Delete(InSkill(workspace.Root, "alpha.md"));
        File.WriteAllText(InSkill(workspace.Root, "notes.txt"), "The user's own file.");

        JsonObject result = Expect.Success(Install(workspace.Root, "--overwrite"));

        SortedDictionary<string, string> expected = Contents(fresh.Root);
        expected[Path.Combine("aspose-foss", "old.md")] = "# old\n";
        expected[Path.Combine("aspose-foss", "notes.txt")] = "The user's own file.";
        Assert.Equal(expected, Contents(workspace.Root));
        Assert.Equal(InstalledFiles.Select(name => InSkill(workspace.Root, name)), OutputPaths(result));
    }

    // Reading a page happens during the install, so a page is where a rival install can win the race.
    [Fact]
    public void A_folder_that_appears_during_the_install_is_not_replaced_without_overwrite()
    {
        using var workspace = new Workspace();
        ProductDefinition racing = Zeta with
        {
            SkillPage = () =>
            {
                Directory.CreateDirectory(workspace.PathOf("aspose-foss"));
                File.WriteAllText(InSkill(workspace.Root, Index), "rival");
                return ZetaPage;
            },
        };

        JsonObject error = Expect.Failure(InProcessCli.Run([racing], "skill", "install", "--dir", workspace.Root), "OUTPUT_EXISTS", 5);

        Assert.Contains("another writer created it while the command ran.", (string)error["message"]!, StringComparison.Ordinal);
        Assert.Equal(["aspose-foss", Path.Combine("aspose-foss", Index)], Contents(workspace.Root).Keys);
        Assert.Equal("rival", File.ReadAllText(InSkill(workspace.Root, Index)));
    }

    [Theory]
    [InlineData("file")]
    [InlineData("file/skills")]
    [InlineData("file/agent/skills")]
    public void A_dir_that_is_a_file_or_lies_below_one_is_OUTPUT_UNWRITABLE(string dir)
    {
        using var workspace = new Workspace();
        string file = workspace.Write("file", "mine");

        Expect.Failure(Install(workspace.PathOf(dir)), "OUTPUT_UNWRITABLE", 5);

        Assert.Equal("mine", File.ReadAllText(file));
    }

    [Fact]
    public void A_dir_that_cannot_be_written_is_OUTPUT_UNWRITABLE()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            Assert.Skip("Needs Unix file modes and a user they apply to.");
            return;
        }

        using var workspace = new Workspace();
        string dir = Directory.CreateDirectory(workspace.PathOf("skills")).FullName;
        File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Expect.Failure(Install(dir), "OUTPUT_UNWRITABLE", 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_file_in_the_place_of_the_skills_folder_is_OUTPUT_UNWRITABLE_and_stays(bool overwrite)
    {
        using var workspace = new Workspace();
        string file = workspace.Write("aspose-foss", "mine");

        Expect.Failure(overwrite ? Install(workspace.Root, "--overwrite") : Install(workspace.Root), "OUTPUT_UNWRITABLE", 5);

        Assert.Equal("mine", File.ReadAllText(file));
    }

    [Fact]
    public void A_dir_that_is_a_link_is_followed()
    {
        using var workspace = new Workspace();
        string shared = Directory.CreateDirectory(workspace.PathOf("shared")).FullName;
        string link = LinkOrSkip(workspace.PathOf("skills"), shared);

        Expect.Success(Install(link));

        Assert.All(InstalledFiles, name => Assert.True(File.Exists(InSkill(shared, name)), name));
    }

    [Fact]
    public void Overwrite_follows_a_skills_folder_that_is_a_link_and_keeps_the_link()
    {
        using var workspace = new Workspace();
        string shared = Directory.CreateDirectory(workspace.PathOf("shared")).FullName;
        File.WriteAllText(Path.Combine(shared, "zeta.md"), "stale");
        string dir = Directory.CreateDirectory(workspace.PathOf("skills")).FullName;
        string link = LinkOrSkip(Path.Combine(dir, "aspose-foss"), shared);

        Expect.Success(Install(dir, "--overwrite"));

        Assert.Equal(shared, new DirectoryInfo(link).LinkTarget);
        Assert.Equal(InstalledFiles, Contents(shared).Keys);
        Assert.Equal(ZetaPage, File.ReadAllText(Path.Combine(shared, "zeta.md")));
    }

    // A folder in the page's place is refused by every system; only Windows refuses to replace an open file.
    public static TheoryData<string> Obstacles => OperatingSystem.IsWindows() ? ["folder", "open file"] : ["folder"];

    [Theory]
    [MemberData(nameof(Obstacles))]
    public void A_page_that_cannot_be_replaced_is_OUTPUT_UNWRITABLE_naming_it_the_index_stays_and_a_second_run_completes(string obstacle)
    {
        using var workspace = new Workspace();
        Expect.Success(Install(workspace.Root));
        SortedDictionary<string, string> complete = Contents(workspace.Root);
        File.WriteAllText(InSkill(workspace.Root, Index), "old index");
        string page = InSkill(workspace.Root, "alpha.md");

        CliRun run;
        if (obstacle == "folder")
        {
            File.Delete(page);
            Directory.CreateDirectory(page);
            run = Install(workspace.Root, "--overwrite");
            Directory.Delete(page);
        }
        else
        {
            using (new FileStream(page, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                run = Install(workspace.Root, "--overwrite");
            }
        }

        JsonObject error = Expect.Failure(run, "OUTPUT_UNWRITABLE", 5);
        Assert.Equal(page, (string?)error["details"]!["path"]);
        Assert.DoesNotContain(".aspose-foss-", run.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain(".aspose-foss-", (string?)error["details"]?["os"] ?? "", StringComparison.Ordinal);
        Assert.Equal("old index", File.ReadAllText(InSkill(workspace.Root, Index)));
        Expect.Success(Install(workspace.Root, "--overwrite"));
        Assert.Equal(complete, Contents(workspace.Root));
    }

    [Fact]
    public void Without_a_dir_it_is_USAGE_ERROR()
    {
        JsonObject error = Expect.Failure(InProcessCli.Run(Products, "skill", "install"), "USAGE_ERROR", 2);

        // Only a name the host does not know is requested; here one is missing.
        Assert.Null(error["details"]?["requested"]);
    }

    [Fact]
    public void An_unknown_option_is_USAGE_ERROR_naming_it_and_the_options_and_installs_nothing()
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Install(workspace.Root, "--nope"), "USAGE_ERROR", 2);

        Assert.Equal("--nope", (string?)error["details"]!["requested"]);
        Assert.Equal(["--dir", "--overwrite"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.Empty(Contents(workspace.Root));
    }

    [Fact]
    public void Help_gives_the_usual_places_of_an_agents_skills()
    {
        CliRun run = InProcessCli.Run(Products, "skill", "install", "--help");

        Assert.Equal(0, run.ExitCode);
        Assert.Contains(".claude/skills", run.Stdout);
        Assert.Contains(".agents/skills", run.Stdout);
    }

    private static ProductDefinition Product(string id, string description, string page) =>
        Toy.Product with { Id = id, Description = description, SkillPage = () => page };

    private static CliRun Install(string dir, params string[] more) => InProcessCli.Run(Products, ["skill", "install", "--dir", dir, .. more]);

    private static string InSkill(string dir, string name) => Path.Combine(dir, "aspose-foss", name);

    private static IEnumerable<string> OutputPaths(JsonObject result) => result["outputs"]!.AsArray().Select(file => (string)file!["path"]!);

    /// <summary>Everything below a directory by its relative path: a file as one character per byte.</summary>
    private static SortedDictionary<string, string> Contents(string directory) => new(
        Directory.GetFileSystemEntries(directory, "*", SearchOption.AllDirectories).ToDictionary(
            path => Path.GetRelativePath(directory, path),
            path => Directory.Exists(path) ? "(folder)" : Encoding.Latin1.GetString(File.ReadAllBytes(path))),
        StringComparer.Ordinal);

    /// <summary>The index as an agent reads it: YAML frontmatter with one value a line, then Markdown.</summary>
    private static (Dictionary<string, string> Header, string Body) ReadIndex(string dir)
    {
        string[] parts = File.ReadAllText(InSkill(dir, Index)).Split("---\n", 3);
        Assert.True(parts.Length == 3 && parts[0] == "", "The index does not start with frontmatter.");
        Dictionary<string, string> header = parts[1].TrimEnd('\n').Split('\n')
            .Select(line => line.Split(": ", 2))
            .ToDictionary(pair => pair[0], pair => YamlValue(pair[1]));
        return (header, parts[2]);
    }

    /// <summary>Reads a YAML value of one line, and refuses an unquoted one that YAML would not read as that text.</summary>
    private static string YamlValue(string value)
    {
        if (value[0] == '"')
        {
            return (string)JsonNode.Parse(value)!;
        }

        if (value[0] == '\'')
        {
            Assert.Matches(@"\A'([^']|'')*'\z", value);
            return value[1..^1].Replace("''", "'");
        }

        Assert.DoesNotMatch(@"\A[-?:,\[\]{}#&*!|>%@`]|: |:\z| #", value);
        return value;
    }

    private static string LinkOrSkip(string link, string target)
    {
        try
        {
            return Directory.CreateSymbolicLink(link, target).FullName;
        }
        catch (Exception refused) when (OperatingSystem.IsWindows() && refused is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This Windows user may not create symbolic links.");
            throw;
        }
    }
}

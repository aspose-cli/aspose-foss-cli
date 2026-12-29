using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Tests;

// An agent does what the Skill says, so whatever the installed Skill says must work.
public class SkillTests
{
    private const string Index = "SKILL.md";

    private static readonly Lazy<Dictionary<string, string>> Installed = new(Install);

    /// <summary>The installed files by name.</summary>
    private static Dictionary<string, string> Files => Installed.Value;

    private static string[] LinkedPages => [.. Links(Files[Index]).Distinct()];

    /// <summary>The product pages the index links: one for each product, named by its id.</summary>
    public static TheoryData<string> Pages => [.. LinkedPages];

    [Fact]
    public void Every_product_in_schema_has_a_linked_skill_page()
    {
        string[] expected = [.. SchemaProducts().Select(product => $"{product["id"]}.md")];

        Assert.Equal(expected.Order(StringComparer.Ordinal), LinkedPages.Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_example_of_a_product_page_runs_as_written(string page)
    {
        using var workspace = new Workspace();
        Dictionary<string, string> variables = SkillInputs.Prepare(page, workspace);
        Example[] examples = [.. Examples(Files[page])];
        Assert.NotEmpty(examples);

        foreach (Example example in examples)
        {
            string place = $"{page}, line {example.Line}: {example.Command}";
            string[]? args = Split(example.Command);
            Assert.True(args is not null, $"{place}{Environment.NewLine}is not aspose-foss with plain words and double quotes, which every shell reads alike");
            if (Array.IndexOf(args, "--ops") is >= 0 and int ops)
            {
                Assert.True(example.Ops is not null, $"{place}{Environment.NewLine}has no json block above it");
                workspace.Write(args[ops + 1], example.Ops);
            }

            CliRun run = RealCli.RunIn(workspace.Root, variables, args);
            Assert.True(run.ExitCode == 0, $"{place}{Environment.NewLine}{run}");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_ops_document_of_a_product_page_is_run_by_a_command_below_it(string page)
    {
        IEnumerable<string?> run = Examples(Files[page]).Where(example => example.Command.Contains(" --ops ")).Select(example => example.Ops);

        Assert.Equal(Regex.Count(Files[page], "^```json$", RegexOptions.Multiline), run.Distinct().Count());
    }

    // The limits are those of the agents that read the description to decide whether to use the Skill.
    [Fact]
    public void The_description_fits_an_agent_s_limits_and_names_every_extension_the_linked_products_read()
    {
        string description = Regex.Match(Files[Index], "^description: (.+)$", RegexOptions.Multiline).Groups[1].Value.Trim('"');

        Assert.InRange(description.Length, 1, 1024);
        Assert.DoesNotMatch("[<>]", description);
        Assert.All(Links(Files[Index]).Distinct().SelectMany(Extensions), extension => Assert.Matches(Regex.Escape(extension) + @"\b", description));
    }

    [Fact]
    public void Every_relative_link_leads_to_an_installed_file()
    {
        Assert.Empty(Files.Values.SelectMany(Links).Except(Files.Keys));
    }

    [Fact]
    public void No_file_has_a_marker_left_or_more_than_150_lines()
    {
        Assert.All(Files, file =>
        {
            Assert.DoesNotContain("{{", file.Value);
            Assert.InRange(file.Value.TrimEnd('\n').Split('\n').Length, 1, 150);
        });
    }

    [Fact]
    public void Every_option_the_skill_names_in_code_is_an_option_in_its_scope()
    {
        string[] global = ["--help", "--version"];
        Dictionary<(string Product, string Command), HashSet<string>> byCommand = [];
        Dictionary<string, HashSet<string>> byProduct = [];
        foreach (JsonObject product in SchemaProducts())
        {
            string id = (string)product["id"]!;
            HashSet<string> productOptions = [.. global];
            foreach (JsonNode? command in product["commands"]!.AsArray())
            {
                string name = (string)command!["name"]!;
                HashSet<string> commandOptions = [.. global, .. Options([id, name])];
                byCommand[(id, name)] = commandOptions;
                productOptions.UnionWith(commandOptions);
            }

            byProduct[id] = productOptions;
        }

        HashSet<string> allOptions = [.. global, .. Options(["skill", "install"]), .. byProduct.Values.SelectMany(options => options)];

        List<string> checkedOptions = [];
        List<string> violations = [];
        foreach ((string file, string text) in Files)
        {
            HashSet<string> scope = file == Index ? allOptions : byProduct[Path.GetFileNameWithoutExtension(file)];
            foreach (Match code in Regex.Matches(text, "```.*?```|`[^`\n]+`", RegexOptions.Singleline))
            {
                foreach (string line in code.Value.Split('\n'))
                {
                    HashSet<string> lineScope = scope;
                    if (file != Index
                        && Regex.Match(line, @"^\s*aspose-foss\s+(?<product>[a-z]+)\s+(?<command>[a-z-]+)(?:\s|$)") is { Success: true } invocation
                        && byCommand.TryGetValue((invocation.Groups["product"].Value, invocation.Groups["command"].Value), out HashSet<string>? explicitCommand))
                    {
                        lineScope = explicitCommand;
                    }

                    foreach (Match option in Regex.Matches(line, @"(?<![\w-])--[a-z][a-z-]*"))
                    {
                        checkedOptions.Add(option.Value);
                        if (!lineScope.Contains(option.Value))
                        {
                            violations.Add($"{file}: {option.Value}");
                        }
                    }
                }
            }
        }

        Assert.NotEmpty(checkedOptions);
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations.Distinct()));
    }

    private static IEnumerable<JsonObject> SchemaProducts() =>
        RealCli.Run("schema").Result["products"]!.AsArray().Select(product => product!.AsObject());

    private static Dictionary<string, string> Install()
    {
        using var workspace = new Workspace();
        Expect.Success(RealCli.Run("skill", "install", "--dir", workspace.Root));
        return Directory.GetFiles(workspace.PathOf("aspose-foss")).ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
    }

    /// <summary>The targets of the Markdown links that are not web addresses, without their anchors.</summary>
    private static IEnumerable<string> Links(string text) =>
        Regex.Matches(text, @"\]\((?![a-z]+:|#)([^)#]+)").Select(link => link.Groups[1].Value);

    /// <summary>The extensions of the files a product reads.</summary>
    private static IEnumerable<string> Extensions(string page) =>
        RealCli.Run("schema", $"{Path.GetFileNameWithoutExtension(page)}/read").Result["parameters"]!.AsArray()
            .Single(parameter => (string?)parameter!["name"] == "file")!["formats"]!.AsArray()
            .SelectMany(format => format!["extensions"]!.AsArray())
            .Select(extension => (string)extension!);

    /// <summary>Every option a command takes, as the refusal of an unknown one lists them.</summary>
    private static IEnumerable<string> Options(string[] command) =>
        Expect.Strings(RealCli.Run([.. command, "--no-such-option"]).Error["details"]!["available"]);

    /// <summary>A line of a sh block: its number in the page, and the nearest json block above it.</summary>
    private sealed record Example(int Line, string Command, string? Ops);

    private static IEnumerable<Example> Examples(string page)
    {
        string[] lines = page.Split('\n');
        string? block = null;
        string? ops = null;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("```", StringComparison.Ordinal))
            {
                block = block is null ? lines[i][3..] : null;
                ops = block == "json" ? "" : ops;
            }
            else if (block == "json")
            {
                ops += lines[i] + "\n";
            }
            else if (block == "sh" && lines[i] != "")
            {
                yield return new Example(i + 1, lines[i], ops);
            }
        }
    }

    /// <summary>The arguments of an aspose-foss line, or null when a shell could read it in another way than this does.</summary>
    private static string[]? Split(string command)
    {
        Match line = Regex.Match(command, """\Aaspose-foss(?: +(?<word>[A-Za-z0-9_./:-]+|"[^"$`\\!%]*")(?= |\z))+\z""");
        return line.Success ? [.. line.Groups["word"].Captures.Select(word => word.Value.Trim('"'))] : null;
    }
}

using System.CommandLine;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// The host's own command that installs the agent Skill. A new folder is published whole; in an
/// existing one each file is replaced on its own, so whatever else the folder holds stays.
/// </summary>
internal static class SkillCommand
{
    private const string Skill = "aspose-foss";

    public static Command Create(IReadOnlyList<ProductDefinition> products, TextWriter output)
    {
        var directory = new Option<string>("--dir")
        {
            Required = true,
            HelpName = "path",
            Description = "The directory an agent keeps its Skills in, in a project or in the home directory: .claude/skills for Claude Code, .agents/skills for Codex. It is created when missing.",
        };
        var overwrite = new Option<bool>("--overwrite") { Description = $"Replace the files of this Skill when the folder {Skill} exists; other files in it stay." };
        var install = new Command("install", $"Write the Skill into the folder {Skill} of the directory --dir names.") { directory, overwrite };
        install.SetAction(parsed =>
        {
            string folder = Path.Combine(Inputs.DirectoryPath(parsed.GetValue(directory)!), Skill);
            Wire.WriteLine(output, Install(folder, SkillFiles.Of(products), parsed.GetValue(overwrite)));
            return 0;
        });
        return new Command("skill", "Install the Skill that teaches an AI agent to use this command line.") { install };
    }

    private static JsonObject Install(string folder, IReadOnlyList<SkillFile> files, bool overwrite)
    {
        if (File.Exists(folder))
        {
            throw new CliError(ErrorCode.OUTPUT_UNWRITABLE, $"{folder} is a file, not a folder.", new JsonObject { ["path"] = folder });
        }

        if (!Directory.Exists(folder))
        {
            return Write(new OutputTarget(OutputKind.Directory, folder, Overwrite: false), files);
        }

        return overwrite ? Replace(folder, files) : throw OutputTarget.Exists(folder, "give --overwrite to replace the files of this Skill in it.");
    }

    private static JsonObject Replace(string folder, IReadOnlyList<SkillFile> files)
    {
        var written = new List<JsonNode>();
        foreach (SkillFile file in files)
        {
            var target = new OutputTarget(OutputKind.File, Path.Combine(folder, file.Name), Overwrite: true);
            written.Add(Write(target, [file])["output"]!.DeepClone());
        }

        JsonObject result = Result();
        result["outputs"] = new JsonArray([.. written.OrderBy(output => (string)output["path"]!, StringComparer.Ordinal)]);
        return result;
    }

    private static JsonObject Write(OutputTarget target, IReadOnlyList<SkillFile> files) => target.Produce(stage =>
    {
        try
        {
            foreach (SkillFile file in files)
            {
                File.WriteAllText(Path.Combine(stage, file.Name), file.Text);
            }
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.OUTPUT_UNWRITABLE, $"Cannot write {target.Path}.", target.Path, cause);
        }

        return Result();
    });

    private static JsonObject Result() => new() { ["skill"] = Skill };
}

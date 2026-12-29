using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>The output options as the caller wrote them; an option the command does not have is null.</summary>
internal sealed record OutputRequest(string? Out, string? OutDir, bool Overwrite);

/// <summary>
/// Where a command's output goes, checked before the command runs. The command writes into a stage
/// beside the target; one rename publishes it, so a failure leaves the target as it was.
/// </summary>
internal sealed record OutputTarget(OutputKind Kind, string Path, bool Overwrite)
{
    /// <summary>The name the command writes in the stage; a directory output names its own files.</summary>
    public string? FileName => Kind == OutputKind.File ? System.IO.Path.GetFileName(Path) : null;

    /// <param name="kind">What the command writes for the format the caller chose.</param>
    /// <param name="writes">The formats a file output may have; null when the command accepts any extension.</param>
    public static OutputTarget? Plan(OutputKind kind, OutputRequest request, IReadOnlyList<Format>? writes) => kind switch
    {
        OutputKind.None => null,
        OutputKind.File => ForFile(request, writes),
        OutputKind.Directory => ForDirectory(request),
    };

    public static bool MayWriteFileSet(CommandSpec spec) =>
        spec.Parameters.Any(parameter => ChoosesOutput(parameter) && parameter.Formats!.Any(format => format.FileSet));

    /// <summary>Whether the format a caller gives this parameter decides what the command writes; a repeated one names several, so it decides nothing.</summary>
    public static bool ChoosesOutput(Parameter parameter) => parameter.Kind == ParameterKind.Format && !parameter.Repeatable;

    /// <summary>The host-added output options for a command, shared by the CLI parser and <c>schema</c>.</summary>
    public static IReadOnlyList<Parameter> OptionsFor(CommandSpec spec)
    {
        if (spec.Output == OutputKind.None)
        {
            return [];
        }

        bool file = spec.Output == OutputKind.File;
        bool directory = spec.Output == OutputKind.Directory || (file && MayWriteFileSet(spec));
        List<Parameter> options = [];
        if (file)
        {
            options.Add(new("out", "The file to write.", ParameterKind.Text) { Required = !directory });
            options.Add(new("overwrite", "Replace the file --out names when it exists.", ParameterKind.Flag));
        }

        if (directory)
        {
            options.Add(new("out-dir", "The new directory to write the files into.", ParameterKind.Text) { Required = !file });
        }

        return options;
    }

    /// <summary>Has the stage filled, then publishes it.</summary>
    /// <param name="fill">
    /// Writes into the stage it is given and returns the result, already as JSON: a result that cannot
    /// be written never leaves a published target behind.
    /// </param>
    public JsonObject Produce(Func<string, JsonObject> fill)
    {
        string stage = CreateStage();
        try
        {
            CheckName(stage);
            JsonObject result;
            try
            {
                result = fill(stage);
            }
            catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
            {
                throw Unwritable($"Cannot write {Path}.", stage, cause);
            }

            Publish(stage, result);
            return result;
        }
        finally
        {
            Remove(stage);
        }
    }

    private string CreateStage()
    {
        string stage = System.IO.Path.Combine(Parent(Path), ".aspose-foss-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            Directory.CreateDirectory(stage);
            return stage;
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Unwritable($"Cannot write beside {Path}.", stage, cause);
        }
    }

    // A name the file system does not take, too long or with a character it refuses, would otherwise fail only
    // when the command saves, as an engine error about the stage.
    private void CheckName(string stage)
    {
        if (Kind != OutputKind.File)
        {
            return;
        }

        // On NTFS a colon names a stream of another file, which the file system creates without a complaint and
        // a rename cannot publish.
        if (FileName!.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new CliError(ErrorCode.OUTPUT_UNWRITABLE, $"Cannot create {Path}: its name holds a character this system does not take in a file name.",
                new JsonObject { ["path"] = Path });
        }

        string staged = System.IO.Path.Combine(stage, FileName);
        try
        {
            File.Create(staged).Dispose();
            File.Delete(staged);
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Unwritable($"Cannot create {Path}.", stage, cause);
        }
    }

    // The system's words name the stage, which the caller never gave; they name the target instead.
    private CliError Unwritable(string message, string stage, Exception cause) => Refusals.FileSystem(ErrorCode.OUTPUT_UNWRITABLE, message, Path,
        cause.Message.Replace(FileName is null ? stage : System.IO.Path.Combine(stage, FileName), Path, StringComparison.Ordinal).Replace(stage, Path, StringComparison.Ordinal));

    // Adds output or outputs to the result. Sizes are read in the stage: after the rename another
    // invocation may already have replaced the target.
    private void Publish(string stage, JsonObject result)
    {
        if (Kind == OutputKind.File)
        {
            string staged = System.IO.Path.Combine(stage, FileName!);
            long size = new FileInfo(staged).Length;
            Rename(stage, () =>
            {
                if (Overwrite)
                {
                    File.Move(staged, Path, overwrite: true);
                    return;
                }

                NoReplaceRename.Move(staged, Path, directory: false);
            });
            result["output"] = Describe(Path, size);
            return;
        }

        var files = Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)
            .Select(file => (Path: System.IO.Path.Combine(Path, System.IO.Path.GetRelativePath(stage, file)), Size: new FileInfo(file).Length))
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToList();
        Rename(stage, () => NoReplaceRename.Move(stage, Path, directory: true));
        result["outputs"] = new JsonArray([.. files.Select(file => Describe(file.Path, file.Size))]);
    }

    // After a published file the stage is empty; after a failure it holds whatever the command left.
    private static void Remove(string stage)
    {
        try
        {
            if (Directory.Exists(stage))
            {
                Directory.Delete(stage, recursive: true);
            }
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
            // Another process holds it. What the command did is decided already: a stage left behind
            // neither undoes a published output nor may hide the error of a failed command.
        }
    }

    private void Rename(string stage, Action rename)
    {
        try
        {
            rename();
        }
        catch (IOException) when (!Overwrite && (System.IO.Path.Exists(Path) || IsLink(Path)))
        {
            throw Exists(Path, "another writer created it while the command ran.");
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Unwritable($"Cannot publish {Path}.", stage, cause);
        }
    }

    private static OutputTarget ForFile(OutputRequest request, IReadOnlyList<Format>? writes)
    {
        if (request.OutDir is not null)
        {
            throw Refusals.Invalid("The chosen format writes one file: give --out instead of --out-dir.", "--out-dir");
        }

        if (request.Out is null)
        {
            throw new CliError(ErrorCode.USAGE_ERROR, "Option '--out' is required.");
        }

        string path = Inputs.FilePath(request.Out);
        if (Directory.Exists(path))
        {
            throw Exists(path, "a directory is in the way.");
        }

        string extension = System.IO.Path.GetExtension(path);
        if (writes is { Count: > 0 } && !writes.Any(format => format.Matches(path)))
        {
            string message = writes.Count == 1
                ? $"--out must have an extension of the format {writes[0].Id}, not '{extension}'."
                : $"--out has '{extension}', which is not an extension of a format this command writes.";
            throw Refusals.Undeclared(ErrorCode.FORMAT_UNSUPPORTED, message, extension, writes.SelectMany(static format => format.Extensions));
        }

        if ((File.Exists(path) || IsLink(path)) && !request.Overwrite)
        {
            throw Exists(path, "give --overwrite to replace it.");
        }

        return new OutputTarget(OutputKind.File, RequireParent(path), request.Overwrite);
    }

    private static OutputTarget ForDirectory(OutputRequest request)
    {
        if (request.Out is not null || request.Overwrite)
        {
            string given = request.Out is not null ? "--out" : "--overwrite";
            throw Refusals.Invalid("The chosen format writes a set of files: give --out-dir, which never replaces an existing directory.", given);
        }

        if (request.OutDir is null)
        {
            throw new CliError(ErrorCode.USAGE_ERROR, "Option '--out-dir' is required.");
        }

        string path = Inputs.DirectoryPath(request.OutDir);
        if (System.IO.Path.Exists(path) || IsLink(path))
        {
            throw Exists(path, "a directory output is never overwritten.");
        }

        return new OutputTarget(OutputKind.Directory, RequireParent(path), Overwrite: false);
    }

    // Path.Exists / File.Exists follow symlinks on Windows and return false for a dangling link, while rename refuses EEXIST.
    private static bool IsLink(string path) => new FileInfo(path).LinkTarget is not null;

    private static string RequireParent(string path) => Directory.Exists(Parent(path))
        ? path
        : throw new CliError(ErrorCode.OUTPUT_UNWRITABLE, $"The directory of {path} does not exist.", new JsonObject { ["path"] = path });

    private static string Parent(string path) => System.IO.Path.GetDirectoryName(path)!;

    public static CliError Exists(string path, string why) =>
        new(ErrorCode.OUTPUT_EXISTS, $"{path} already exists; {why}", new JsonObject { ["path"] = path });

    private static JsonObject Describe(string path, long size) => new() { ["path"] = path, ["sizeBytes"] = size };
}

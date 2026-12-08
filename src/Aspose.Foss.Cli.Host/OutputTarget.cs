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
    /// <param name="writes">The format a file output must have; null when the command decides it.</param>
    public static OutputTarget? Plan(OutputKind kind, OutputRequest request, Format? writes) => kind switch
    {
        OutputKind.None => null,
        OutputKind.File => ForFile(request, writes),
        OutputKind.Directory => ForDirectory(request),
    };

    public string CreateStage()
    {
        string stage = System.IO.Path.Combine(Parent(Path), ".aspose-foss-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            Directory.CreateDirectory(stage);
            return stage;
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.OUTPUT_UNWRITABLE, $"Cannot write beside {Path}.", Path, cause);
        }
    }

    /// <summary>Moves the staged output to the target and adds <c>output</c> or <c>outputs</c> to the result.</summary>
    public void Publish(string stage, JsonObject result)
    {
        try
        {
            Move(stage);
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.OUTPUT_UNWRITABLE, $"Cannot publish {Path}.", Path, cause);
        }

        if (Kind == OutputKind.File)
        {
            result["output"] = Describe(Path);
            return;
        }

        string[] files = [.. Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
        result["outputs"] = new JsonArray([.. files.Select(Describe)]);
    }

    /// <summary>After a published file the stage is empty; after a failure it holds whatever the command left.</summary>
    public static void Remove(string stage)
    {
        if (Directory.Exists(stage))
        {
            Directory.Delete(stage, recursive: true);
        }
    }

    private void Move(string stage)
    {
        if (Kind == OutputKind.File)
        {
            File.Move(System.IO.Path.Combine(stage, FileName!), Path, Overwrite);
            return;
        }

        Directory.Move(stage, Path);
    }

    private static OutputTarget ForFile(OutputRequest request, Format? writes)
    {
        if (request.OutDir is not null)
        {
            throw Refusals.Invalid("The chosen format writes one file: give --out instead of --out-dir.", "--out-dir");
        }

        if (request.Out is null)
        {
            throw new CliError(ErrorCode.USAGE_ERROR, "Option '--out' is required.");
        }

        string path = System.IO.Path.GetFullPath(request.Out);
        string extension = System.IO.Path.GetExtension(path);
        if (writes is not null && !writes.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw Refusals.Undeclared(ErrorCode.FORMAT_UNSUPPORTED, $"--out must have an extension of the format {writes.Id}, not '{extension}'.", extension, writes.Extensions);
        }

        if (Directory.Exists(path) || (File.Exists(path) && !request.Overwrite))
        {
            throw Exists(path, Directory.Exists(path) ? "a directory is in the way." : "give --overwrite to replace it.");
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

        string path = System.IO.Path.GetFullPath(request.OutDir);
        if (System.IO.Path.Exists(path))
        {
            throw Exists(path, "a directory output is never overwritten.");
        }

        return new OutputTarget(OutputKind.Directory, RequireParent(path), Overwrite: false);
    }

    private static string RequireParent(string path) => Directory.Exists(Parent(path))
        ? path
        : throw new CliError(ErrorCode.OUTPUT_UNWRITABLE, $"The directory of {path} does not exist.", new JsonObject { ["path"] = path });

    private static string Parent(string path) => System.IO.Path.GetDirectoryName(path)!;

    private static CliError Exists(string path, string why) =>
        new(ErrorCode.OUTPUT_EXISTS, $"{path} already exists; {why}", new JsonObject { ["path"] = path });

    private static JsonObject Describe(string path) => new() { ["path"] = path, ["sizeBytes"] = new FileInfo(path).Length };
}

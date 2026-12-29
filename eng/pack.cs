// dotnet run eng/pack.cs [-- <rid>...]
// Makes the packages in artifacts/: the .NET tool, and for each selected system (all four by default) an archive that needs no .NET.
#:property PublishAot=false
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;

string[] allRids = ["win-x64", "linux-x64", "linux-arm64", "osx-arm64"];
string[] rids = args.Length == 0 ? allRids : [.. args.Distinct(StringComparer.Ordinal)];
string[] unknown = [.. rids.Except(allRids, StringComparer.Ordinal)];
if (unknown.Length > 0)
{
    Console.Error.WriteLine($"Unknown runtime identifier(s): {string.Join(", ", unknown)}. Supported: {string.Join(", ", allRids)}.");
    return 1;
}

string root = Path.GetFullPath("..", (string)AppContext.GetData("EntryPointFileDirectoryPath")!);
string artifacts = Path.Combine(root, "artifacts");
string project = Path.Combine(root, "src", "Aspose.Foss.Cli", "Aspose.Foss.Cli.csproj");

try
{
    Clean("Aspose.Foss.Cli.*.nupkg");
    Dotnet("pack", project, "--configuration", "Release", "--output", artifacts);

    // The folder in an archive has no version in its name: a newer one takes its place, and the PATH stays as it is.
    string archive = Path.Combine(artifacts, $"aspose-foss-{Dotnet("msbuild", project, "-getProperty:Version").Trim()}");
    string stage = Directory.CreateTempSubdirectory("aspose-foss-pack-").FullName;
    try
    {
        string folder = Path.Combine(stage, "aspose-foss");
        foreach (string rid in rids)
        {
            Publish(rid, folder);
            if (rid.StartsWith("win-", StringComparison.Ordinal))
            {
                Clean($"aspose-foss-*-{rid}.zip");
                ZipFile.CreateFromDirectory(folder, $"{archive}-{rid}.zip", CompressionLevel.Optimal, includeBaseDirectory: true);
            }
            else
            {
                Clean($"aspose-foss-*-{rid}.tar.gz");
                Tar($"{archive}-{rid}.tar.gz", stage, folder);
            }

            Directory.Delete(folder, recursive: true);
        }
    }
    finally
    {
        if (Directory.Exists(stage))
        {
            Directory.Delete(stage, recursive: true);
        }
    }
}
catch (DotnetException failed)
{
    return failed.ExitCode;
}

foreach (FileInfo package in new DirectoryInfo(artifacts).GetFiles())
{
    Console.WriteLine($"{package.Length / 1e6,5:0.0} MB  {package.FullName}");
}

return 0;

void Clean(string pattern)
{
    if (!Directory.Exists(artifacts))
    {
        return;
    }

    foreach (string stale in Directory.GetFiles(artifacts, pattern))
    {
        File.Delete(stale);
    }
}

void Publish(string system, string output) =>
    Dotnet("publish", project, "--configuration", "Release", "--runtime", system, "--self-contained", "--output", output);

// Written entry by entry, so that the executable can be run after unpacking, also when Windows made the archive.
static void Tar(string path, string stage, string folder)
{
    using var tar = new TarWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal));
    foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        using FileStream data = File.OpenRead(file);
        tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, Path.GetRelativePath(stage, file).Replace(Path.DirectorySeparatorChar, '/'))
        {
            DataStream = data,
            Mode = (UnixFileMode)Convert.ToInt32(Path.GetFileName(file) is "aspose-foss" or "createdump" ? "755" : "644", 8),
        });
    }
}

static string Dotnet(params string[] arguments)
{
    using Process process = Process.Start(new ProcessStartInfo("dotnet", arguments) { RedirectStandardOutput = true })!;
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        Console.Error.WriteLine(output);
        throw new DotnetException(process.ExitCode);
    }

    return output;
}

sealed class DotnetException(int exitCode) : Exception
{
    public int ExitCode { get; } = exitCode;
}

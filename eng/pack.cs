// dotnet run eng/pack.cs
// Makes the packages in artifacts/: the .NET tool, and for each tested system an archive that needs no .NET.
#:property PublishAot=false
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;

string root = Path.GetFullPath("..", (string)AppContext.GetData("EntryPointFileDirectoryPath")!);
string artifacts = Path.Combine(root, "artifacts");
string project = Path.Combine(root, "src", "Aspose.Foss.Cli", "Aspose.Foss.Cli.csproj");

if (Directory.Exists(artifacts))
{
    Directory.Delete(artifacts, recursive: true);
}

Dotnet("pack", project, "--configuration", "Release", "--output", artifacts);

// The folder in an archive has no version in its name: a newer one takes its place, and the PATH stays as it is.
string folder = Path.Combine(artifacts, "aspose-foss");
string archive = Path.Combine(artifacts, $"aspose-foss-{Dotnet("msbuild", project, "-getProperty:Version").Trim()}");

Publish("win-x64");
ZipFile.CreateFromDirectory(folder, $"{archive}-win-x64.zip", CompressionLevel.Optimal, includeBaseDirectory: true);

Publish("linux-x64");
Tar($"{archive}-linux-x64.tar.gz");

Directory.Delete(folder, recursive: true);

foreach (FileInfo package in new DirectoryInfo(artifacts).GetFiles())
{
    Console.WriteLine($"{package.Length / 1e6,5:0.0} MB  {package.FullName}");
}

void Publish(string system)
{
    if (Directory.Exists(folder))
    {
        Directory.Delete(folder, recursive: true);
    }

    Dotnet("publish", project, "--configuration", "Release", "--runtime", system, "--self-contained", "--output", folder);
}

// Written entry by entry, so that the executable can be run after unpacking, also when Windows made the archive.
void Tar(string path)
{
    using var tar = new TarWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal));
    foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        using FileStream data = File.OpenRead(file);
        tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, Path.GetRelativePath(artifacts, file).Replace(Path.DirectorySeparatorChar, '/'))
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
        Environment.Exit(process.ExitCode);
    }

    return output;
}

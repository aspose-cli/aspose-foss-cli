namespace Aspose.Foss.Cli.TestKit;

/// <summary>A new, empty temporary directory that is removed with everything in it on dispose.</summary>
public sealed class Workspace : IDisposable
{
    public string Root { get; } = CreateRoot();

    public string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>Writes a file in the workspace and returns its full path.</summary>
    public string Write(string name, string text)
    {
        string path = PathOf(name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <inheritdoc cref="Write(string, string)"/>
    public string Write(string name, byte[] bytes)
    {
        string path = PathOf(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private static string CreateRoot()
    {
        string path = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "aspose-foss-tests", Guid.NewGuid().ToString("N"))).FullName;
        if (!OperatingSystem.IsMacOS())
        {
            return path;
        }

        // macOS temp directories live under symlinks (/var -> /private/var); getcwd resolves them, so Root must too.
        string current = "/";
        foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (Directory.ResolveLinkTarget(current, returnFinalTarget: true) is { } target)
            {
                current = target.FullName;
            }
        }

        return current;
    }
}

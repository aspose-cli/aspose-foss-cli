using Xunit;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// References for a test to plant in a document, each of which notices being followed: a web address on
/// a loopback listener, a file in the document's own directory, a file at an absolute path outside it
/// and, on Windows, a UNC path. A file counts as touched when it is opened, whether or not its content is
/// used; asking only for its attributes or whether it exists is not an open.
/// </summary>
public sealed class Canaries : IDisposable
{
    private readonly LoopbackListener listener = new();
    private readonly Workspace outside = new();
    private readonly List<FileCanary> files = [];

    /// <param name="directory">The directory of the document the references are planted in.</param>
    /// <param name="fileName">The name of each canary file, with the extension the document's reference expects.</param>
    public Canaries(string directory, string fileName)
    {
        Url = listener.Url + fileName;
        Sibling = Plant(FileCanary.At(Path.Combine(directory, fileName)));
        Outside = Plant(FileCanary.At(outside.PathOf(fileName)));
        Unc = OperatingSystem.IsWindows() ? Plant(FileCanary.Unc()) : null;
    }

    public string Url { get; }

    public string Sibling { get; }

    public string Outside { get; }

    /// <summary>A path on <c>\\127.0.0.1</c>; null outside Windows.</summary>
    public string? Unc { get; }

    /// <summary>The references that were followed so far.</summary>
    public IReadOnlyList<string> Touched() =>
        [.. listener.Connections > 0 ? [Url] : Array.Empty<string>(), .. files.Where(file => file.Opened).Select(file => file.Path)];

    public void AssertUntouched()
    {
        IReadOnlyList<string> touched = Touched();
        Assert.True(touched.Count == 0, $"followed what the document refers to: {string.Join(", ", touched)}");
    }

    public void Dispose()
    {
        files.ForEach(file => file.Dispose());
        outside.Dispose();
        listener.Dispose();
    }

    private string Plant(FileCanary file)
    {
        files.Add(file);
        return file.Path;
    }
}

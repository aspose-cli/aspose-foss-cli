namespace Aspose.Foss.Cli.Core;

/// <summary>A file format a product declares. Two formats are the same when their ids are.</summary>
/// <param name="Id">The name a caller writes, such as <c>pdf</c>.</param>
/// <param name="Extensions">The file extensions that mean this format, each with its dot.</param>
public sealed record Format(string Id, params string[] Extensions)
{
    /// <summary>Writing this format produces a set of files, so the output is a directory.</summary>
    public bool FileSet { get; init; }

    /// <summary>Whether a path has an extension of this format.</summary>
    public bool Matches(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public bool Equals(Format? other) => other is not null && Id == other.Id;

    public override int GetHashCode() => Id.GetHashCode();
}

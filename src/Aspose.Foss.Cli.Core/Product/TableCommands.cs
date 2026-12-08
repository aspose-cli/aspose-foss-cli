namespace Aspose.Foss.Cli.Core;

/// <summary>
/// The four commands every product's table gives: ordinary commands, built from a product's
/// <see cref="DocumentAccess{T}"/>. A product lists the ones it offers.
/// </summary>
public static class TableCommands
{
    public static CommandSpec Read<T>(DocumentAccess<T> access) => throw new NotImplementedException();

    public static CommandSpec Search<T>(DocumentAccess<T> access) => throw new NotImplementedException();

    /// <summary>Needs <see cref="DocumentAccess{T}.Create"/> and <see cref="DocumentAccess{T}.Save"/>.</summary>
    public static CommandSpec Create<T>(DocumentAccess<T> access) => throw new NotImplementedException();

    /// <summary>Needs <see cref="DocumentAccess{T}.Save"/>.</summary>
    public static CommandSpec Edit<T>(DocumentAccess<T> access) => throw new NotImplementedException();
}

/// <param name="Next">The address to read from for the next window; null when nothing remains.</param>
public sealed record ReadResult(string Format, bool Encrypted, IReadOnlyList<Item> Objects, string? Next);

/// <inheritdoc cref="ReadResult"/>
public sealed record SearchResult(string Format, bool Encrypted, IReadOnlyList<Hit> Hits, string? Next);

/// <param name="Encrypted">Whether the file that was written is encrypted.</param>
/// <param name="Ops">One report for each operation, in the order of the operations.</param>
public sealed record EditResult(string Format, bool Encrypted, IReadOnlyList<OpReport> Ops);

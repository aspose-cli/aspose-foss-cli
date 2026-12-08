namespace Aspose.Foss.Cli.Core;

/// <summary>How one engine opens, creates and saves its documents, and the table that names what is in them.</summary>
/// <param name="Table">Built on use.</param>
/// <param name="Formats">The formats <paramref name="Open"/> reads. An edit writes its input's own format.</param>
/// <param name="Passwords">Whether the engine opens and saves with a password. When it does not, the table commands have no password option.</param>
/// <param name="Create">An empty document of a format. Without it the product has no <c>create</c>.</param>
/// <param name="Save">Without it the product has neither <c>create</c> nor <c>edit</c>.</param>
public sealed record DocumentAccess<T>(
    Func<DocumentTable<T>> Table,
    IReadOnlyList<Format> Formats,
    bool Passwords,
    Func<OpenRequest, ILease<T>> Open,
    Func<Format, ILease<T>>? Create = null,
    Action<T, SaveRequest>? Save = null);

/// <summary>An open engine document. Disposing it releases the engine's hold on the file.</summary>
public interface ILease<out T> : IDisposable
{
    T Document { get; }

    /// <summary>
    /// The format the engine recognized, where it can tell; otherwise the one the extension states.
    /// A recognized format that differs from the extension's is refused.
    /// </summary>
    Format Format { get; }

    /// <summary>Whether the file was encrypted. An input that was not stays unencrypted even when a password was given.</summary>
    bool Encrypted { get; }
}

public sealed record OpenRequest(string Path, Secret? Password, Action<Warning> Warn);

/// <param name="Format">Always stated: no engine guesses it from the path.</param>
public sealed record SaveRequest(string Path, Format Format, Secret? Password, Action<Warning> Warn);

namespace Aspose.Foss.Cli.Core;

/// <summary>How one engine opens, creates and saves its documents, and the table that names what is in them.</summary>
/// <param name="Table">Built on use.</param>
/// <param name="Formats">The formats <paramref name="Open"/> reads. An edit writes its input's own format.</param>
/// <param name="Passwords">Whether the engine opens and saves with a password. When it does not, the table commands have no password option.</param>
/// <param name="Create">An empty document of a format.</param>
public sealed record DocumentAccess<T>(
    Func<DocumentTable<T>> Table,
    IReadOnlyList<Format> Formats,
    bool Passwords,
    Func<OpenRequest, Lease<T>> Open,
    Func<Format, Lease<T>> Create,
    Action<T, SaveRequest> Save)
    where T : IDisposable;

/// <summary>An open engine document. Disposing it releases the engine's hold on the file.</summary>
/// <param name="encrypted">Whether the file was encrypted. An input that was not stays unencrypted even when a password was given.</param>
public sealed class Lease<T>(T document, bool encrypted = false) : IDisposable
    where T : IDisposable
{
    public T Document { get; } = document;

    public bool Encrypted { get; } = encrypted;

    public void Dispose() => Document.Dispose();
}

public sealed record OpenRequest(string Path, Secret? Password, Action<Warning> Warn);

/// <param name="Format">Always stated: no engine guesses it from the path.</param>
public sealed record SaveRequest(string Path, Format Format, Secret? Password, Action<Warning> Warn);

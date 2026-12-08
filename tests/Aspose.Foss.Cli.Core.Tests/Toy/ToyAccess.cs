using System.Text.Json;

namespace Aspose.Foss.Cli.Core.Tests.Toy;

public sealed class ToyPasswordException(string message) : Exception(message);

public sealed class ToyLease(ToyDoc document, Format format, bool encrypted) : ILease<ToyDoc>
{
    public ToyDoc Document { get; } = document;

    public Format Format { get; } = format;

    public bool Encrypted { get; } = encrypted;

    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;
}

// The toy engine's open, create and save, recording what the commands asked of it.
public sealed class ToyEngine
{
    public List<ToyLease> Leases { get; } = [];

    public List<OpenRequest> Opens { get; } = [];

    public List<Format> Creates { get; } = [];

    public List<SaveRequest> Saves { get; } = [];

    public DocumentAccess<ToyDoc> Access(bool passwords = true, Func<DocumentTable<ToyDoc>>? table = null) =>
        new(table ?? ToyTable.Build, [ToyFormats.Toy, ToyFormats.ToyX], passwords, Open, Create, Save);

    private ToyLease Open(OpenRequest request)
    {
        Opens.Add(request);
        (ToyDoc doc, string format, string? password) = ToyFile.Read(request.Path);
        if (password is not null && request.Password?.Reveal() != password)
        {
            throw new ToyPasswordException("The password is missing or wrong.");
        }

        return Lease(new ToyLease(doc, format == ToyFormats.ToyX.Id ? ToyFormats.ToyX : ToyFormats.Toy, password is not null));
    }

    private ToyLease Create(Format format)
    {
        Creates.Add(format);
        return Lease(new ToyLease(new ToyDoc(), format, false));
    }

    private void Save(ToyDoc doc, SaveRequest request)
    {
        Saves.Add(request);
        ToyFile.Write(request.Path, doc, request.Format, request.Password?.Reveal());
    }

    private ToyLease Lease(ToyLease lease)
    {
        Leases.Add(lease);
        return lease;
    }
}

// The host's side of an operation document's outside things, over a directory of files.
public sealed class FakeInputs(Dictionary<string, string>? secrets = null) : IInputs
{
    public List<string> Admitted { get; } = [];

    public List<string> Read { get; } = [];

    public List<string> SecretsRead { get; } = [];

    public string Admit(string path, IReadOnlyList<Format> formats)
    {
        Admitted.Add(path);
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw new CliError(ErrorCode.FILE_NOT_FOUND, $"No file at {full}.");
        }

        if (!formats.Any(f => f.Extensions.Contains(Path.GetExtension(full), StringComparer.OrdinalIgnoreCase)))
        {
            throw new CliError(ErrorCode.FORMAT_UNSUPPORTED, $"Not one of the formats: {full}.");
        }

        return full;
    }

    public byte[] ReadFile(string admittedPath)
    {
        Read.Add(admittedPath);
        return File.ReadAllBytes(admittedPath);
    }

    public Secret ReadSecret(string variable)
    {
        SecretsRead.Add(variable);
        return secrets is not null && secrets.TryGetValue(variable, out string? value)
            ? new Secret(value)
            : throw new CliError(ErrorCode.OPTION_INVALID, $"No variable {variable}.");
    }
}

public static class Json
{
    public static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // A path as an operation document writes it.
    public static string PathIn(string path) => path.Replace('\\', '/');
}

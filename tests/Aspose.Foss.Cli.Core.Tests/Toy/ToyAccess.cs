using System.Text.Json;

namespace Aspose.Foss.Cli.Core.Tests.Toy;

public sealed class ToyPasswordException(string message) : Exception(message);

// The toy engine's open, create and save, recording what the commands asked of it.
public sealed class ToyEngine
{
    public List<ToyDoc> Leases { get; } = [];

    public List<OpenRequest> Opens { get; } = [];

    public List<Format> Creates { get; } = [];

    public List<SaveRequest> Saves { get; } = [];

    public DocumentAccess<ToyDoc> Access(bool passwords = true, Func<DocumentTable<ToyDoc>>? table = null) =>
        new(table ?? ToyTable.Build, [ToyFormats.Toy, ToyFormats.ToyX], passwords, Open, Create, Save);

    private Lease<ToyDoc> Open(OpenRequest request)
    {
        Opens.Add(request);
        (ToyDoc doc, _, string? password) = ToyFile.Read(request.Path);
        if (password is not null && request.Password?.Reveal() != password)
        {
            throw new ToyPasswordException("The password is missing or wrong.");
        }

        doc.Password = password;
        return Lease(new Lease<ToyDoc>(doc, password is not null));
    }

    private Lease<ToyDoc> Create(Format format)
    {
        Creates.Add(format);
        return Lease(new Lease<ToyDoc>(new ToyDoc()));
    }

    private void Save(ToyDoc doc, SaveRequest request)
    {
        Saves.Add(request);
        ToyFile.Write(request.Path, doc, request.Format, doc.Password);
    }

    private Lease<ToyDoc> Lease(Lease<ToyDoc> lease)
    {
        Leases.Add(lease.Document);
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

    public string ReadText(string admittedPath)
    {
        Read.Add(admittedPath);
        return File.ReadAllText(admittedPath);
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

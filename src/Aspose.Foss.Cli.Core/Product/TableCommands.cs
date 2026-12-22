using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>
/// The four commands and the <c>ops</c> schema document every product's table gives: ordinary commands,
/// built from a product's <see cref="DocumentAccess{T}"/>. A product lists the ones it offers.
/// </summary>
public static class TableCommands
{
    private static readonly Parameter At = new("at", "The address of the object to start from; the document when not given.", ParameterKind.Text);

    private static readonly Parameter From = new("from", "The address a window starts at: the next of an earlier result.", ParameterKind.Text);

    private static readonly Parameter Limit = new("limit", "The entries after which a window ends. It can hold more: a search keeps the hits of one object together, and no window ends before an object whose address names others too.", ParameterKind.Integer) { Default = 50, Min = 1, Max = 500 };

    private static readonly Parameter Kind = new("kind", "Keep only objects of this kind.", ParameterKind.Text) { Repeatable = true };

    private static readonly Parameter Pattern = new("pattern", "The text to find.", ParameterKind.Text) { Required = true };

    private static readonly Parameter Regex = new("regex", "The pattern is a regular expression.", ParameterKind.Flag);

    private static readonly Parameter MatchCase = new("match-case", "Upper and lower case differ.", ParameterKind.Flag);

    private static readonly Parameter Password = new("password", "The password that opens the file.", ParameterKind.Secret);

    public static CommandSpec Read<T>(DocumentAccess<T> access)
        where T : IDisposable => new CommandSpec<ReadResult>(
        "read",
        "List the objects of a document with all their rows, in document order.",
        [Input(access), At, Kind, From, Limit, .. Passwords(access)],
        OutputKind.None,
        call =>
        {
            using Lease<T> lease = Open(access, call.Args.Get<string>("file"), call.Args.Find<Secret>("password"));
            Window<Item> window = Table.Read(access.Table(), lease.Document, call.Args.Find<string>("at"),
                call.Args.All<string>("kind"), call.Args.Find<string>("from"), call.Args.Get<int>("limit"));
            WarnOfSkipped(window.Skipped, call.Warn);
            return new ReadResult(FormatOf(access.Formats, call.Args.Get<string>("file")).Id, lease.Encrypted, window.Items, window.Next);
        });

    public static CommandSpec Search<T>(DocumentAccess<T> access)
        where T : IDisposable => new CommandSpec<SearchResult>(
        "search",
        "Find text in the rows a search looks in, object by object in document order.",
        [Input(access), Pattern, Regex, MatchCase, At, From, Limit, .. Passwords(access)],
        OutputKind.None,
        call =>
        {
            using Lease<T> lease = Open(access, call.Args.Get<string>("file"), call.Args.Find<Secret>("password"));
            var query = new Query(call.Args.Get<string>("pattern"), call.Args.Get<bool>("regex"), call.Args.Get<bool>("match-case"));
            Window<Hit> window = Table.Search(access.Table(), lease.Document, call.Args.Find<string>("at"),
                query, call.Args.Find<string>("from"), call.Args.Get<int>("limit"));
            WarnOfSkipped(window.Skipped, call.Warn);
            return new SearchResult(FormatOf(access.Formats, call.Args.Get<string>("file")).Id, lease.Encrypted, window.Items, window.Next);
        });

    public static CommandSpec Create<T>(DocumentAccess<T> access)
        where T : IDisposable => new CommandSpec<EditResult>(
        "create",
        "Create a document in the format of --out, and apply the operations to it.",
        [new("ops", "The operation document, as a path or as the JSON itself.", ParameterKind.Json)],
        OutputKind.File,
        call =>
        {
            DocumentTable<T> table = access.Table();
            Plan plan = call.Args.Has("ops") ? Table.Parse(table, call.Args.Get<JsonElement>("ops")) : Plan.Empty;
            Format format = FormatOf(access.Formats, call.FileName!);
            return Write(access, call, table, plan, format, () => access.Create(format), null);
        });

    public static CommandSpec Edit<T>(DocumentAccess<T> access)
        where T : IDisposable => new CommandSpec<EditResult>(
        "edit",
        "Apply the operations to a document and write it, in its own format, to --out.",
        [Input(access), new("ops", "The operation document, as a path or as the JSON itself.", ParameterKind.Json) { Required = true }, .. Passwords(access)],
        OutputKind.File,
        call =>
        {
            DocumentTable<T> table = access.Table();
            Plan plan = Table.Parse(table, call.Args.Get<JsonElement>("ops"));
            string input = call.Args.Get<string>("file");
            Format format = FormatOf(access.Formats, input);
            CheckOutput(format, call.FileName!);
            Secret? password = call.Args.Find<Secret>("password");
            return Write(access, call, table, plan, format, () => Open(access, input, password), password);
        });

    /// <summary>The <c>ops</c> schema document for a product's table, registered once on its <see cref="ProductDefinition"/>.</summary>
    public static IReadOnlyDictionary<string, Func<JsonObject>> Documents<T>(DocumentAccess<T> access)
        where T : IDisposable => new Dictionary<string, Func<JsonObject>> { ["ops"] = () => Table.Describe(access.Table()) };

    private static void WarnOfSkipped(IReadOnlyList<string> forms, Action<Warning> warn)
    {
        if (forms.Count > 0)
        {
            warn(new Warning("NOT_LISTED", $"Not looked at, because it is reached only by its address: {string.Join(", ", forms)}. Name one with --at."));
        }
    }

    /// <summary>Bind, apply, save into the stage, open the staged file again and read each operation back.</summary>
    /// <param name="password">What opened the input; the output keeps it when the input was encrypted.</param>
    private static EditResult Write<T>(DocumentAccess<T> access, Call call, DocumentTable<T> table, Plan plan, Format format, Func<Lease<T>> open, Secret? password)
        where T : IDisposable
    {
        string output = call.OutputFile;
        using BoundBatch batch = Table.Bind(plan, reference => Fetch(access, call, reference));
        Applied applied;
        Secret? reopenWith;
        using (Lease<T> lease = open())
        {
            applied = Table.Apply(table, lease.Document, batch);
            reopenWith = applied.PasswordChanged ? applied.Password : lease.Encrypted ? password : null;
            access.Save(lease.Document, new SaveRequest(output, format, call.Warn));
        }

        using Lease<T> reopened = Open(access, output, reopenWith);
        return new EditResult(format.Id, reopened.Encrypted, Table.ReadBack(table, reopened.Document, applied));
    }

    private static (object Value, IDisposable? Owner) Fetch<T>(DocumentAccess<T> access, Call call, ResourceRef reference)
        where T : IDisposable
    {
        switch (reference.Declaration)
        {
            case FileArgument file:
                return (call.Inputs.ReadFile(call.Inputs.Admit(reference.Name, file.Formats)), null);
            case PasswordArgument:
                return (call.Inputs.ReadSecret(reference.Name), null);
            default:
                Secret? password = reference.PasswordVariable is { } variable ? call.Inputs.ReadSecret(variable) : null;
                Lease<T> lease = Open(access, call.Inputs.Admit(reference.Name, access.Formats), password);
                return (lease.Document, lease);
        }
    }

    private static Lease<T> Open<T>(DocumentAccess<T> access, string path, Secret? password)
        where T : IDisposable => access.Open(new OpenRequest(path, password));

    private static Format FormatOf(IReadOnlyList<Format> formats, string path) =>
        formats.FirstOrDefault(format => format.Matches(path))
        ?? throw Refusals.Error(ErrorCode.FORMAT_UNSUPPORTED, $"'{Path.GetExtension(path)}' is no extension of a format this product writes",
            requested: Path.GetExtension(path), available: formats.SelectMany(static format => format.Extensions));

    /// <summary>An edit writes its input's own format, so the output's extension must be one of that format's.</summary>
    private static void CheckOutput(Format format, string fileName)
    {
        if (!format.Matches(fileName))
        {
            throw Refusals.Error(ErrorCode.FORMAT_UNSUPPORTED, $"--out has '{Path.GetExtension(fileName)}', and an edit writes its input's format, {format.Id}",
                requested: Path.GetExtension(fileName), available: format.Extensions);
        }
    }

    private static Parameter Input<T>(DocumentAccess<T> access)
        where T : IDisposable =>
        new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = access.Formats };

    private static Parameter[] Passwords<T>(DocumentAccess<T> access)
        where T : IDisposable => access.Passwords ? [Password] : [];
}

/// <param name="Next">The address to read from for the next window; null when nothing remains.</param>
public sealed record ReadResult(string Format, bool Encrypted, IReadOnlyList<Item> Objects, string? Next);

/// <inheritdoc cref="ReadResult"/>
public sealed record SearchResult(string Format, bool Encrypted, IReadOnlyList<Hit> Hits, string? Next);

/// <param name="Encrypted">Whether the file that was written is encrypted.</param>
/// <param name="Ops">One report for each operation, in the order of the operations.</param>
public sealed record EditResult(string Format, bool Encrypted, IReadOnlyList<OpReport> Ops);

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>
/// The four commands every product's table gives: ordinary commands, built from a product's
/// <see cref="DocumentAccess{T}"/>. A product lists the ones it offers.
/// </summary>
public static class TableCommands
{
    private static readonly Parameter At = new("at", "The address of the object to start from; the document when not given.", ParameterKind.Text);

    private static readonly Parameter From = new("from", "The address a window starts at: the next of an earlier result.", ParameterKind.Text);

    private static readonly Parameter Limit = new("limit", "The entries after which a window ends. A search keeps the hits of one object together, so it can hold more.", ParameterKind.Integer) { Default = 50, Min = 1, Max = 500 };

    private static readonly Parameter Kind = new("kind", "Keep only objects of this kind.", ParameterKind.Text) { Repeatable = true };

    private static readonly Parameter Pattern = new("pattern", "The text to find.", ParameterKind.Text) { Required = true };

    private static readonly Parameter Regex = new("regex", "The pattern is a regular expression.", ParameterKind.Flag);

    private static readonly Parameter MatchCase = new("match-case", "Upper and lower case differ.", ParameterKind.Flag);

    private static readonly Parameter Password = new("password", "The password that opens the file.", ParameterKind.Secret);

    public static CommandSpec Read<T>(DocumentAccess<T> access) => new CommandSpec<ReadResult>(
        "read",
        "List the objects of a document with all their rows, in document order.",
        [Input(access), At, Kind, From, Limit, .. Passwords(access)],
        OutputKind.None,
        call =>
        {
            using ILease<T> lease = Open(access, call, call.Args.Get<string>("file"), Optional<Secret>(call, "password"));
            Window<Item> window = Table.Read(access.Table(), lease.Document, Optional<string>(call, "at"),
                call.Args.All<string>("kind"), Optional<string>(call, "from"), call.Args.Get<int>("limit"));
            WarnOfSkipped(window.Skipped, call.Warn);
            return new ReadResult(lease.Format.Id, lease.Encrypted, window.Items, window.Next);
        }) { Documents = Ops(access) };

    public static CommandSpec Search<T>(DocumentAccess<T> access) => new CommandSpec<SearchResult>(
        "search",
        "Find text in the rows a search looks in, object by object in document order.",
        [Input(access), Pattern, Regex, MatchCase, At, From, Limit, .. Passwords(access)],
        OutputKind.None,
        call =>
        {
            using ILease<T> lease = Open(access, call, call.Args.Get<string>("file"), Optional<Secret>(call, "password"));
            var query = new Query(call.Args.Get<string>("pattern"), call.Args.Get<bool>("regex"), call.Args.Get<bool>("match-case"));
            Window<Hit> window = Table.Search(access.Table(), lease.Document, Optional<string>(call, "at"),
                query, Optional<string>(call, "from"), call.Args.Get<int>("limit"));
            WarnOfSkipped(window.Skipped, call.Warn);
            return new SearchResult(lease.Format.Id, lease.Encrypted, window.Items, window.Next);
        }) { Documents = Ops(access) };

    /// <summary>Needs <see cref="DocumentAccess{T}.Create"/> and <see cref="DocumentAccess{T}.Save"/>.</summary>
    public static CommandSpec Create<T>(DocumentAccess<T> access) => new CommandSpec<EditResult>(
        "create",
        "Create a document in the format of --out, and apply the operations to it.",
        [new("ops", "The operation document, as a path or as the JSON itself.", ParameterKind.Json)],
        OutputKind.File,
        call =>
        {
            DocumentTable<T> table = access.Table();
            Plan plan = call.Args.Has("ops") ? Table.Parse(table, call.Args.Get<JsonElement>("ops")) : Plan.Empty;
            Format format = FormatOf(access.Formats, call.FileName!);
            return Write(access, call, table, plan, format, () => access.Create!(format), null);
        }) { Documents = Ops(access) };

    /// <summary>Needs <see cref="DocumentAccess{T}.Save"/>.</summary>
    public static CommandSpec Edit<T>(DocumentAccess<T> access) => new CommandSpec<EditResult>(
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
            Secret? password = Optional<Secret>(call, "password");
            return Write(access, call, table, plan, format, () => Open(access, call, input, password), password);
        }) { Documents = Ops(access) };

    private static void WarnOfSkipped(IReadOnlyList<string> forms, Action<Warning> warn)
    {
        if (forms.Count > 0)
        {
            warn(new Warning("NOT_LISTED", $"Not looked at, because it is reached only by its address: {string.Join(", ", forms)}. Name one with --at."));
        }
    }

    /// <summary>Bind, apply, save into the stage, open the staged file again and read each operation back.</summary>
    /// <param name="password">What opened the input; the output keeps it when the input was encrypted.</param>
    private static EditResult Write<T>(DocumentAccess<T> access, Call call, DocumentTable<T> table, Plan plan, Format format, Func<ILease<T>> open, Secret? password)
    {
        string output = Path.Combine(call.Stage!, call.FileName!);
        using BoundBatch batch = Table.Bind(plan, reference => Fetch(access, call, reference));
        Applied applied;
        Secret? saveWith;
        using (ILease<T> lease = open())
        {
            applied = Table.Apply(table, lease.Document, batch);
            saveWith = applied.PasswordChanged ? applied.Password : lease.Encrypted ? password : null;
            access.Save!(lease.Document, new SaveRequest(output, format, saveWith, call.Warn));
        }

        using ILease<T> reopened = Open(access, call, output, saveWith);
        return new EditResult(reopened.Format.Id, reopened.Encrypted, Table.ReadBack(table, reopened.Document, applied));
    }

    private static (object Value, IDisposable? Owner) Fetch<T>(DocumentAccess<T> access, Call call, ResourceRef reference)
    {
        switch (reference.Declaration)
        {
            case FileArgument file:
                return (call.Inputs.ReadFile(call.Inputs.Admit(reference.Name, file.Formats)), null);
            case PasswordArgument:
                return (call.Inputs.ReadSecret(reference.Name), null);
            default:
                Secret? password = reference.PasswordVariable is { } variable ? call.Inputs.ReadSecret(variable) : null;
                ILease<T> lease = Open(access, call, call.Inputs.Admit(reference.Name, access.Formats), password);
                return (lease.Document!, lease);
        }
    }

    /// <summary>Opens a file and refuses it when the engine recognizes another format than its extension states.</summary>
    private static ILease<T> Open<T>(DocumentAccess<T> access, Call call, string path, Secret? password)
    {
        Format stated = FormatOf(access.Formats, path);
        ILease<T> lease = access.Open(new OpenRequest(path, password, call.Warn));
        if (lease.Format == stated)
        {
            return lease;
        }

        lease.Dispose();
        throw Refusals.Error(ErrorCode.FORMAT_UNSUPPORTED, $"'{Path.GetFileName(path)}' is {lease.Format.Id}, not the {stated.Id} its extension states",
            requested: lease.Format.Id, available: [stated.Id]);
    }

    private static Format FormatOf(IReadOnlyList<Format> formats, string path)
    {
        string extension = Path.GetExtension(path);
        return formats.FirstOrDefault(format => Has(format, extension))
            ?? throw Refusals.Error(ErrorCode.FORMAT_UNSUPPORTED, $"'{extension}' is no extension of a format this product writes",
                requested: extension, available: formats.SelectMany(static format => format.Extensions));
    }

    /// <summary>An edit writes its input's own format, so the output's extension must be one of that format's.</summary>
    private static void CheckOutput(Format format, string fileName)
    {
        string extension = Path.GetExtension(fileName);
        if (!Has(format, extension))
        {
            throw Refusals.Error(ErrorCode.FORMAT_UNSUPPORTED, $"--out has '{extension}', and an edit writes its input's format, {format.Id}",
                requested: extension, available: format.Extensions);
        }
    }

    private static bool Has(Format format, string extension) => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);

    private static Parameter Input<T>(DocumentAccess<T> access) =>
        new("file", "The document.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = access.Formats };

    private static Parameter[] Passwords<T>(DocumentAccess<T> access) => access.Passwords ? [Password] : [];

    private static Dictionary<string, Func<JsonObject>> Ops<T>(DocumentAccess<T> access) => new() { ["ops"] = () => Table.Describe(access.Table()) };

    private static V? Optional<V>(Call call, string name) where V : class => call.Args.Has(name) ? call.Args.Get<V>(name) : null;
}

/// <param name="Next">The address to read from for the next window; null when nothing remains.</param>
public sealed record ReadResult(string Format, bool Encrypted, IReadOnlyList<Item> Objects, string? Next);

/// <inheritdoc cref="ReadResult"/>
public sealed record SearchResult(string Format, bool Encrypted, IReadOnlyList<Hit> Hits, string? Next);

/// <param name="Encrypted">Whether the file that was written is encrypted.</param>
/// <param name="Ops">One report for each operation, in the order of the operations.</param>
public sealed record EditResult(string Format, bool Encrypted, IReadOnlyList<OpReport> Ops);

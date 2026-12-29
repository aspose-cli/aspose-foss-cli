using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>What is done with a table. Everything here works in memory: nothing reads or writes a file.</summary>
public static class Table
{
    /// <summary>Checks a whole operation document against the table and lists the outside things it names. Reads nothing.</summary>
    public static Plan Parse<T>(DocumentTable<T> table, JsonElement ops) => OpsParser.Parse(table.Model, ops);

    /// <summary>Fetches every outside thing a plan names, before any operation runs.</summary>
    /// <param name="resolve">Returns the value of a reference, and with it whatever must be released once the batch is over.</param>
    public static BoundBatch Bind(Plan plan, Func<ResourceRef, (object Value, IDisposable? Owner)> resolve)
    {
        var batch = new BoundBatch(plan);
        try
        {
            foreach (ResourceRef reference in plan.References)
            {
                batch.Hold(reference, Refusals.InOperation(reference.Index, () => resolve(reference)));
            }

            return batch;
        }
        catch
        {
            try
            {
                batch.Dispose();
            }
            catch
            {
                // Do not let a cleanup error mask the primary binding failure.
            }

            throw;
        }
    }

    /// <summary>
    /// Runs the operations in order. Each address is looked up in the document as that operation
    /// finds it. What is kept of an operation is the object it touched, not the address it wrote.
    /// </summary>
    public static Applied Apply<T>(DocumentTable<T> table, T document, BoundBatch batch) => Applier.Apply(table.Model, document!, batch);

    /// <summary>Reads each operation's object from the saved document, opened again.</summary>
    public static IReadOnlyList<OpReport> ReadBack<T>(DocumentTable<T> table, T reopened, Applied applied) => Applier.ReadBack(table.Model, reopened!, applied);

    public static Window<Item> Read<T>(DocumentTable<T> table, T document, string? at, IReadOnlyList<string> kinds, string? from, int limit) =>
        Reader.Read(table.Model, document!, at, kinds, from, limit);

    public static Window<Hit> Search<T>(DocumentTable<T> table, T document, string? at, Query query, string? from, int limit) =>
        Reader.Search(table.Model, document!, at, query, from, limit);

    /// <summary>The table as a caller reads it: kinds with their address forms and rows, adds and actions.</summary>
    public static JsonObject Describe<T>(DocumentTable<T> table) => Description.Describe(table.Model);
}

/// <summary>One outside thing an operation names.</summary>
/// <param name="Index">The position of the operation, from 0.</param>
/// <param name="Declaration">Whether it is a file's bytes, a password or a second document.</param>
/// <param name="Name">The path, or the name of the environment variable.</param>
/// <param name="PasswordVariable">For a second document: the environment variable of its own password, if the operation names one.</param>
public sealed record ResourceRef(int Index, Argument Declaration, string Name, string? PasswordVariable);

/// <summary>An operation document that agrees with the table.</summary>
public sealed class Plan
{
    internal Plan(IReadOnlyList<Op> ops, IReadOnlyList<ResourceRef> references)
    {
        Ops = ops;
        References = references;
    }

    /// <summary>No operation: what <c>create</c> runs when it is given none.</summary>
    internal static Plan Empty { get; } = new([], []);

    /// <summary>In the order of the operations, and within one in the order its arguments are declared.</summary>
    public IReadOnlyList<ResourceRef> References { get; }

    internal IReadOnlyList<Op> Ops { get; }
}

/// <summary>A plan with every outside thing fetched. Disposing it releases each owner it was given, also when binding stopped half-way.</summary>
public sealed class BoundBatch : IDisposable
{
    private readonly Dictionary<ResourceRef, object> values = [];
    private readonly List<IDisposable> owners = [];

    internal BoundBatch(Plan plan) => Plan = plan;

    internal Plan Plan { get; }

    public void Dispose()
    {
        IDisposable[] toDispose = [.. owners];
        owners.Clear();
        List<Exception>? failures = null;
        foreach (IDisposable owner in toDispose)
        {
            try
            {
                owner.Dispose();
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }

        if (failures is { Count: 1 })
        {
            ExceptionDispatchInfo.Throw(failures[0]);
        }

        if (failures is { Count: > 1 })
        {
            throw new AggregateException(failures);
        }
    }

    internal void Hold(ResourceRef reference, (object Value, IDisposable? Owner) bound)
    {
        if (bound.Owner is not null)
        {
            owners.Add(bound.Owner);
        }

        values.Add(reference, bound.Value);
    }

    internal object Value(ResourceRef reference) => values[reference];
}

/// <summary>What a batch did to a document in memory.</summary>
public sealed class Applied
{
    internal Applied(IReadOnlyList<Outcome> outcomes, bool passwordChanged, Secret? password)
    {
        Outcomes = outcomes;
        PasswordChanged = passwordChanged;
        Password = password;
    }

    /// <summary>An action changed the document's password.</summary>
    public bool PasswordChanged { get; }

    /// <summary>The password to reopen with after <see cref="PasswordChanged"/>; null means none.</summary>
    public Secret? Password { get; }

    internal IReadOnlyList<Outcome> Outcomes { get; }
}

public sealed record Query(string Text, bool Regex, bool MatchCase)
{
    /// <summary>Matches <paramref name="text"/> with the CLI's regex timeout, throwing <see cref="ErrorCode.OPTION_INVALID"/> on backtracking timeout.</summary>
    public IReadOnlyList<System.Text.RegularExpressions.Match> Match(string text) => Reader.Matches(Reader.Pattern(this), text);
}

/// <param name="Offset">Where the match starts in the row's text, from 0.</param>
/// <param name="Rect">Where the engine's own search placed the match.</param>
public sealed record Match(string Text, int? Offset = null, string? Rect = null);

public sealed record Hit(string At, string Row, string Text, int? Offset, string? Rect);

public sealed record Item(string At, string Kind, JsonObject Props);

/// <param name="Next">The address the next window starts at; null when nothing remains.</param>
public sealed record Window<V>(IReadOnlyList<V> Items, string? Next)
{
    /// <summary>
    /// The address forms of what was asked for but not looked at, because the table reaches it only by
    /// address: nothing found does not mean nothing there.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}

/// <summary>One operation as the saved file holds it.</summary>
/// <param name="At">
/// The object's address once the whole batch was done, which with keys by position can differ from
/// the one the operation wrote; for a deleted object, its address when it was deleted.
/// </param>
/// <param name="Now">The object's rows; null for an object the batch deleted, at once or later.</param>
/// <param name="Returned">What an action's engine call returned.</param>
public sealed record OpReport(string? At, JsonObject? Now, JsonNode? Returned);

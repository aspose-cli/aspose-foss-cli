using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>One member of an engine object under one name: read, or read and set.</summary>
/// <param name="Name">The name a caller writes, such as <c>font.isBold</c>.</param>
public sealed record Row<N, V>(string Name, string Help, ValueKind<V> Kind, Func<N, V> Get)
{
    /// <summary>Absent for a row that is only read.</summary>
    public Action<N, V>? Set { get; init; }

    /// <summary>A search looks in this row's text.</summary>
    public bool Searchable { get; init; }

    /// <summary>Searches with the engine's own search instead, which can place a match on the page.</summary>
    public Func<N, Query, IEnumerable<Match>>? SearchWith { get; init; }

    /// <summary>
    /// Whether an object has this row at all, where its type alone does not tell: a shape without a
    /// text frame has no text. An object that does not is read without the row, and setting it is refused.
    /// </summary>
    public Func<N, bool>? When { get; init; }
}

/// <summary>A type of object the table names, with its rows.</summary>
public sealed class ObjectKind<N>(string name, string help) : IKind
{
    private readonly List<RowEntry> rows = [];

    public string Name { get; } = name;

    public string Help { get; } = help;

    IReadOnlyList<RowEntry> IKind.Rows => rows;

    /// <summary>Adds a row. A row of a subtype belongs to the objects of that subtype only.</summary>
    public void Add<S, V>(Row<S, V> row) where S : N
    {
        if (rows.Any(existing => existing.Name == row.Name))
        {
            throw new ArgumentException($"Kind '{Name}' already declares a row named '{row.Name}'.", nameof(row));
        }

        Action<S, V>? set = row.Set;
        Func<S, Query, IEnumerable<Match>>? search = row.SearchWith;
        Func<S, bool>? when = row.When;
        rows.Add(new RowEntry(
            row.Name,
            row.Help,
            row.Kind,
            typeof(S) == typeof(N) ? null : typeof(S).Name,
            item => item is S typed && (when is null || when(typed)),
            item => row.Kind.Encode(row.Get((S)item)))
        {
            Write = set is null ? null : (item, value) => set((S)item, (V)value!),
            Encode = value => row.Kind.Encode((V)value!),
            Searchable = row.Searchable,
            SearchWith = search is null ? null : (item, query) => search((S)item, query),
        });
    }
}

/// <summary>Where objects of one kind sit below an object of another, and how an address names one of them.</summary>
/// <param name="Segment">The segment an address writes for this step, such as <c>page</c>.</param>
/// <param name="Key">The form of each part of the key that follows the segment; empty when the parent holds exactly one such object.</param>
/// <param name="KeyOf">The key of a child, part by part, as the document stands now.</param>
/// <param name="Find">The children a key names. None is <see cref="ErrorCode.ADDRESS_NOT_FOUND"/>; more than one is <see cref="ErrorCode.ADDRESS_AMBIGUOUS"/>.</param>
public sealed record Locator<P, N>(
    string Segment,
    IReadOnlyList<ValueKind<string>> Key,
    Func<P, N, string[]> KeyOf,
    Func<P, string[], IEnumerable<N>> Find)
{
    /// <summary>Every child, in document order. Without it the children are reached by address only.</summary>
    public Func<P, IEnumerable<N>>? List { get; init; }

    /// <summary>Without it the kind cannot be deleted.</summary>
    public Action<P, N>? Delete { get; init; }

    /// <summary>Moves a child to a position among its siblings, from 0. Without it the kind cannot be moved.</summary>
    public Action<P, N, int>? Move { get; init; }
}

/// <summary>One argument of an add or an action.</summary>
public abstract record Argument(string Name, string Help, bool Required)
{
    /// <summary>A value in a written form.</summary>
    public static Argument Value(string name, string help, ValueKind kind, bool required = true) => new ValueArgument(name, help, required, kind);

    /// <summary>An address of an object of one of the kinds, looked up in the document when the operation runs. It reaches the handler as the engine object.</summary>
    public static Argument Address(string name, string help, params string[] kinds) => new AddressArgument(name, help, kinds);

    /// <summary>A path of a file of one of the formats. It reaches the handler as the file's bytes.</summary>
    public static Argument File(string name, string help, params Format[] formats) => new FileArgument(name, help, formats);

    /// <summary>The name of an environment variable that holds a password. It reaches the handler as a <see cref="Secret"/>.</summary>
    public static Argument Password(string name, string help, bool required = true) => new PasswordArgument(name, help, required);

    /// <summary>A path of a second document, opened as the product opens any document. It reaches the handler as the engine document.</summary>
    /// <param name="password">
    /// The name of one more optional argument, which names the environment variable of that document's password.
    /// It only opens the document and never reaches the handler.
    /// </param>
    public static Argument Document(string name, string help, string? password = null) => new DocumentArgument(name, help, password);
}

internal sealed record ValueArgument(string Name, string Help, bool Required, ValueKind Kind) : Argument(Name, Help, Required);

internal sealed record AddressArgument(string Name, string Help, IReadOnlyList<string> Kinds) : Argument(Name, Help, true);

internal sealed record FileArgument(string Name, string Help, IReadOnlyList<Format> Formats) : Argument(Name, Help, true);

internal sealed record PasswordArgument(string Name, string Help, bool Required) : Argument(Name, Help, Required);

internal sealed record DocumentArgument(string Name, string Help, string? PasswordName) : Argument(Name, Help, true);

/// <summary>One engine call that creates an object below a parent.</summary>
/// <param name="Name">The name an <c>add</c> operation writes.</param>
public sealed record Adder<P, N>(string Name, string Help, IReadOnlyList<Argument> Arguments, Func<P, Args, N> Add)
{
    /// <summary>
    /// Whether a parent takes this add at all, where its kind alone does not tell: only a table shape
    /// takes a row. A parent that does not is refused before the engine is called.
    /// </summary>
    public Func<P, bool>? When { get; init; }
}

/// <summary>One engine call on the document, with every argument stated.</summary>
/// <param name="Name">The name a <c>do</c> operation writes.</param>
public sealed record TableAction<T>(string Name, string Help, IReadOnlyList<Argument> Arguments, Func<T, Args, Effect> Run);

/// <summary>What an action did.</summary>
/// <param name="At">The address of the object it made or changed, if it names one.</param>
/// <param name="Returned">The value the engine call returned, if any.</param>
public sealed record Effect(string? At = null, JsonNode? Returned = null)
{
    /// <summary>The action changed the document's password.</summary>
    public bool PasswordChanged { get; init; }

    /// <summary>The new password; null with <see cref="PasswordChanged"/> means the document is no longer encrypted.</summary>
    public Secret? Password { get; init; }

    /// <summary>
    /// The addresses, as they were before the action ran, of the objects it removed. An earlier operation
    /// of the batch on one of them, or on an object below one, then reports its object as deleted.
    /// </summary>
    public IReadOnlyList<string> Deleted { get; init; } = [];
}

/// <summary>One product's table: its kinds, where each sits, what can be added and what can be done.</summary>
public sealed class DocumentTable<T>(ObjectKind<T> root)
{
    public ObjectKind<T> Root { get; } = root;

    internal TableModel Model { get; } = new(root);

    public void Place<P, N>(ObjectKind<P> parent, ObjectKind<N> child, Locator<P, N> locator, params Adder<P, N>[] adds)
    {
        if (Model.Placements.Any(existing => existing.Parent == parent && existing.Segment == locator.Segment))
        {
            throw new ArgumentException($"Kind '{parent.Name}' already declares a placement with segment '{locator.Segment}'.", nameof(locator));
        }

        Func<P, IEnumerable<N>>? list = locator.List;
        Action<P, N>? delete = locator.Delete;
        Action<P, N, int>? move = locator.Move;
        var placement = new Placement(
            parent,
            child,
            locator.Segment,
            locator.Key,
            (owner, item) => locator.KeyOf((P)owner, (N)item),
            (owner, key) => locator.Find((P)owner, key).Select(static item => (object)item!))
        {
            List = list is null ? null : owner => list((P)owner).Select(static item => (object)item!),
            Delete = delete is null ? null : (owner, item) => delete((P)owner, (N)item),
            Move = move is null ? null : (owner, item, to) => move((P)owner, (N)item, to),
        };
        Model.Placements.Add(placement);
        foreach (Adder<P, N> add in adds)
        {
            if (Model.Adds.Any(existing => existing.Placement.Parent == parent && existing.Name == add.Name))
            {
                throw new ArgumentException($"Kind '{parent.Name}' already declares an add named '{add.Name}'.", nameof(adds));
            }

            Func<P, bool>? when = add.When;
            Model.Adds.Add(new AddEntry(add.Name, add.Help, add.Arguments, placement, owner => when is null || when((P)owner), (owner, args) => add.Add((P)owner, args)!));
        }
    }

    public void Action(TableAction<T> action)
    {
        if (Model.Actions.Any(existing => existing.Name == action.Name))
        {
            throw new ArgumentException($"The table already declares an action named '{action.Name}'.", nameof(action));
        }

        Model.Actions.Add(new ActionEntry(action.Name, action.Help, action.Arguments, (document, args) => action.Run((T)document, args)));
    }
}

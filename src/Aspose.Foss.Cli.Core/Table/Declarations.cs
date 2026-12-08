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
}

/// <summary>A type of object the table names, with its rows.</summary>
public sealed class ObjectKind<N>(string name, string help)
{
    public string Name { get; } = name;

    public string Help { get; } = help;

    /// <summary>Adds a row. A row of a subtype belongs to the objects of that subtype only.</summary>
    public void Add<S, V>(Row<S, V> row) where S : N => throw new NotImplementedException();
}

/// <summary>Where objects of one kind sit below an object of another, and how an address names one of them.</summary>
/// <param name="Segment">The segment an address writes for this step, such as <c>page</c>.</param>
/// <param name="Key">The form of each part of the key that follows the segment; empty when the parent holds exactly one such object.</param>
/// <param name="KeyOf">The key of a child, part by part, as the document stands now.</param>
/// <param name="Find">The children a key names. None is <see cref="ErrorCode.ADDRESS_NOT_FOUND"/>; more than one is <see cref="ErrorCode.ADDRESS_AMBIGUOUS"/>.</param>
public sealed record Locator<P, N>(
    string Segment,
    IReadOnlyList<ValueKind> Key,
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
    public static Argument Value(string name, string help, ValueKind kind, bool required = true) => throw new NotImplementedException();

    /// <summary>An address of an object of one of the kinds, looked up in the document when the operation runs. It reaches the handler as the engine object.</summary>
    public static Argument Address(string name, string help, params string[] kinds) => throw new NotImplementedException();

    /// <summary>A path of a file of one of the formats. It reaches the handler as the file's bytes.</summary>
    public static Argument File(string name, string help, params Format[] formats) => throw new NotImplementedException();

    /// <summary>The name of an environment variable that holds a password. It reaches the handler as a <see cref="Secret"/>.</summary>
    public static Argument Password(string name, string help, bool required = true) => throw new NotImplementedException();

    /// <summary>A path of a second document, opened as the product opens any document. It reaches the handler as the engine document.</summary>
    /// <param name="password">The name of the argument that names the environment variable of that document's password, if it may have one.</param>
    public static Argument Document(string name, string help, string? password = null) => throw new NotImplementedException();
}

/// <summary>One engine call that creates an object below a parent.</summary>
/// <param name="Name">The name an <c>add</c> operation writes.</param>
public sealed record Adder<P, N>(string Name, string Help, IReadOnlyList<Argument> Arguments, Func<P, Args, N> Add);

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
}

/// <summary>One product's table: its kinds, where each sits, what can be added and what can be done.</summary>
public sealed class DocumentTable<T>(ObjectKind<T> root)
{
    public ObjectKind<T> Root { get; } = root;

    public void Place<P, N>(ObjectKind<P> parent, ObjectKind<N> child, Locator<P, N> locator, params Adder<P, N>[] adds) => throw new NotImplementedException();

    public void Action(TableAction<T> action) => throw new NotImplementedException();
}

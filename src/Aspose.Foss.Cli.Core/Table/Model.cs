using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>A kind as the algorithms see it, whatever the engine type of its objects.</summary>
internal interface IKind
{
    string Name { get; }

    string Help { get; }

    IReadOnlyList<RowEntry> Rows { get; }
}

/// <param name="Subtype">The engine type a row of a subtype needs; null for a row every object of the kind has.</param>
internal sealed record RowEntry(string Name, string Help, ValueKind Kind, string? Subtype, Func<object, bool> AppliesTo, Func<object, JsonNode?> Read)
{
    public Action<object, object?>? Write { get; init; }

    /// <summary>Writes a value <see cref="Write"/> takes in the form <see cref="Read"/> gives, so the two can be compared.</summary>
    public required Func<object?, JsonNode?> Encode { get; init; }

    public bool Searchable { get; init; }

    public Func<object, Query, IEnumerable<Match>>? SearchWith { get; init; }
}

internal sealed record Placement(
    IKind Parent,
    IKind Child,
    string Segment,
    IReadOnlyList<ValueKind<string>> Key,
    Func<object, object, string[]> KeyOf,
    Func<object, string[], IEnumerable<object>> Find)
{
    public Func<object, IEnumerable<object>>? List { get; init; }

    public Action<object, object>? Delete { get; init; }

    public Action<object, object, int>? Move { get; init; }
}

internal sealed record AddEntry(
    string Name, string Help, IReadOnlyList<Argument> Arguments, Placement Placement, Func<object, bool> AppliesTo, Func<object, Args, object> Add);

internal sealed record ActionEntry(string Name, string Help, IReadOnlyList<Argument> Arguments, Func<object, Args, Effect> Run);

/// <summary>A table with the engine types erased, which is all the algorithms need.</summary>
internal sealed class TableModel(IKind root)
{
    public IKind Root { get; } = root;

    public List<Placement> Placements { get; } = [];

    public List<AddEntry> Adds { get; } = [];

    public List<ActionEntry> Actions { get; } = [];

    public IEnumerable<IKind> Kinds => [Root, .. Placements.Select(static placement => placement.Child).Distinct()];

    public IEnumerable<Placement> Below(IKind parent) => Placements.Where(placement => placement.Parent == parent);

    /// <summary>Every row an object has: those of its kind, and those of the subtypes it is.</summary>
    public static JsonObject ReadRows(IKind kind, object item)
    {
        var props = new JsonObject();
        foreach (RowEntry row in kind.Rows.Where(row => row.AppliesTo(item)))
        {
            props[row.Name] = row.Read(item);
        }

        return props;
    }
}

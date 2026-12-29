using System.Collections.Immutable;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Aspose.Foss.Cli.Core;

/// <summary>An object a walk reached, with its kind and its address.</summary>
internal sealed record Reached(IKind Kind, object Item, string Address);

/// <summary>Read and search: a walk of a subtree in document order, cut into windows.</summary>
internal static class Reader
{
    public static Window<Item> Read(TableModel model, object document, string? at, IReadOnlyList<string> kinds, string? from, int limit)
    {
        string[] known = [.. model.Kinds.Select(static kind => kind.Name)];
        if (kinds.FirstOrDefault(kind => !known.Contains(kind)) is { } unknown)
        {
            throw Refusals.Error(ErrorCode.OPTION_INVALID, $"--kind: there is no kind '{unknown}'", requested: unknown, available: known);
        }

        Reached start = Start(model, document, at);
        IEnumerable<Reached> selected = Walk(model, start, Reachable(model, kinds)).Where(found => kinds.Count == 0 || kinds.Contains(found.Kind.Name));
        return Window<Item>(model, document, selected, from, limit,
            found => [new Item(found.Address, found.Kind.Name, TableModel.ReadRows(found.Kind, found.Item))])
            with { Skipped = Skipped(model, start, kind => kinds.Contains(kind.Name)) };
    }

    public static Window<Hit> Search(TableModel model, object document, string? at, Query query, string? from, int limit)
    {
        Regex pattern = Pattern(query);
        Reached start = Start(model, document, at);
        string[] searchable = [.. model.Kinds.Where(IsSearchable).Select(static kind => kind.Name)];
        IEnumerable<Reached> walked = searchable.Length == 0 ? [] : Walk(model, start, Reachable(model, searchable));
        return Window<Hit>(model, document, walked, from, limit, found => IsSearchable(found.Kind) ? [.. Hits(found, query, pattern)] : [])
            with { Skipped = Skipped(model, start, IsSearchable) };
    }

    internal static bool IsSearchable(IKind kind) => kind.Rows.Any(IsSearchable);

    internal static bool IsSearchable(RowEntry row) => row.Searchable || row.SearchWith is not null;

    private static IReadOnlyList<string> Skipped(TableModel model, Reached start, Func<IKind, bool> wanted) =>
        [.. Unlisted(model, start.Kind, start.Address, null, wanted, []).Distinct()];

    /// <param name="skipped">The last step on the way here that the walk cannot take by itself; null when it can take them all.</param>
    private static IEnumerable<string> Unlisted(TableModel model, IKind kind, string at, string? skipped, Func<IKind, bool> wanted, ImmutableHashSet<IKind> above)
    {
        foreach (Placement placement in model.Below(kind).Where(placement => !above.Contains(placement.Child)))
        {
            string form = Addresses.Below(at, model.Root, Addresses.Form(placement));
            string? last = placement.List is null ? form : skipped;
            if (last is not null && wanted(placement.Child))
            {
                yield return last;
            }

            foreach (string deeper in Unlisted(model, placement.Child, form, last, wanted, above.Add(placement.Child)))
            {
                yield return deeper;
            }
        }
    }

    /// <summary>
    /// Takes what each object yields from <paramref name="from"/> on. Once <paramref name="limit"/> is reached
    /// the window ends before the next object whose address names it alone, so the hits of one object are never
    /// split and <c>next</c> always works as <c>--from</c>.
    /// </summary>
    private static Window<V> Window<V>(TableModel model, object document, IEnumerable<Reached> selected, string? from, int limit, Func<Reached, IReadOnlyList<V>> take)
    {
        string? first = from is null ? null : Start(model, document, from).Address;
        var items = new List<V>();
        bool started = first is null;
        foreach (Reached found in selected)
        {
            started |= found.Address == first;
            if (!started)
            {
                continue;
            }

            if (items.Count >= limit && NamesOne(model, document, found.Address))
            {
                return new Window<V>(items, found.Address);
            }

            items.AddRange(take(found));
        }

        return started
            ? new Window<V>(items, null)
            : throw Refusals.Error(ErrorCode.OPTION_INVALID, $"--from: {first} is not among the objects this command walks", at: first);
    }

    /// <summary>
    /// Whether <c>--from</c> could start at the address: an engine may give two objects the same key, such as two conditional
    /// formats over one area, or an object a key that no address can hold, such as a PDF field without a name.
    /// </summary>
    private static bool NamesOne(TableModel model, object document, string address)
    {
        try
        {
            Start(model, document, address);
            return true;
        }
        catch (CliError refused) when (refused.Code is ErrorCode.ADDRESS_AMBIGUOUS or ErrorCode.ADDRESS_NOT_FOUND or ErrorCode.OPTION_INVALID)
        {
            return false;
        }
    }

    private static Reached Start(TableModel model, object document, string? at)
    {
        if (at is null)
        {
            return new Reached(model.Root, document, model.Root.Name);
        }

        Trail trail = Addresses.Resolve(model, document, Addresses.Parse(model, at, ErrorCode.OPTION_INVALID));
        return new Reached(trail.Kind, trail.Item, trail.Address(model.Root));
    }

    /// <summary>Kinds that are wanted or have a listed path in the model to one; null when every kind is wanted.</summary>
    private static HashSet<IKind>? Reachable(TableModel model, IReadOnlyList<string> kinds)
    {
        if (kinds.Count == 0)
        {
            return null;
        }

        HashSet<IKind> reachable = [.. model.Kinds.Where(kind => kinds.Contains(kind.Name))];
        var pending = new Queue<IKind>(reachable);
        while (pending.TryDequeue(out IKind? target))
        {
            foreach (Placement placement in model.Placements)
            {
                if (placement.List is not null && placement.Child == target && reachable.Add(placement.Parent))
                {
                    pending.Enqueue(placement.Parent);
                }
            }
        }

        return reachable;
    }

    /// <summary>The object, then each of its children's subtrees: placements in the order the product declared them, children in the engine's order.</summary>
    private static IEnumerable<Reached> Walk(TableModel model, Reached start, HashSet<IKind>? reachable = null)
    {
        yield return start;
        foreach (Placement placement in model.Below(start.Kind).Where(placement => placement.List is not null && (reachable is null || reachable.Contains(placement.Child))))
        {
            foreach (object child in placement.List!(start.Item))
            {
                string address = Addresses.Below(start.Address, model.Root, Addresses.Step(placement, start.Item, child));
                foreach (Reached found in Walk(model, new Reached(placement.Child, child, address), reachable))
                {
                    yield return found;
                }
            }
        }
    }

    private static IEnumerable<Hit> Hits(Reached found, Query query, Regex pattern)
    {
        object item = found.Item;
        foreach (RowEntry row in found.Kind.Rows.Where(row => row.AppliesTo(item)))
        {
            if (row.SearchWith is { } engine)
            {
                foreach (Match match in engine(item, query))
                {
                    yield return new Hit(found.Address, row.Name, match.Text, match.Offset, match.Rect);
                }
            }
            else if (row.Searchable)
            {
                switch (row.Read(item))
                {
                    case JsonValue value when value.TryGetValue(out string? text):
                        foreach (System.Text.RegularExpressions.Match match in Matches(pattern, text))
                        {
                            yield return new Hit(found.Address, row.Name, match.Value, match.Index, null);
                        }

                        break;
                    case JsonArray values:
                        foreach (JsonNode? element in values)
                        {
                            if (element is JsonValue value && value.TryGetValue(out string? text))
                            {
                                foreach (System.Text.RegularExpressions.Match match in Matches(pattern, text))
                                {
                                    // A single offset is ambiguous across array elements.
                                    yield return new Hit(found.Address, row.Name, match.Value, null, null);
                                }
                            }
                        }

                        break;
                }
            }
        }
    }

    internal static Regex Pattern(Query query)
    {
        RegexOptions options = RegexOptions.CultureInvariant | (query.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        try
        {
            // A caller's pattern can backtrack without end; the timeout turns that into a refusal.
            return new Regex(query.Regex ? query.Text : Regex.Escape(query.Text), options, TimeSpan.FromSeconds(2));
        }
        catch (ArgumentException invalid)
        {
            throw Refusals.Error(ErrorCode.OPTION_INVALID, $"--pattern is no regular expression: {invalid.Message}");
        }
    }

    internal static IReadOnlyList<System.Text.RegularExpressions.Match> Matches(Regex pattern, string text)
    {
        try
        {
            return [.. pattern.Matches(text).Where(static match => match.Length > 0)];
        }
        catch (RegexMatchTimeoutException)
        {
            throw Refusals.Error(ErrorCode.OPTION_INVALID, "--pattern takes too long to match; write it so it does not backtrack");
        }
    }
}

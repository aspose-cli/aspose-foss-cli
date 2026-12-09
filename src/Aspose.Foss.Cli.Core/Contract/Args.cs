namespace Aspose.Foss.Cli.Core;

/// <summary>
/// Named values already checked against a declaration: a command's parameters, bound by the host,
/// or the arguments of an add or an action, bound by the table.
/// </summary>
public sealed class Args(IReadOnlyDictionary<string, object?> values)
{
    /// <summary>Whether the caller gave the value, or the declaration has a default for it.</summary>
    public bool Has(string name) => values.TryGetValue(name, out object? value) && value is not null;

    public V Get<V>(string name) => (V)values[name]!;

    /// <summary>The value, or null when there is none; a value type is asked for as its nullable.</summary>
    public V? Find<V>(string name) => Has(name) ? Get<V>(name) : default;

    /// <summary>The values of a repeatable parameter in the order the caller gave them; empty when none was given.</summary>
    public IReadOnlyList<V> All<V>(string name) => Has(name) ? (IReadOnlyList<V>)values[name]! : [];
}

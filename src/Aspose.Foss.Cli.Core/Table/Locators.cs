using System.Globalization;

namespace Aspose.Foss.Cli.Core;

/// <summary>The ways of naming a child that more than one product uses.</summary>
public static class Locators
{
    /// <summary>Children named by their position from 1. A number of any length is an ordinal; one past the last names nothing.</summary>
    /// <param name="indexOf">The position of a child now, from 0.</param>
    public static Locator<P, N> ByPosition<P, N>(string segment, Func<P, IEnumerable<N>> list, Func<P, N, int> indexOf) => new(
        segment,
        [OrdinalKey("ordinal")],
        (parent, child) => [Ordinal(indexOf(parent, child))],
        (parent, key) => Index(key[0]) is int index ? list(parent).Skip(index).Take(1) : [])
    {
        List = list,
    };

    /// <summary>Children named by their position from 1, read directly by index without walking earlier siblings.</summary>
    /// <param name="count">The number of children now.</param>
    /// <param name="at">The child at a position from 0.</param>
    /// <param name="indexOf">The position of a child now, from 0.</param>
    public static Locator<P, N> ByPosition<P, N>(string segment, Func<P, int> count, Func<P, int, N> at, Func<P, N, int> indexOf) => new(
        segment,
        [OrdinalKey("ordinal")],
        (parent, child) => [Ordinal(indexOf(parent, child))],
        (parent, key) => Index(key[0]) is int index && (uint)index < (uint)count(parent) ? [at(parent, index)] : [])
    {
        List = parent => ListIndexed(parent, count, at),
    };

    private static IEnumerable<N> ListIndexed<P, N>(P parent, Func<P, int> count, Func<P, int, N> at)
    {
        int total = count(parent);
        for (int index = 0; index < total; index++)
        {
            yield return at(parent, index);
        }
    }

    /// <summary>Children named by a name of the document's own, which may hold any character.</summary>
    public static Locator<P, N> ByName<P, N>(string segment, Func<P, IEnumerable<N>> list, Func<N, string> nameOf) => new(
        segment,
        [ValueKinds.Key("name", @"[\s\S]+")],
        (_, child) => [nameOf(child)],
        (parent, key) => list(parent).Where(child => nameOf(child) == key[0]))
    {
        List = list,
    };

    /// <summary>The form of a key part that is a position from 1, under the name a description gives it, such as <c>row</c>: a number of any length.</summary>
    public static ValueKind<string> OrdinalKey(string name) => ValueKinds.Key(name, "[1-9][0-9]*");

    /// <summary>The key of a position from 0.</summary>
    public static string Ordinal(int index) => index < 0
        ? throw new CliError(ErrorCode.ENGINE_ERROR, $"the engine no longer holds this object at a valid position (index {index})")
        : (index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The position from 0 that a key of <see cref="OrdinalKey"/> names; null for one past the end of any collection.</summary>
    public static int? Index(string ordinal) => int.TryParse(ordinal, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number - 1 : null;

    /// <summary>The address of these segments and keys, in order, each key as it is.</summary>
    public static string Address(params string[] parts) => string.Join('/', parts.Select(Addresses.Escape));
}

using System.Globalization;

namespace Aspose.Foss.Cli.Core;

/// <summary>The ways of naming a child that more than one product uses.</summary>
public static class Locators
{
    /// <summary>Children named by their position from 1. A number of any length is an ordinal; one past the last names nothing.</summary>
    /// <param name="indexOf">The position of a child now, from 0.</param>
    public static Locator<P, N> ByPosition<P, N>(string segment, Func<P, IEnumerable<N>> list, Func<P, N, int> indexOf) => new(
        segment,
        [ValueKinds.Key("ordinal", "[1-9][0-9]*")],
        (parent, child) => [Ordinal(indexOf(parent, child))],
        (parent, key) => int.TryParse(key[0], CultureInfo.InvariantCulture, out int number) ? list(parent).Skip(number - 1).Take(1) : [])
    {
        List = list,
    };

    /// <summary>Children named by a name of the document's own, which may hold any character.</summary>
    public static Locator<P, N> ByName<P, N>(string segment, Func<P, IEnumerable<N>> list, Func<N, string> nameOf) => new(
        segment,
        [ValueKinds.Key("name", @"[\s\S]+")],
        (_, child) => [nameOf(child)],
        (parent, key) => list(parent).Where(child => nameOf(child) == key[0]))
    {
        List = list,
    };

    /// <summary>The key of a position from 0.</summary>
    public static string Ordinal(int index) => (index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The address of these segments and keys, in order, each key as it is.</summary>
    public static string Address(params string[] parts) => string.Join('/', parts.Select(Addresses.Escape));
}

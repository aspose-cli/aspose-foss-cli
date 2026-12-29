using System.Runtime.CompilerServices;

namespace Aspose.Foss.Cli.Core;

/// <summary>
/// The changes of position among the children of one engine object (a table's rows and columns, the paragraphs of a
/// text, the annotations of a page) while a batch runs. The engine rebuilds these children on every read, so the table
/// names them by position; a handle taken before a child at or ahead of it was inserted or removed names another
/// object now. A product records each change where it makes it, and its locator checks a handle when it writes the key.
/// </summary>
public sealed class Positions
{
    private static readonly ConditionalWeakTable<object, Positions> Owners = new();

    private readonly List<(string Line, int Index, string What)> changes = [];
    private readonly Dictionary<string, int> lineVersions = [];

    public static Positions Of(object owner) => Owners.GetOrCreateValue(owner);

    /// <summary>What a handle remembers to tell later whether its position still holds.</summary>
    public int Version => changes.Count;

    /// <summary>
    /// The version of one line: changes only when <see cref="Changed"/> is called for <paramref name="line"/>,
    /// and passes straight into <see cref="Check"/>.
    /// </summary>
    public int VersionOf(string line) => lineVersions.GetValueOrDefault(line);

    /// <summary>Records that the children of one line, from <paramref name="index"/> on, moved or went.</summary>
    /// <param name="what">The operation's step as a refusal names it, such as <c>deletes a row at or ahead of</c>.</param>
    public void Changed(string line, int index, string what)
    {
        changes.Add((line, index, what));
        lineVersions[line] = changes.Count;
    }

    /// <summary>
    /// Refuses a handle whose position moved since <paramref name="version"/>: the operation that took it ran
    /// before a later one inserted or removed a sibling at or ahead of it.
    /// </summary>
    public void Check(int version, string line, int index, string step)
    {
        foreach ((string changed, int at, string what) in changes.Skip(version))
        {
            if (changed == line && at <= index)
            {
                throw new CliError(ErrorCode.OPS_INVALID,
                    $"a later operation of this batch {what} the {step} this operation touched, which renumbers or removes it; " +
                    "put that operation before the ones that change what it renumbers");
            }
        }
    }
}

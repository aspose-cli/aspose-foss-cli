using System.Runtime.CompilerServices;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>
/// The changes of position among the children of one engine object (a table's rows and columns, a slide's
/// comments) while a batch runs. The engine rebuilds these children on every read, so the table names them by
/// position; a handle taken before a child at or ahead of it was inserted or removed names another object now.
/// </summary>
internal sealed class Positions
{
    private static readonly ConditionalWeakTable<object, Positions> Owners = new();

    private readonly List<(string Axis, int Index)> changes = [];

    public static Positions Of(object owner) => Owners.GetOrCreateValue(owner);

    /// <summary>What a handle remembers to tell later whether its position still holds.</summary>
    public int Version => changes.Count;

    public void Changed(string axis, int index) => changes.Add((axis, index));

    /// <summary>
    /// Refuses a handle whose position moved since <paramref name="version"/>: the operation that took it ran
    /// before a later one inserted or removed a sibling at or ahead of it.
    /// </summary>
    public void Check(int version, string axis, int index, string step)
    {
        if (changes.Skip(version).Any(change => change.Axis == axis && change.Index <= index))
        {
            throw new CliError(ErrorCode.OPS_INVALID,
                $"a later operation of this batch adds or deletes a {axis} at or ahead of the {step} this operation touched, which renumbers or removes it; " +
                $"put the adds and deletes of {axis}s before the other operations");
        }
    }
}

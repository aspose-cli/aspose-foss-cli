using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>What one operation left after the batch: where its object is, or was when it was deleted.</summary>
internal sealed record Outcome(string? At, bool Deleted, JsonNode? Returned);

/// <summary>
/// Runs a batch in memory. Each operation keeps the object it touched with its chain of parents,
/// because with keys by position the address it wrote may name another object by the end.
/// </summary>
internal sealed class Applier(TableModel model, object document, BoundBatch batch)
{
    private readonly List<Touched> touched = [];
    private bool passwordChanged;
    private Secret? password;

    public static Applied Apply(TableModel model, object document, BoundBatch batch)
    {
        var applier = new Applier(model, document, batch);
        foreach (Op op in batch.Plan.Ops)
        {
            applier.touched.Add(Named(op.Index, () => applier.Run(op)));
        }

        Outcome[] outcomes = [.. applier.touched.Select((op, index) => Named(index, () => applier.Settle(op)))];
        return new Applied(outcomes, applier.passwordChanged, applier.password);
    }

    public static IReadOnlyList<OpReport> ReadBack(TableModel model, object reopened, Applied applied) =>
        [.. applied.Outcomes.Select((outcome, index) => outcome.Deleted || outcome.At is null
            ? new OpReport(outcome.At, null, outcome.Returned)
            : new OpReport(outcome.At, Now(model, reopened, outcome.At, index), outcome.Returned))];

    private static JsonObject Now(TableModel model, object reopened, string at, int index)
    {
        Trail trail;
        try
        {
            trail = Addresses.Resolve(model, reopened, Addresses.Parse(model, at, ErrorCode.OPS_INVALID, index), index);
        }
        catch (CliError missing) when (missing.Code == ErrorCode.ADDRESS_NOT_FOUND)
        {
            // The caller's address was right when the operation ran; the engine did not keep the change.
            throw Refusals.Error(ErrorCode.ENGINE_ERROR, $"the saved file does not hold the object at {at}: the engine did not keep what this operation did", index, at);
        }

        return TableModel.ReadRows(trail.Kind, trail.Item);
    }

    private static R Named<R>(int index, Func<R> step)
    {
        try
        {
            return step();
        }
        catch (CliError raised) when (raised.Details?["index"] is null)
        {
            throw OperationFailure.Name(raised, index);
        }
        catch (Exception thrown) when (thrown is not (CliError or OperationFailure))
        {
            throw new OperationFailure(index, thrown);
        }
    }

    private Touched Run(Op op) => op switch
    {
        SetOp set => Set(set),
        AddOp add => Add(add),
        DeleteOp delete => Delete(delete),
        MoveOp move => Move(move),
        DoOp action => Do(action),
        _ => throw new NotSupportedException(op.GetType().Name),
    };

    private Touched Set(SetOp op)
    {
        Trail trail = Resolve(op.At, op.Index);
        Write(trail, op.Props, op.Index);
        return new Touched(trail, null);
    }

    private Touched Add(AddOp op)
    {
        Trail parent = Resolve(op.In, op.Index);
        if (!op.Entry.AppliesTo(parent.Item))
        {
            // Like a row of a subtype, an add may fit only some objects of the kind, known once the parent is found.
            throw Refusals.Error(ErrorCode.OPS_INVALID, $"this {parent.Kind.Name} takes no add '{op.Entry.Name}'",
                op.Index, parent.Address(model.Root), op.Entry.Name,
                model.Adds.Where(add => add.Placement.Parent == parent.Kind && add.AppliesTo(parent.Item)).Select(static add => add.Name));
        }

        object child = op.Entry.Add(parent.Item, Bind(op.Args, op.Index));
        Trail trail = parent.Then(new Link(op.Entry.Placement, parent.Item, child));
        Write(trail, op.Props, op.Index);
        return new Touched(trail, null);
    }

    private Touched Delete(DeleteOp op)
    {
        Trail trail = Resolve(op.At, op.Index);
        for (int earlier = 0; earlier < touched.Count; earlier++)
        {
            if (touched[earlier].Trail?.Passes(trail.Item) == true)
            {
                touched[earlier].Gone(AddressOf(earlier));
            }
        }

        var deleted = new Touched(trail, null);
        deleted.Gone(trail.Address(model.Root));
        Link link = trail.Links[^1];
        link.Placement.Delete!(link.Parent, link.Item);
        return deleted;
    }

    private Touched Move(MoveOp op)
    {
        Trail trail = Resolve(op.At, op.Index);
        Link link = trail.Links[^1];
        link.Placement.Move!(link.Parent, link.Item, op.To);
        return new Touched(trail, null);
    }

    private Touched Do(DoOp op)
    {
        // An action may remove objects: where each earlier one is has to be taken while it is still there.
        string?[] before = [.. touched.Select((earlier, index) => earlier.Trail is null ? null : AddressOf(index))];
        Effect effect = op.Entry.Run(document, Bind(op.Args, op.Index));
        if (effect.PasswordChanged)
        {
            passwordChanged = true;
            password = effect.Password;
        }

        string[] deleted = [.. effect.Deleted.Select(at => Addresses.Canonical(Addresses.Parse(model, at, ErrorCode.OPS_INVALID, op.Index), model.Root))];
        foreach ((Touched earlier, string? at) in touched.Zip(before))
        {
            if (at is not null && deleted.Any(gone => at == gone || at.StartsWith(gone + "/", StringComparison.Ordinal)))
            {
                earlier.Gone(at);
            }
        }

        Trail? trail = effect.At is null ? null : Resolve(Addresses.Parse(model, effect.At, ErrorCode.OPS_INVALID, op.Index), op.Index);
        return new Touched(trail, effect.Returned);
    }

    private Trail Resolve(TableAddress address, int index) => Addresses.Resolve(model, document, address, index);

    /// <summary>Where an earlier operation's object is now. A product that can no longer say is refusing that operation, not the one running.</summary>
    private string AddressOf(int index) => Named(index, () => touched[index].Trail!.Address(model.Root));

    private Args Bind(IReadOnlyList<ArgValue> args, int index) => new(args.ToDictionary(
        static arg => arg.Name,
        arg => arg.Value switch
        {
            TableAddress address => Resolve(address, index).Item,
            ResourceRef reference => batch.Value(reference),
            var value => value,
        }));

    private void Write(Trail trail, IReadOnlyList<Prop> props, int index)
    {
        foreach (Prop prop in props)
        {
            // Whether a row fits is known once the object is found, and asked again for each row: setting one can take another away.
            RowEntry[] has = [.. trail.Kind.Rows.Where(row => row.AppliesTo(trail.Item))];
            RowEntry row = has.FirstOrDefault(row => row.Name == prop.Name && row.Write is not null)
                ?? throw Refusals.Error(ErrorCode.OPS_INVALID, $"this {trail.Kind.Name} has no settable row '{prop.Name}'",
                    index, trail.Address(model.Root), prop.Name, has.Select(static row => row.Name));
            Set(trail, row, prop.Value, index);
        }
    }

    /// <summary>
    /// Sets one row and refuses a value the engine ignored: the row still reads as before and not as given.
    /// A value the engine changed into another one is the read-back's to show.
    /// </summary>
    private void Set(Trail trail, RowEntry row, object? value, int index)
    {
        JsonNode? before = row.Read(trail.Item);
        row.Write!(trail.Item, value);
        JsonNode? after = row.Read(trail.Item);
        JsonNode? given = row.Encode(value);
        if (JsonNode.DeepEquals(after, before) && !JsonNode.DeepEquals(after, given))
        {
            throw Refusals.Error(ErrorCode.ENGINE_ERROR,
                $"the engine did not take {row.Name} = {given?.ToJsonString() ?? "null"}; it still reads {after?.ToJsonString() ?? "null"}",
                index, trail.Address(model.Root), row.Name);
        }
    }

    private Outcome Settle(Touched op) => op.Trail is null
        ? new Outcome(op.DeletedAt, op.DeletedAt is not null, op.Returned)
        : new Outcome(op.Trail.Address(model.Root), false, op.Returned);

    private sealed class Touched(Trail? trail, JsonNode? returned)
    {
        public Trail? Trail { get; private set; } = trail;

        public string? DeletedAt { get; private set; }

        public JsonNode? Returned { get; } = returned;

        /// <summary>Keeps the address the object had while it was still there, and lets the object go.</summary>
        public void Gone(string at)
        {
            DeletedAt = at;
            Trail = null;
        }
    }
}

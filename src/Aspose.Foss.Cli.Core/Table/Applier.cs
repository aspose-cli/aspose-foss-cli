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
            applier.touched.Add(applier.Run(op));
        }

        Outcome[] outcomes = [.. applier.touched.Select(applier.Settle)];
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
        object child = op.Entry.Add(parent.Item, Bind(op.Args, op.Index));
        Trail trail = parent.Then(new Link(op.Entry.Placement, parent.Item, child));
        Write(trail, op.Props, op.Index);
        return new Touched(trail, null);
    }

    private Touched Delete(DeleteOp op)
    {
        Trail trail = Resolve(op.At, op.Index);
        foreach (Touched earlier in touched.Where(earlier => earlier.Trail?.Passes(trail.Item) == true))
        {
            earlier.Gone(model.Root);
        }

        var deleted = new Touched(trail, null);
        deleted.Gone(model.Root);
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
        Effect effect = op.Entry.Run(document, Bind(op.Args, op.Index));
        if (effect.PasswordChanged)
        {
            passwordChanged = true;
            password = effect.Password;
        }

        Trail? trail = effect.At is null ? null : Resolve(Addresses.Parse(model, effect.At, ErrorCode.OPS_INVALID, op.Index), op.Index);
        return new Touched(trail, effect.Returned);
    }

    private Trail Resolve(TableAddress address, int index) => Addresses.Resolve(model, document, address, index);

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
        // A row of an engine subtype is only known to fit once the object is found.
        RowEntry[] has = [.. trail.Kind.Rows.Where(row => row.AppliesTo(trail.Item))];
        foreach (Prop prop in props)
        {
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

        /// <summary>Takes the address while the object is still there, and lets the object go.</summary>
        public void Gone(IKind root)
        {
            DeletedAt = Trail!.Address(root);
            Trail = null;
        }
    }
}

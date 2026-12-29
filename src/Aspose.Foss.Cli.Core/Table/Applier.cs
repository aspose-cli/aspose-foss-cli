using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>A row whose in-memory value differed from its pre-write value at the end of the batch.</summary>
internal sealed record ChangedRow(string Name, JsonNode? Before);

/// <summary>What one operation left after the batch: where its object is, or was when it was deleted.</summary>
internal sealed record Outcome(string? At, bool Deleted, JsonNode? Returned, IReadOnlyList<ChangedRow> Changed);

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
        foreach ((int index, Op op) in batch.Plan.Ops.Index())
        {
            applier.touched.Add(Refusals.InOperation(index, () => applier.Run(op)));
        }

        Outcome[] outcomes = [.. applier.touched.Select((op, index) => Refusals.InOperation(index, () => applier.Settle(op)))];
        return new Applied(outcomes, applier.passwordChanged, applier.password);
    }

    public static IReadOnlyList<OpReport> ReadBack(TableModel model, object reopened, Applied applied) =>
        [.. applied.Outcomes.Select((outcome, index) => outcome.Deleted || outcome.At is null
            ? new OpReport(outcome.At, null, outcome.Returned)
            : new OpReport(outcome.At, Refusals.InOperation(index, () => Now(model, reopened, outcome)), outcome.Returned))];

    private static JsonObject Now(TableModel model, object reopened, Outcome outcome)
    {
        string at = outcome.At!;
        Trail trail;
        try
        {
            trail = Addresses.Resolve(model, reopened, Addresses.Parse(model, at, ErrorCode.ENGINE_ERROR));
        }
        catch (CliError missing) when (missing.Code == ErrorCode.ADDRESS_NOT_FOUND)
        {
            // The caller's address was right when the operation ran; the engine did not keep the change.
            throw Refusals.Error(ErrorCode.ENGINE_ERROR, $"the saved file does not hold the object at {at}: the engine did not keep what this operation did", at);
        }

        JsonObject now = TableModel.ReadRows(trail.Kind, trail.Item);
        foreach (ChangedRow changed in outcome.Changed)
        {
            if (now.TryGetPropertyValue(changed.Name, out JsonNode? saved) && JsonNode.DeepEquals(saved, changed.Before))
            {
                // The engine took the write in memory and discarded it on Save(); refuse before publishing.
                throw Refusals.Error(ErrorCode.ENGINE_ERROR,
                    $"the saved file did not keep {changed.Name}: it reverted to {changed.Before?.ToJsonString() ?? "null"}",
                    at, changed.Name);
            }
        }

        return now;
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
        Trail trail = Resolve(op.At);
        return new Touched(trail, null, Write(trail, op.Props));
    }

    private Touched Add(AddOp op)
    {
        Trail parent = Resolve(op.In);
        if (!op.Entry.AppliesTo(parent.Item))
        {
            // Like a row of a subtype, an add may fit only some objects of the kind, known once the parent is found.
            throw Refusals.Error(ErrorCode.OPS_INVALID, $"this {parent.Kind.Name} takes no add '{op.Entry.Name}'",
                parent.Address(model.Root), op.Entry.Name,
                model.Adds.Where(add => add.Placement.Parent == parent.Kind && add.AppliesTo(parent.Item)).Select(static add => add.Name));
        }

        object child = op.Entry.Add(parent.Item, Bind(op.Args));
        Trail trail = parent.Then(new Link(op.Entry.Placement, parent.Item, child));
        return new Touched(trail, null, Write(trail, op.Props));
    }

    private Touched Delete(DeleteOp op)
    {
        Trail trail = Resolve(op.At);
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
        Trail trail = Resolve(op.At);
        Link link = trail.Links[^1];
        link.Placement.Move!(link.Parent, link.Item, op.To);
        return new Touched(trail, null);
    }

    private Touched Do(DoOp op)
    {
        // An action may remove objects: where each earlier one is has to be taken while it is still there.
        string?[] before = [.. touched.Select((earlier, index) => earlier.Trail is null ? null : AddressOf(index))];
        Effect effect = op.Entry.Run(document, Bind(op.Args));
        if (effect.PasswordChanged)
        {
            passwordChanged = true;
            password = effect.Password;
        }

        string[] deleted = [.. effect.Deleted.Select(at => Addresses.Canonical(Addresses.Parse(model, at, ErrorCode.OPS_INVALID), model.Root))];
        foreach ((Touched earlier, string? at) in touched.Zip(before))
        {
            if (at is not null && deleted.Any(gone => at == gone || at.StartsWith(gone + "/", StringComparison.Ordinal)))
            {
                earlier.Gone(at);
            }
        }

        Trail? trail = effect.At is null ? null : Resolve(Addresses.Parse(model, effect.At, ErrorCode.OPS_INVALID));
        return new Touched(trail, effect.Returned);
    }

    private Trail Resolve(TableAddress address) => Addresses.Resolve(model, document, address);

    /// <summary>Where an earlier operation's object is now. A product that can no longer say is refusing that operation, not the one running.</summary>
    private string AddressOf(int index) => Refusals.InOperation(index, () => touched[index].Trail!.Address(model.Root));

    private Args Bind(IReadOnlyList<ArgValue> args) => new(args.ToDictionary(
        static arg => arg.Name,
        arg => arg.Value switch
        {
            TableAddress address => Resolve(address).Item,
            ResourceRef reference => batch.Value(reference),
            var value => value,
        }));

    private List<(RowEntry Row, JsonNode? Before)> Write(Trail trail, IReadOnlyList<Prop> props)
    {
        List<(RowEntry Row, JsonNode? Before)> written = [];
        foreach (Prop prop in props)
        {
            // Whether a row fits is known once the object is found, and asked again for each row: setting one can take another away.
            RowEntry[] settable = [.. trail.Kind.Rows.Where(row => row.Write is not null && row.AppliesTo(trail.Item))];
            RowEntry row = settable.FirstOrDefault(row => row.Name == prop.Name)
                ?? throw Refusals.Error(ErrorCode.OPS_INVALID, $"this {trail.Kind.Name} has no settable row '{prop.Name}'",
                    trail.Address(model.Root), prop.Name, settable.Select(static row => row.Name));
            written.Add((row, Set(trail, row, prop.Value)));
        }

        return written;
    }

    /// <summary>
    /// Sets one row and refuses a value the engine ignored: the row still reads as before and not as given.
    /// A value the engine changed into another one is the read-back's to show.
    /// </summary>
    private JsonNode? Set(Trail trail, RowEntry row, object? value)
    {
        JsonNode? before = row.Read(trail.Item);
        row.Write!(trail.Item, value);
        JsonNode? after = row.Read(trail.Item);
        JsonNode? given = row.Encode(value);
        if (JsonNode.DeepEquals(after, before) && !JsonNode.DeepEquals(after, given))
        {
            throw Refusals.Error(ErrorCode.ENGINE_ERROR,
                $"the engine did not take {row.Name} = {given?.ToJsonString() ?? "null"}; it still reads {after?.ToJsonString() ?? "null"}",
                trail.Address(model.Root), row.Name);
        }

        return before;
    }

    private Outcome Settle(Touched op)
    {
        if (op.Trail is null)
        {
            return new Outcome(op.DeletedAt, op.DeletedAt is not null, op.Returned, []);
        }

        string at = op.Trail.Address(model.Root);
        List<ChangedRow> changed = [];
        foreach ((RowEntry row, JsonNode? before) in op.Written)
        {
            if (!row.AppliesTo(op.Trail.Item))
            {
                continue;
            }

            // Compare the batch-end in-memory value (not the originally requested one), so a later op legitimately restoring
            // the old value is accepted while a write silently dropped by Save() is caught in ReadBack.
            if (!JsonNode.DeepEquals(row.Read(op.Trail.Item), before))
            {
                changed.Add(new ChangedRow(row.Name, before));
            }
        }

        return new Outcome(at, false, op.Returned, changed);
    }

    private sealed class Touched(Trail? trail, JsonNode? returned, IReadOnlyList<(RowEntry Row, JsonNode? Before)>? written = null)
    {
        public Trail? Trail { get; private set; } = trail;

        public string? DeletedAt { get; private set; }

        public JsonNode? Returned { get; } = returned;

        public IReadOnlyList<(RowEntry Row, JsonNode? Before)> Written { get; } = written ?? [];

        /// <summary>Keeps the address the object had while it was still there, and lets the object go.</summary>
        public void Gone(string at)
        {
            DeletedAt = at;
            Trail = null;
        }
    }
}

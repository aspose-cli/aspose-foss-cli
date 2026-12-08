using System.Text.Json;

namespace Aspose.Foss.Cli.Core;

internal abstract record Op(int Index);

internal sealed record SetOp(int Index, TableAddress At, IReadOnlyList<Prop> Props) : Op(Index);

internal sealed record AddOp(int Index, AddEntry Entry, TableAddress In, IReadOnlyList<ArgValue> Args, IReadOnlyList<Prop> Props) : Op(Index);

internal sealed record DeleteOp(int Index, TableAddress At) : Op(Index);

internal sealed record MoveOp(int Index, TableAddress At, int To) : Op(Index);

internal sealed record DoOp(int Index, ActionEntry Entry, IReadOnlyList<ArgValue> Args) : Op(Index);

internal sealed record Prop(string Name, object? Value);

/// <param name="Value">A decoded value, a <see cref="TableAddress"/> still to look up, or a <see cref="ResourceRef"/> still to fetch.</param>
internal sealed record ArgValue(string Name, object? Value);

/// <summary>Checks an operation document against the table. It reads nothing: what it names outside is only listed.</summary>
internal sealed class OpsParser(TableModel model)
{
    private static readonly string[] Shapes = ["set", "add", "delete", "move", "do"];

    // What an entry may hold beside its shape, in one shape or another.
    private static readonly string[] Members = ["props", "in", "args", "to"];

    private readonly List<ResourceRef> references = [];

    public static Plan Parse(TableModel model, JsonElement document)
    {
        if (document.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(null, "the ops document is an object {\"ops\": [...]}");
        }

        CheckMembers(null, document, ["ops"]);
        if (!document.TryGetProperty("ops", out JsonElement ops) || ops.ValueKind != JsonValueKind.Array || ops.GetArrayLength() == 0)
        {
            throw Invalid(null, "\"ops\" is an array of at least one operation");
        }

        var parser = new OpsParser(model);
        Op[] parsed = [.. ops.EnumerateArray().Select((op, index) => parser.Operation(index, op))];
        return new Plan(parsed, parser.references);
    }

    private Op Operation(int index, JsonElement op)
    {
        string[] shapes = op.ValueKind == JsonValueKind.Object ? [.. Shapes.Where(shape => op.TryGetProperty(shape, out _))] : [];
        if (shapes.Length != 1)
        {
            string? unknown = op.ValueKind == JsonValueKind.Object
                ? op.EnumerateObject().Select(static member => member.Name).FirstOrDefault(name => !Shapes.Contains(name) && !Members.Contains(name))
                : null;
            throw Invalid(index, $"an operation is an object with exactly one of {string.Join(", ", Shapes)}", requested: unknown, available: Shapes);
        }

        return shapes[0] switch
        {
            "set" => Set(index, op),
            "add" => Add(index, op),
            "delete" => Delete(index, op),
            "move" => Move(index, op),
            _ => Do(index, op),
        };
    }

    private SetOp Set(int index, JsonElement op)
    {
        CheckMembers(index, op, ["set", "props"]);
        TableAddress at = Address(index, op.GetProperty("set"), "set");
        if (!op.TryGetProperty("props", out JsonElement props))
        {
            throw Invalid(index, "a set has no props", at.Text);
        }

        IReadOnlyList<Prop> values = Props(index, props, at.Kind, at.Text);
        return values.Count == 0 ? throw Invalid(index, "props names no row", at.Text) : new SetOp(index, at, values);
    }

    private AddOp Add(int index, JsonElement op)
    {
        CheckMembers(index, op, ["add", "in", "args", "props"]);
        string name = Text(index, op.GetProperty("add"), "add");
        if (!model.Adds.Any(add => add.Name == name))
        {
            throw Invalid(index, $"there is no add '{name}'", requested: name, available: model.Adds.Select(static add => add.Name).Distinct());
        }

        if (!op.TryGetProperty("in", out JsonElement written))
        {
            throw Invalid(index, "an add has no in, the address of the object to add to");
        }

        TableAddress parent = Address(index, written, "in");
        AddEntry entry = model.Adds.FirstOrDefault(add => add.Name == name && add.Placement.Parent == parent.Kind)
            ?? throw Invalid(index, $"a {parent.Kind.Name} takes no add '{name}'", parent.Text, name,
                model.Adds.Where(add => add.Placement.Parent == parent.Kind).Select(static add => add.Name));
        IReadOnlyList<ArgValue> args = Arguments(index, op, entry.Arguments);
        IReadOnlyList<Prop> props = op.TryGetProperty("props", out JsonElement values) ? Props(index, values, entry.Placement.Child, parent.Text) : [];
        return new AddOp(index, entry, parent, args, props);
    }

    private DeleteOp Delete(int index, JsonElement op)
    {
        CheckMembers(index, op, ["delete"]);
        TableAddress at = Address(index, op.GetProperty("delete"), "delete");
        return at.Steps.Count > 0 && at.Steps[^1].Placement.Delete is not null
            ? new DeleteOp(index, at)
            : throw Invalid(index, $"a {at.Kind.Name} cannot be deleted", at.Text, at.Kind.Name, Kinds(placement => placement.Delete is not null));
    }

    private MoveOp Move(int index, JsonElement op)
    {
        CheckMembers(index, op, ["move", "to"]);
        TableAddress at = Address(index, op.GetProperty("move"), "move");
        if (at.Steps.Count == 0 || at.Steps[^1].Placement.Move is null)
        {
            throw Invalid(index, $"a {at.Kind.Name} cannot be moved", at.Text, at.Kind.Name, Kinds(placement => placement.Move is not null));
        }

        return op.TryGetProperty("to", out JsonElement to) && to.ValueKind == JsonValueKind.Number && to.TryGetInt32(out int position) && position >= 0
            ? new MoveOp(index, at, position)
            : throw Invalid(index, "a move has a to, a position from 0", at.Text);
    }

    private DoOp Do(int index, JsonElement op)
    {
        CheckMembers(index, op, ["do", "args"]);
        string name = Text(index, op.GetProperty("do"), "do");
        ActionEntry entry = model.Actions.FirstOrDefault(action => action.Name == name)
            ?? throw Invalid(index, $"there is no action '{name}'", requested: name, available: model.Actions.Select(static action => action.Name));
        return new DoOp(index, entry, Arguments(index, op, entry.Arguments));
    }

    private List<Prop> Props(int index, JsonElement props, IKind kind, string at)
    {
        if (props.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(index, "props is an object of rows", at);
        }

        string[] settable = [.. kind.Rows.Where(static row => row.Write is not null).Select(static row => row.Name).Distinct()];
        var values = new List<Prop>();
        foreach (JsonProperty member in props.EnumerateObject())
        {
            if (values.Any(value => value.Name == member.Name))
            {
                throw Invalid(index, $"props.{member.Name} is written twice", at);
            }

            RowEntry row = kind.Rows.FirstOrDefault(row => row.Name == member.Name && row.Write is not null)
                ?? throw Invalid(index, kind.Rows.Any(row => row.Name == member.Name)
                    ? $"row '{member.Name}' of a {kind.Name} is only read"
                    : $"a {kind.Name} has no row '{member.Name}'", at, member.Name, settable);
            values.Add(new Prop(member.Name, Decode(index, row.Kind, member.Value, $"props.{member.Name}", at)));
        }

        return values;
    }

    /// <summary>The arguments in the order they were declared, which is the order they are fetched in.</summary>
    private List<ArgValue> Arguments(int index, JsonElement op, IReadOnlyList<Argument> declared)
    {
        JsonElement args = op.TryGetProperty("args", out JsonElement written) ? written : default;
        if (args.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined))
        {
            throw Invalid(index, "args is an object");
        }

        string[] names = [.. declared.SelectMany(static argument => argument is DocumentArgument { PasswordName: { } password } ? [argument.Name, password] : new[] { argument.Name })];
        if (args.ValueKind == JsonValueKind.Object)
        {
            CheckMembers(index, args, names);
        }

        var values = new List<ArgValue>();
        foreach (Argument argument in declared)
        {
            if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty(argument.Name, out JsonElement value))
            {
                values.Add(new ArgValue(argument.Name, Argument(index, argument, value, args)));
            }
            else if (argument.Required)
            {
                throw Invalid(index, $"args.{argument.Name} is required: {argument.Help}", requested: argument.Name);
            }
        }

        return values;
    }

    private object? Argument(int index, Argument argument, JsonElement value, JsonElement args)
    {
        string field = $"args.{argument.Name}";
        return argument switch
        {
            ValueArgument declared => Decode(index, declared.Kind, value, field, null),
            AddressArgument declared => AddressArgument(index, declared, Text(index, value, field)),
            DocumentArgument { PasswordName: { } password } when args.TryGetProperty(password, out JsonElement variable) =>
                Reference(index, argument, Text(index, value, field), Text(index, variable, $"args.{password}")),
            _ => Reference(index, argument, Text(index, value, field), null),
        };
    }

    private TableAddress AddressArgument(int index, AddressArgument argument, string text)
    {
        TableAddress address = Addresses.Parse(model, text, ErrorCode.OPS_INVALID, index);
        return argument.Kinds.Contains(address.Kind.Name)
            ? address
            : throw Invalid(index, $"args.{argument.Name} names a {address.Kind.Name}", text, address.Kind.Name, argument.Kinds);
    }

    private ResourceRef Reference(int index, Argument argument, string name, string? passwordVariable)
    {
        var reference = new ResourceRef(index, argument, name, passwordVariable);
        references.Add(reference);
        return reference;
    }

    private TableAddress Address(int index, JsonElement value, string field) =>
        Addresses.Parse(model, Text(index, value, field), ErrorCode.OPS_INVALID, index);

    private static string Text(int index, JsonElement value, string field) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : throw Invalid(index, $"{field} is a non-empty string");

    private static object? Decode(int index, ValueKind kind, JsonElement value, string field, string? at)
    {
        try
        {
            return kind.DecodeObject(value);
        }
        catch (FormatException invalid)
        {
            throw Invalid(index, $"{field}: {invalid.Message}", at);
        }
    }

    private IEnumerable<string> Kinds(Func<Placement, bool> can) =>
        model.Placements.Where(can).Select(static placement => placement.Child.Name).Distinct();

    /// <summary>Refuses a member written twice, or one the object does not take.</summary>
    private static void CheckMembers(int? index, JsonElement value, IReadOnlyList<string> allowed)
    {
        var seen = new HashSet<string>();
        foreach (JsonProperty member in value.EnumerateObject())
        {
            if (!seen.Add(member.Name))
            {
                throw Invalid(index, $"'{member.Name}' is written twice");
            }

            if (!allowed.Contains(member.Name))
            {
                throw Invalid(index, $"'{member.Name}' is not known here", requested: member.Name, available: allowed);
            }
        }
    }

    private static CliError Invalid(int? index, string message, string? at = null, string? requested = null, IEnumerable<string>? available = null) =>
        Refusals.Error(ErrorCode.OPS_INVALID, message, index, at, requested, available);
}

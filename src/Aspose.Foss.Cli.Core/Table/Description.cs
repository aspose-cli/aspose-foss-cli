using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>The table written out for a caller, from the declarations and nothing else.</summary>
internal static class Description
{
    public static JsonObject Describe(TableModel model)
    {
        HashSet<IKind> listed = Listed(model);
        return new()
        {
            ["root"] = model.Root.Name,
            ["kinds"] = new JsonArray([.. model.Kinds.Select(kind => (JsonNode)Kind(model, kind, listed))]),
            ["adds"] = new JsonArray([.. model.Adds.Select(static add => (JsonNode)new JsonObject
            {
                ["name"] = add.Name,
                ["help"] = add.Help,
                ["in"] = add.Placement.Parent.Name,
                ["makes"] = add.Placement.Child.Name,
                ["args"] = Arguments(add.Arguments),
            })]),
            ["actions"] = new JsonArray([.. model.Actions.Select(static action => (JsonNode)new JsonObject
            {
                ["name"] = action.Name,
                ["help"] = action.Help,
                ["args"] = Arguments(action.Arguments),
            })]),
        };
    }

    /// <summary>Kinds reachable from the root solely through listed placements.</summary>
    private static HashSet<IKind> Listed(TableModel model)
    {
        HashSet<IKind> listed = [model.Root];
        var pending = new Queue<IKind>([model.Root]);
        while (pending.TryDequeue(out IKind? parent))
        {
            foreach (Placement placement in model.Below(parent))
            {
                if (placement.List is not null && listed.Add(placement.Child))
                {
                    pending.Enqueue(placement.Child);
                }
            }
        }

        return listed;
    }

    private static JsonObject Kind(TableModel model, IKind kind, HashSet<IKind> listed)
    {
        Placement[] placements = [.. model.Placements.Where(placement => placement.Child == kind)];
        var entry = new JsonObject
        {
            ["name"] = kind.Name,
            ["help"] = kind.Help,
            ["addresses"] = new JsonArray([.. Forms(model, kind, []).Select(static form => (JsonNode)form)]),
        };
        Flag(entry, "listed", listed.Contains(kind));
        Flag(entry, "delete", placements.Any(static placement => placement.Delete is not null));
        Flag(entry, "move", placements.Any(static placement => placement.Move is not null));
        entry["rows"] = new JsonArray([.. kind.Rows.Select(static row => (JsonNode)Row(row))]);
        return entry;
    }

    private static JsonObject Row(RowEntry row)
    {
        var entry = new JsonObject
        {
            ["name"] = row.Name,
            ["help"] = row.Help,
            ["value"] = row.Kind.Schema.DeepClone(),
        };
        Flag(entry, "set", row.Write is not null);
        Flag(entry, "searched", Reader.IsSearchable(row));
        if (row.Subtype is not null)
        {
            entry["only"] = row.Subtype;
        }

        return entry;
    }

    /// <summary>The CLI's JSON writes a boolean only when it is true.</summary>
    private static void Flag(JsonObject entry, string name, bool value)
    {
        if (value)
        {
            entry[name] = true;
        }
    }

    /// <summary>
    /// Every address form of a kind, such as <c>page/&lt;ordinal&gt;/annotation/&lt;ordinal&gt;</c>. A kind that holds
    /// itself, directly or through others, is written <c>{kind}</c> where it comes round again, which stands for any of
    /// that kind's forms: a bookmark is <c>bookmark/&lt;ordinal&gt;</c> or <c>{bookmark}/bookmark/&lt;ordinal&gt;</c>.
    /// </summary>
    /// <param name="outer">The kinds whose forms are being written around this one.</param>
    private static IEnumerable<string> Forms(TableModel model, IKind kind, ImmutableHashSet<IKind> outer)
    {
        if (kind == model.Root)
        {
            return [model.Root.Name];
        }

        ImmutableHashSet<IKind> visiting = outer.Add(kind);
        return model.Placements.Where(placement => placement.Child == kind).SelectMany(placement =>
        {
            string step = Addresses.Form(placement);
            if (placement.Parent == model.Root)
            {
                return [step];
            }

            return visiting.Contains(placement.Parent)
                ? [$"{{{placement.Parent.Name}}}/{step}"]
                : Forms(model, placement.Parent, visiting).Select(parent => $"{parent}/{step}");
        });
    }

    private static JsonArray Arguments(IReadOnlyList<Argument> arguments) =>
        new([.. arguments.SelectMany(Argument).Select(static argument => (JsonNode)argument)]);

    private static IEnumerable<JsonObject> Argument(Argument argument)
    {
        var entry = new JsonObject { ["name"] = argument.Name, ["help"] = argument.Help };
        Flag(entry, "required", argument.Required);
        switch (argument)
        {
            case ValueArgument value:
                entry["form"] = "value";
                entry["value"] = value.Kind.Schema.DeepClone();
                break;
            case AddressArgument address:
                entry["form"] = "address";
                entry["kinds"] = new JsonArray([.. address.Kinds.Select(static kind => (JsonNode)kind)]);
                break;
            case FileArgument file:
                entry["form"] = "file";
                entry["extensions"] = new JsonArray([.. file.Formats.SelectMany(static format => format.Extensions).Select(static extension => (JsonNode)extension)]);
                break;
            case PasswordArgument:
                entry["form"] = "passwordEnv";
                break;
            case DocumentArgument document:
                entry["form"] = "document";
                if (document.PasswordName is { } password)
                {
                    yield return entry;
                    yield return new JsonObject
                    {
                        ["name"] = password,
                        ["help"] = $"The environment variable that holds the password of {argument.Name}.",
                        ["form"] = "passwordEnv",
                    };
                    yield break;
                }

                break;
        }

        yield return entry;
    }
}

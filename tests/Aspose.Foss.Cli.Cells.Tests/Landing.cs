using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>
/// The kit's <see cref="Persistence.Check"/> for the two kinds of row it cannot take: a row whose name
/// has a dot (<c>style.font.name</c>; the kit splits the case's name at every dot) and a sheet's name
/// (the kit reads the row again at the address it set it at, which the new name changes). Same rules:
/// the saved file reads the value, it read otherwise before, and the read-back is a fresh read.
/// </summary>
internal static class Landing
{
    public static void Check(SetCase item)
    {
        int dot = item.Row.IndexOf('.');
        (string kind, string row) = (item.Row[..dot], item.Row[(dot + 1)..]);
        using var workspace = new Workspace();
        string prepared = workspace.PathOf("prepared.xlsx");
        JsonObject made = Create(prepared, Prepare(item));
        string at = item.At ?? (string)made["ops"]!.AsArray()[^1]!["at"]!;
        JsonNode? before = Props(prepared, at, kind)[row];

        string changed = workspace.PathOf("changed.xlsx");
        var set = new JsonObject { ["set"] = at, ["props"] = new JsonObject { [row] = item.Value.DeepClone() } };
        JsonObject result = Create(changed, [.. Prepare(item), set]);

        string after = kind == "sheet" && row == "name" ? $"sheet/{(string)item.Value!}" : at;
        JsonObject props = Props(changed, after, kind);
        JsonNode expected = item.ReadsAs ?? item.Value;
        Assert.True(JsonNode.DeepEquals(props[row], expected), $"{item.Row} at {after}: expected {expected.ToJsonString()}, the saved file reads {props[row]?.ToJsonString() ?? "nothing"}");
        Assert.False(JsonNode.DeepEquals(before, expected), $"{item.Row} at {at} already read {expected.ToJsonString()} before the set");
        Assert.True(JsonNode.DeepEquals(result["ops"]!.AsArray()[^1]!["now"], props), $"{item.Row}: the read-back differs from a read of the saved file {props.ToJsonString()}");
    }

    private static JsonNode[] Prepare(SetCase item) => [.. item.Prepare.Select(op => JsonNode.Parse(op)!)];

    private static JsonObject Create(string path, JsonNode[] ops) => ops.Length == 0
        ? Cli.Success("cells", "create", "--out", path)
        : Cli.Success("cells", "create", "--ops", new JsonObject { ["ops"] = new JsonArray(ops) }.ToJsonString(), "--out", path);

    private static JsonObject Props(string file, string at, string kind)
    {
        JsonNode found = Cli.Objects(Cli.Success("cells", "read", file, "--at", at))[0]!;
        Assert.Equal(kind, (string?)found["kind"]);
        return found["props"]!.AsObject();
    }
}

using System.Reflection;
using System.Text.Json.Nodes;
using Xunit;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// One settable row, proven on a real document: the row (<c>page.rotation</c>), the value to set and,
/// only when the engine normalises it, what it reads as. The document is made by <see cref="Start"/>
/// when given, otherwise by <c>create</c>; <see cref="Prepare"/> ops are applied to it first. Without
/// <see cref="At"/> the address is that of the object the last preparing op reports.
/// </summary>
public sealed record SetCase(string Row, JsonNode Value)
{
    /// <summary>Makes the starting document at the given path and returns that path.</summary>
    public Func<string, string>? Start { get; init; }

    /// <summary>Ops, each one JSON object, that bring the document to where the row can be set.</summary>
    public string[] Prepare { get; init; } = [];

    public string? At { get; init; }

    public JsonNode? ReadsAs { get; init; }

    public override string ToString() => Row;
}

/// <summary>
/// Marks a test that proves an add, a delete, a move or an action on the real engine: <c>add page in document</c>,
/// <c>delete page</c>, <c>move shape</c>, <c>do encrypt</c>. An add is named with its parent, as one name can be
/// declared below several parents, each with its own engine call; a test marks only the parents it runs.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class CoversAttribute(string name) : Attribute
{
    public string Name { get; } = name;

    /// <summary>The names every <see cref="CoversAttribute"/> in the assembly gives.</summary>
    public static IEnumerable<string> In(Assembly tests) => tests.GetTypes()
        .SelectMany(type => type.GetMethods())
        .SelectMany(method => method.GetCustomAttributes<CoversAttribute>())
        .Select(covers => covers.Name);
}

/// <summary>
/// What a product declares in <c>schema &lt;product&gt;/ops</c>, and the checks that it really works:
/// every settable row lands in the saved file, and every declaration has a case.
/// </summary>
public sealed class Persistence(string product, string extension, Func<string[], CliRun> cli)
{
    private readonly Lazy<JsonObject> ops = new(() => Expect.Success(cli(["schema", $"{product}/ops"])));
    private readonly Lazy<bool> edits = new(() => Expect.Success(cli(["schema"]))["products"]!.AsArray()
        .Single(item => (string?)item!["id"] == product)!["commands"]!.AsArray()
        .Any(command => (string?)command!["name"] == "edit"));

    /// <summary>Every row declared with <c>set</c>, as <c>kind.row</c>.</summary>
    public IReadOnlyList<string> Settable => [.. Kinds.SelectMany(kind => kind["rows"]!.AsArray()
        .Where(row => row!["set"] is not null)
        .Select(row => $"{kind["name"]}.{row!["name"]}"))];

    /// <summary>Every settable enumeration row with each of its members, as <c>(kind.row, member)</c>.</summary>
    public IReadOnlyList<(string Row, string Member)> SettableEnumMembers => [.. Kinds.SelectMany(kind => kind["rows"]!.AsArray()
        .Where(row => row!["set"] is not null)
        .SelectMany(row => EnumMembers(row!).Select(member => ($"{kind["name"]}.{row!["name"]}", member))))];

    /// <summary>Every enumeration argument of an add with each of its members, as <c>(add.arg, member)</c>.</summary>
    public IReadOnlyList<(string Argument, string Member)> AddEnumMembers => ArgumentEnumMembers("adds");

    /// <summary>Every enumeration argument of an action with each of its members, as <c>(action.arg, member)</c>.</summary>
    public IReadOnlyList<(string Argument, string Member)> ActionEnumMembers => ArgumentEnumMembers("actions");

    /// <summary>Every add with its parent, every kind's delete and move, and every action: <c>add page in document</c>, <c>do encrypt</c>.</summary>
    public IReadOnlyList<string> Named => [
        .. ops.Value["adds"]!.AsArray().Select(add => $"add {add!["name"]} in {add["in"]}"),
        .. Kinds.Where(kind => kind["delete"] is not null).Select(kind => $"delete {kind["name"]}"),
        .. Kinds.Where(kind => kind["move"] is not null).Select(kind => $"move {kind["name"]}"),
        .. ops.Value["actions"]!.AsArray().Select(action => $"do {action!["name"]}")];

    private IEnumerable<JsonObject> Kinds => ops.Value["kinds"]!.AsArray().Select(kind => kind!.AsObject());

    private IReadOnlyList<(string Argument, string Member)> ArgumentEnumMembers(string section) => [.. ops.Value[section]!.AsArray()
        .SelectMany(op => (op!["args"] as JsonArray ?? [])
            .SelectMany(arg => EnumMembers(arg!).Select(member => ($"{op["name"]}.{arg!["name"]}", member))))
        .Distinct()];

    private static string[] EnumMembers(JsonNode declared) =>
        declared["value"]?["enum"] is JsonArray members ? Expect.Strings(members) : [];

    /// <summary>Fails, naming each, for a declaration without a case and a case for what is not declared.</summary>
    public void AssertCovered(IEnumerable<SetCase> cases, IEnumerable<string> named)
    {
        string[] missing = [.. Settable.Except(cases.Select(item => item.Row)).Select(row => $"set {row}"), .. Named.Except(named)];
        string[] undeclared = [.. cases.Select(item => item.Row).Except(Settable).Select(row => $"set {row}"), .. named.Except(Named)];
        Assert.True(
            missing.Length == 0 && undeclared.Length == 0,
            $"{product}: declared without a case: [{string.Join(", ", missing)}]; a case for what is not declared: [{string.Join(", ", undeclared)}]");
    }

    /// <summary>
    /// Reads the row, sets it, and reads it again from the saved file: it must read as asked and differ
    /// from before, and the set's read-back must be what a fresh read of the saved file gives.
    /// </summary>
    public void Check(SetCase item)
    {
        // A kind's name has no dot; a row's may, as in style.font.name.
        string[] name = item.Row.Split('.', 2);
        using var workspace = new Workspace();
        (string prepared, string? preparedAt) = MakePrepared(item, workspace);
        string at = item.At ?? preparedAt ?? throw new InvalidOperationException($"{item.Row}: give At, or a preparing op that reports an object");
        JsonNode? before = Props(prepared, at, name[0])[name[1]];

        string changed = workspace.PathOf("changed" + extension);
        var set = new JsonObject { ["set"] = at, ["props"] = new JsonObject { [name[1]] = item.Value.DeepClone() } };
        JsonObject result = Expect.Success(edits.Value
            ? cli([product, "edit", prepared, "--ops", Ops([set]), "--out", changed])
            : cli([product, "create", "--ops", Ops([.. item.Prepare.Select(op => JsonNode.Parse(op)!), set]), "--out", changed]));

        // The set may have changed the object's own address, as a sheet's name does: it is read where the result says it is.
        JsonNode report = result["ops"]!.AsArray()[^1]!;
        JsonObject after = Props(changed, report["at"]!.GetValue<string>(), name[0]);
        JsonNode? expected = item.ReadsAs ?? item.Value;
        Assert.True(JsonNode.DeepEquals(after[name[1]], expected), $"{item.Row} at {at}: set {item.Value.ToJsonString()}, expected {expected.ToJsonString()}, the saved file reads {Text(after[name[1]])}");
        Assert.False(JsonNode.DeepEquals(before, expected), $"{item.Row} at {at} already read {Text(before)} before the set, so the case proves nothing");
        JsonNode? now = report["now"];
        Assert.True(JsonNode.DeepEquals(now, after), $"{item.Row} at {at}: the read-back gives {Text(now)}, a read of the saved file {after.ToJsonString()}");
    }

    /// <returns>The prepared file, and the address the last preparing op reports, if any.</returns>
    private (string File, string? At) MakePrepared(SetCase item, Workspace workspace)
    {
        string prepared = workspace.PathOf("prepared" + extension);
        string[] prepare = item.Prepare.Length == 0 ? [] : ["--ops", Ops([.. item.Prepare.Select(op => JsonNode.Parse(op)!)])];
        if (item.Start is null)
        {
            return (prepared, LastAt(Expect.Success(cli([product, "create", .. prepare, "--out", prepared]))));
        }

        if (!edits.Value)
        {
            throw new InvalidOperationException($"{product} has no edit: a case starts from create, so it gives no Start");
        }

        string start = item.Start(workspace.PathOf("start" + extension));
        return prepare.Length == 0 ? (start, null) : (prepared, LastAt(Expect.Success(cli([product, "edit", start, .. prepare, "--out", prepared]))));
    }

    private JsonObject Props(string file, string at, string kind)
    {
        JsonNode found = Expect.Success(cli([product, "read", file, "--at", at]))["objects"]!.AsArray()[0]!;
        Assert.True((string?)found["kind"] == kind, $"{at} is a {found["kind"]}, not a {kind}");
        return found["props"]!.AsObject();
    }

    private static string? LastAt(JsonObject result) => result["ops"]!.AsArray().LastOrDefault()?["at"]?.GetValue<string>();

    private static string Ops(JsonNode[] ops) => new JsonObject { ["ops"] = new JsonArray(ops) }.ToJsonString();

    private static string Text(JsonNode? node) => node?.ToJsonString() ?? "nothing";
}

using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core.Tests.Toy;

// Runs an operation document over a toy document in memory, as the edit command does around its file steps.
public static class Batches
{
    public static IReadOnlyList<OpReport> Edit(ToyDoc doc, string ops) => Edit(doc, ops, NoOutsideThings).Reports;

    // Over the toy table with the declarations only some tests need.
    public static IReadOnlyList<OpReport> EditWithEdges(ToyDoc doc, string ops) => Edit(ToyTable.BuildWithEdges(), doc, ops, NoOutsideThings).Reports;

    public static (IReadOnlyList<OpReport> Reports, Applied Applied) Edit(
        ToyDoc doc, string ops, Func<ResourceRef, (object Value, IDisposable? Owner)> resolve) => Edit(ToyTable.Build(), doc, ops, resolve);

    private static (IReadOnlyList<OpReport> Reports, Applied Applied) Edit(
        DocumentTable<ToyDoc> table, ToyDoc doc, string ops, Func<ResourceRef, (object Value, IDisposable? Owner)> resolve)
    {
        Plan plan = Table.Parse(table, Json.Parse(ops));
        using BoundBatch batch = Table.Bind(plan, resolve);
        Applied applied = Table.Apply(table, doc, batch);
        return (Table.ReadBack(table, ToyFile.RoundTrip(doc), applied), applied);
    }

    public static CliError Refusal(ToyDoc doc, string ops) => Assert.Throws<CliError>(() => Edit(doc, ops));

    public static CliError RefusalWithEdges(ToyDoc doc, string ops) => Assert.Throws<CliError>(() => EditWithEdges(doc, ops));

    public static int Int(this JsonObject? props, string row) => props![row]!.GetValue<int>();

    public static string Text(this JsonObject? props, string row) => props![row]!.GetValue<string>();

    public static string[] Strings(this JsonNode? array) => [.. array!.AsArray().Select(n => n!.GetValue<string>())];

    private static (object, IDisposable?) NoOutsideThings(ResourceRef reference) =>
        throw new InvalidOperationException($"The batch names {reference.Name}, which this test does not provide.");
}

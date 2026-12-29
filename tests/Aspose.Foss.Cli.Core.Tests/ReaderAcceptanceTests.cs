using System.Globalization;
using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core.Tests;

public class ReaderAcceptanceTests
{
    private sealed class BranchDoc
    {
        public List<Alpha> Alphas { get; init; } = [];

        public List<Beta> Betas { get; init; } = [];
    }

    private sealed class Alpha
    {
        public string Name { get; init; } = "";

        public List<Gamma> Gammas { get; init; } = [];
    }

    private sealed class Gamma
    {
        public string Name { get; init; } = "";
    }

    private sealed class Beta
    {
        public string Name { get; init; } = "";
    }

    private sealed class ListCounts
    {
        public int Alpha { get; set; }

        public int Gamma { get; set; }

        public int Beta { get; set; }
    }

    private sealed class TagDoc
    {
        public string[] Tags { get; init; } = [];
    }

    private static readonly ValueKind<string[]> StringArray = new(
        new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        static _ => throw new FormatException("read-only"),
        static items => new JsonArray([.. items.Select(static item => JsonValue.Create(item))]));

    private static (DocumentTable<BranchDoc> Table, ListCounts Counts, BranchDoc Doc) BuildBranchTable(bool alphaSearchable = false)
    {
        var counts = new ListCounts();

        ObjectKind<BranchDoc> root = new("root", "The root.");
        ObjectKind<Alpha> alpha = new("alpha", "An alpha branch item.");
        alpha.Add(new Row<Alpha, string>("name", "The name.", ValueKinds.Text, item => item.Name)
        {
            Searchable = alphaSearchable,
        });
        ObjectKind<Gamma> gamma = new("gamma", "A gamma leaf item.");
        gamma.Add(new Row<Gamma, string>("name", "The name.", ValueKinds.Text, item => item.Name));
        ObjectKind<Beta> beta = new("beta", "A beta branch item.");
        beta.Add(new Row<Beta, string>("name", "The name.", ValueKinds.Text, item => item.Name));

        DocumentTable<BranchDoc> table = new(root);
        table.Place(root, alpha, new Locator<BranchDoc, Alpha>(
            "alpha",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Alphas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Alphas.Count ? [doc.Alphas[n - 1]] : [])
        {
            List = doc =>
            {
                counts.Alpha++;
                return doc.Alphas;
            },
        });
        table.Place(alpha, gamma, new Locator<Alpha, Gamma>(
            "gamma",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (parent, item) => [(parent.Gammas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (parent, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= parent.Gammas.Count ? [parent.Gammas[n - 1]] : [])
        {
            List = parent =>
            {
                counts.Gamma++;
                return parent.Gammas;
            },
        });
        table.Place(root, beta, new Locator<BranchDoc, Beta>(
            "beta",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Betas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Betas.Count ? [doc.Betas[n - 1]] : [])
        {
            List = doc =>
            {
                counts.Beta++;
                return doc.Betas;
            },
        });

        BranchDoc doc = new()
        {
            Alphas =
            [
                new Alpha { Name = "a1", Gammas = [new Gamma { Name = "g1" }] },
                new Alpha { Name = "a2", Gammas = [new Gamma { Name = "g2" }] },
            ],
            Betas = [new Beta { Name = "b1" }],
        };
        return (table, counts, doc);
    }

    private static DocumentTable<TagDoc> BuildTagTable()
    {
        ObjectKind<TagDoc> root = new("document", "The document.");
        root.Add(new Row<TagDoc, string[]>("tags", "Searchable tag list.", StringArray, doc => doc.Tags)
        {
            Searchable = true,
        });
        return new DocumentTable<TagDoc>(root);
    }

    [Fact]
    public void Read_with_kind_does_not_list_sibling_branch_that_cannot_reach_it()
    {
        (DocumentTable<BranchDoc> table, ListCounts counts, BranchDoc doc) = BuildBranchTable();

        Window<Item> window = Table.Read(table, doc, null, ["alpha"], null, 500);

        Assert.Equal(["alpha/1", "alpha/2"], window.Items.Select(item => item.At));
        Assert.Equal(1, counts.Alpha);
        Assert.Equal(0, counts.Beta);
    }

    [Fact]
    public void Read_with_nested_kind_walks_ancestor_branch_and_skips_unrelated_sibling_branch()
    {
        (DocumentTable<BranchDoc> table, ListCounts counts, BranchDoc doc) = BuildBranchTable();

        Window<Item> window = Table.Read(table, doc, null, ["gamma"], null, 500);

        Assert.Equal(["alpha/1/gamma/1", "alpha/2/gamma/1"], window.Items.Select(item => item.At));
        Assert.Equal(1, counts.Alpha);
        Assert.Equal(2, counts.Gamma);
        Assert.Equal(0, counts.Beta);
    }

    [Fact]
    public void Read_with_kind_refuses_from_on_pruned_branch_as_OPTION_INVALID()
    {
        (DocumentTable<BranchDoc> table, _, BranchDoc doc) = BuildBranchTable();
        Assert.Equal(["beta/1"], Table.Read(table, doc, null, [], "beta/1", 500).Items.Select(item => item.At));

        CliError error = Assert.Throws<CliError>(() => Table.Read(table, doc, null, ["alpha"], "beta/1", 500));

        Assert.Equal(ErrorCode.OPTION_INVALID, error.Code);
    }

    [Fact]
    public void Searchable_string_array_row_matches_literally_and_case_insensitively_without_offset()
    {
        DocumentTable<TagDoc> table = BuildTagTable();
        TagDoc doc = new() { Tags = ["Apple", "Banana", "Cherry"] };

        Hit exact = Assert.Single(Table.Search(table, doc, null, new Query("Banana", false, false), null, 500).Items);
        Assert.Equal(("document", "tags", "Banana", (int?)null, (string?)null), (exact.At, exact.Row, exact.Text, exact.Offset, exact.Rect));

        Hit folded = Assert.Single(Table.Search(table, doc, null, new Query("apple", false, false), null, 500).Items);
        Assert.Equal(("document", "tags", "Apple", (int?)null, (string?)null), (folded.At, folded.Row, folded.Text, folded.Offset, folded.Rect));
    }

    [Fact]
    public void Searchable_string_array_row_honors_match_case()
    {
        DocumentTable<TagDoc> table = BuildTagTable();
        TagDoc doc = new() { Tags = ["Apple", "banana"] };

        Assert.Empty(Table.Search(table, doc, null, new Query("apple", false, true), null, 500).Items);

        Hit exact = Assert.Single(Table.Search(table, doc, null, new Query("Apple", false, true), null, 500).Items);
        Assert.Equal(("document", "tags", "Apple", (int?)null), (exact.At, exact.Row, exact.Text, exact.Offset));
    }

    [Fact]
    public void Searchable_string_array_row_supports_regex_across_elements_without_offset()
    {
        DocumentTable<TagDoc> table = BuildTagTable();
        TagDoc doc = new() { Tags = ["Apple", "Banana", "Cherry"] };

        Hit[] hits = [.. Table.Search(table, doc, null, new Query("^(Apple|Banana)$", true, false), null, 500).Items];

        Assert.Equal(
            [("document", "tags", "Apple", (int?)null), ("document", "tags", "Banana", (int?)null)],
            hits.Select(hit => (hit.At, hit.Row, hit.Text, hit.Offset)));
    }

    [Fact]
    public void Searchable_string_array_row_yields_no_hit_for_empty_string_elements()
    {
        DocumentTable<TagDoc> table = BuildTagTable();

        Hit nonEmpty = Assert.Single(Table.Search(table, new TagDoc { Tags = ["", "Apple", ""] }, null, new Query("Apple", false, false), null, 500).Items);
        Assert.Equal(("Apple", (int?)null), (nonEmpty.Text, nonEmpty.Offset));

        TagDoc onlyEmpty = new() { Tags = [""] };
        Assert.Empty(Table.Search(table, onlyEmpty, null, new Query("^$", true, false), null, 500).Items);
        Assert.Empty(Table.Search(table, onlyEmpty, null, new Query(".*", true, false), null, 500).Items);
        Assert.Empty(Table.Search(table, new TagDoc { Tags = [] }, null, new Query(".*", true, false), null, 500).Items);
    }

    [Fact]
    public void Searchable_string_array_row_throws_OPTION_INVALID_on_regex_timeout()
    {
        DocumentTable<TagDoc> table = BuildTagTable();
        TagDoc doc = new() { Tags = [new string('a', 60) + "!"] };

        CliError error = Assert.Throws<CliError>(() => Table.Search(table, doc, null, new Query("(a+)+b", true, false), null, 500));

        Assert.Equal(ErrorCode.OPTION_INVALID, error.Code);
    }

    [Fact]
    public void Read_with_kind_handles_cyclic_placements_and_skips_unrelated_siblings()
    {
        var betaCalls = 0;
        ObjectKind<BranchDoc> root = new("root", "The root.");
        ObjectKind<Alpha> node = new("node", "A recursive node.");
        ObjectKind<Beta> beta = new("beta", "An unrelated branch.");

        DocumentTable<BranchDoc> table = new(root);
        table.Place(root, node, new Locator<BranchDoc, Alpha>(
            "node",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Alphas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Alphas.Count ? [doc.Alphas[n - 1]] : [])
        {
            List = doc => doc.Alphas,
        });
        table.Place(node, node, new Locator<Alpha, Alpha>(
            "node",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (_, _) => ["1"],
            (_, _) => [])
        {
            List = _ => [],
        });
        table.Place(root, beta, new Locator<BranchDoc, Beta>(
            "beta",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Betas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Betas.Count ? [doc.Betas[n - 1]] : [])
        {
            List = doc =>
            {
                betaCalls++;
                return doc.Betas;
            },
        });

        BranchDoc doc = new() { Alphas = [new Alpha { Name = "n1" }], Betas = [new Beta { Name = "b1" }] };

        Window<Item> window = Table.Read(table, doc, null, ["node"], null, 500);

        Assert.Equal(["node/1"], window.Items.Select(item => item.At));
        Assert.Equal(0, betaCalls);
    }

    [Fact]
    public void Read_with_kind_below_unlisted_step_keeps_NOT_LISTED_warning_and_supports_at_below_it()
    {
        var betaCalls = 0;
        ObjectKind<BranchDoc> root = new("root", "The root.");
        ObjectKind<Alpha> range = new("range", "An unlisted range.");
        ObjectKind<Gamma> cell = new("cell", "A cell inside a range.");
        ObjectKind<Beta> beta = new("beta", "An unrelated branch.");

        DocumentTable<BranchDoc> table = new(root);
        table.Place(root, range, new Locator<BranchDoc, Alpha>(
            "range",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Alphas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Alphas.Count ? [doc.Alphas[n - 1]] : []));
        table.Place(range, cell, new Locator<Alpha, Gamma>(
            "cell",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (parent, item) => [(parent.Gammas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (parent, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= parent.Gammas.Count ? [parent.Gammas[n - 1]] : [])
        {
            List = parent => parent.Gammas,
        });
        table.Place(root, beta, new Locator<BranchDoc, Beta>(
            "beta",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, item) => [(doc.Betas.IndexOf(item) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Betas.Count ? [doc.Betas[n - 1]] : [])
        {
            List = doc =>
            {
                betaCalls++;
                return doc.Betas;
            },
        });

        BranchDoc doc = new()
        {
            Alphas = [new Alpha { Name = "r1", Gammas = [new Gamma { Name = "c1" }] }],
            Betas = [new Beta { Name = "b1" }],
        };

        Window<Item> fromRoot = Table.Read(table, doc, null, ["cell"], null, 500);
        Assert.Empty(fromRoot.Items);
        Assert.Equal(["range/<ordinal>"], fromRoot.Skipped);
        Assert.Equal(0, betaCalls);

        Window<Item> fromRange = Table.Read(table, doc, "range/1", ["cell"], null, 500);
        Assert.Equal(["range/1/cell/1"], fromRange.Items.Select(item => item.At));
        Assert.Empty(fromRange.Skipped);
        Assert.Equal(0, betaCalls);
    }

    [Fact]
    public void Searchable_array_ignores_non_string_or_null_elements_and_keeps_object_hits_together_across_limit()
    {
        ValueKind<JsonArray> mixedArray = new(
            new JsonObject { ["type"] = "array" },
            static _ => throw new FormatException("read-only"),
            static array => (JsonArray)array.DeepClone());

        ObjectKind<BranchDoc> root = new("root", "The root.");
        ObjectKind<Alpha> item = new("item", "An item.");
        item.Add(new Row<Alpha, JsonArray>("values", "Mixed values.", mixedArray, a => new JsonArray(null, 42, $"{a.Name}-one", true, $"{a.Name}-two"))
        {
            Searchable = true,
        });

        DocumentTable<BranchDoc> table = new(root);
        table.Place(root, item, new Locator<BranchDoc, Alpha>(
            "item",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (doc, entry) => [(doc.Alphas.IndexOf(entry) + 1).ToString(CultureInfo.InvariantCulture)],
            (doc, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= doc.Alphas.Count ? [doc.Alphas[n - 1]] : [])
        {
            List = doc => doc.Alphas,
        });

        BranchDoc doc = new() { Alphas = [new Alpha { Name = "hit" }, new Alpha { Name = "hit" }] };

        // Limit 1 must keep both hits of item/1 together and resume cleanly at item/2.
        Window<Hit> first = Table.Search(table, doc, null, new Query("hit", false, false), null, 1);
        Assert.Equal([("item/1", "values", "hit", (int?)null), ("item/1", "values", "hit", (int?)null)],
            first.Items.Select(hit => (hit.At, hit.Row, hit.Text, hit.Offset)));
        Assert.Equal("item/2", first.Next);

        Window<Hit> second = Table.Search(table, doc, null, new Query("hit", false, false), first.Next, 1);
        Assert.Equal([("item/2", "values", "hit", (int?)null), ("item/2", "values", "hit", (int?)null)],
            second.Items.Select(hit => (hit.At, hit.Row, hit.Text, hit.Offset)));
        Assert.Null(second.Next);
    }

    [Fact]
    public void Search_prunes_non_searchable_sibling_and_leaf_branches_and_never_sets_next_to_a_non_searchable_leaf()
    {
        (DocumentTable<BranchDoc> table, ListCounts counts, _) = BuildBranchTable(alphaSearchable: true);
        BranchDoc doc = new()
        {
            Alphas =
            [
                new Alpha { Name = "hit-1", Gammas = [new Gamma { Name = "hit-g1" }] },
                new Alpha { Name = "hit-2", Gammas = [new Gamma { Name = "hit-g2" }] },
            ],
            Betas = [new Beta { Name = "hit-b1" }],
        };

        Window<Hit> first = Table.Search(table, doc, null, new Query("hit", false, false), null, 1);

        Assert.Equal(["alpha/1"], first.Items.Select(hit => hit.At));
        Assert.Equal("alpha/2", first.Next);
        Assert.Equal(1, counts.Alpha);
        Assert.Equal(0, counts.Gamma);
        Assert.Equal(0, counts.Beta);

        Window<Hit> second = Table.Search(table, doc, null, new Query("hit", false, false), first.Next, 1);

        Assert.Equal(["alpha/2"], second.Items.Select(hit => hit.At));
        Assert.Null(second.Next);
        Assert.Equal(0, counts.Gamma);
        Assert.Equal(0, counts.Beta);
    }

    [Fact]
    public void Search_with_no_searchable_kinds_returns_empty_without_listing_any_branch()
    {
        (DocumentTable<BranchDoc> table, ListCounts counts, BranchDoc doc) = BuildBranchTable(alphaSearchable: false);

        Window<Hit> window = Table.Search(table, doc, null, new Query("a", false, false), null, 50);

        Assert.Empty(window.Items);
        Assert.Null(window.Next);
        Assert.Equal(0, counts.Alpha);
        Assert.Equal(0, counts.Gamma);
        Assert.Equal(0, counts.Beta);
    }
}

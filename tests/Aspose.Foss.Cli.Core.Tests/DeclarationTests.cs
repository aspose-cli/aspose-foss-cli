namespace Aspose.Foss.Cli.Core.Tests;

public class DeclarationTests
{
    private sealed class Doc
    {
        public List<Child> Children { get; } = [];
    }

    private sealed class Child;

    private static Locator<Doc, Child> ChildLocator(string segment) =>
        Locators.ByPosition<Doc, Child>(segment, d => d.Children, (d, c) => d.Children.IndexOf(c));

    private static Adder<Doc, Child> ChildAdder(string name) =>
        new(name, "Adds a child.", [], (d, _) =>
        {
            Child child = new();
            d.Children.Add(child);
            return child;
        });

    [Fact]
    public void Adding_a_duplicate_row_name_on_a_kind_throws_ArgumentException()
    {
        ObjectKind<Doc> kind = new("doc", "Doc.");
        kind.Add(new Row<Doc, string>("name", "First.", ValueKinds.Text, _ => ""));

        Assert.Throws<ArgumentException>(() =>
            kind.Add(new Row<Doc, int>("name", "Duplicate.", ValueKinds.Integer, _ => 0)));
    }

    [Fact]
    public void Placing_a_duplicate_segment_under_the_same_parent_throws_ArgumentException()
    {
        ObjectKind<Doc> root = new("doc", "Doc.");
        ObjectKind<Child> first = new("first", "First.");
        ObjectKind<Child> second = new("second", "Second.");
        DocumentTable<Doc> table = new(root);
        table.Place(root, first, ChildLocator("item"));

        Assert.Throws<ArgumentException>(() => table.Place(root, second, ChildLocator("item")));
    }

    [Fact]
    public void Placing_a_duplicate_add_name_under_the_same_parent_throws_ArgumentException()
    {
        ObjectKind<Doc> root = new("doc", "Doc.");
        ObjectKind<Child> first = new("first", "First.");
        ObjectKind<Child> second = new("second", "Second.");
        DocumentTable<Doc> samePlace = new(root);

        Assert.Throws<ArgumentException>(() => samePlace.Place(root, first, ChildLocator("first"), ChildAdder("item"), ChildAdder("item")));

        DocumentTable<Doc> acrossPlaces = new(root);
        acrossPlaces.Place(root, first, ChildLocator("first"), ChildAdder("item"));

        Assert.Throws<ArgumentException>(() => acrossPlaces.Place(root, second, ChildLocator("second"), ChildAdder("item")));
    }

    [Fact]
    public void Registering_a_duplicate_action_name_throws_ArgumentException()
    {
        ObjectKind<Doc> root = new("doc", "Doc.");
        DocumentTable<Doc> table = new(root);
        table.Action(new TableAction<Doc>("ping", "First.", [], (_, _) => new Effect()));

        Assert.Throws<ArgumentException>(() =>
            table.Action(new TableAction<Doc>("ping", "Duplicate.", [], (_, _) => new Effect())));
    }
}

using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// A shelf of boxes whose engine cannot read the size of a broken box. A box breaks only in the
// reopened document, as with an engine that saves what it cannot read again.
public class ReadBackTests
{
    private const string Broke = "The engine cannot read this box.";

    private sealed class Shelf
    {
        public List<Box> Boxes { get; } = [];
    }

    private sealed class Box(string name)
    {
        public string Name { get; } = name;

        public int Size { get; set; }

        public bool Broken { get; set; }
    }

    private static DocumentTable<Shelf> Build()
    {
        ObjectKind<Shelf> shelf = new("shelf", "A shelf.");
        ObjectKind<Box> box = new("box", "A box.");
        box.Add(new Row<Box, int>("size", "The size.", ValueKinds.Integer, b => b.Broken ? throw new InvalidOperationException(Broke) : b.Size)
        {
            Set = (b, v) => b.Size = v,
        });
        DocumentTable<Shelf> table = new(shelf);
        table.Place(shelf, box, new Locator<Shelf, Box>(
            "box",
            [ValueKinds.Key("name", "^[a-z]+$")],
            (s, b) => [b.Name],
            (s, key) => s.Boxes.Where(b => b.Name == key[0]))
        {
            List = s => s.Boxes,
        });
        return table;
    }

    private static Shelf Boxes(params string[] names)
    {
        Shelf shelf = new();
        shelf.Boxes.AddRange(names.Select(name => new Box(name)));
        return shelf;
    }

    [Fact]
    public void An_engine_exception_while_one_operation_is_read_back_names_that_operation()
    {
        DocumentTable<Shelf> table = Build();
        Plan plan = Table.Parse(table, Json.Parse("""
            {"ops": [{"set": "box/a", "props": {"size": 1}}, {"set": "box/b", "props": {"size": 2}}, {"set": "box/c", "props": {"size": 3}}]}
            """));
        using BoundBatch batch = Table.Bind(plan, reference => throw new InvalidOperationException($"The batch names {reference.Name}."));
        Applied applied = Table.Apply(table, Boxes("a", "b", "c"), batch);
        Shelf reopened = Boxes("a", "b", "c");
        reopened.Boxes[1].Broken = true;

        OperationFailure failure = Assert.Throws<OperationFailure>(() => Table.ReadBack(table, reopened, applied));

        Assert.Equal(1, failure.Index);
        Assert.Equal(Broke, Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
    }
}

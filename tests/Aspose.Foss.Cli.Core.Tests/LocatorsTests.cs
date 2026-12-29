namespace Aspose.Foss.Cli.Core.Tests;

public class LocatorsTests
{
    [Fact]
    public void Indexed_ByPosition_finds_an_item_directly_without_walking_earlier_items()
    {
        List<int> touched = [];
        Locator<string[], string> locator = Locators.ByPosition<string[], string>(
            "item",
            parent => parent.Length,
            (parent, index) =>
            {
                touched.Add(index);
                return parent[index];
            },
            (parent, item) => Array.IndexOf(parent, item));
        string[] data = ["a", "b", "c", "d", "e"];

        Assert.Equal(["e"], locator.Find(data, ["5"]));
        Assert.Equal([4], touched);

        touched.Clear();
        Assert.Empty(locator.Find(data, ["6"]));
        Assert.Empty(touched);

        Assert.Equal(["3"], locator.KeyOf(data, "c"));
    }

    [Fact]
    public void Indexed_ByPosition_lists_items_lazily()
    {
        List<int> touched = [];
        Locator<string[], string> locator = Locators.ByPosition<string[], string>(
            "item",
            parent => parent.Length,
            (parent, index) =>
            {
                touched.Add(index);
                return parent[index];
            },
            (parent, item) => Array.IndexOf(parent, item));
        string[] data = ["a", "b", "c", "d", "e"];

        Assert.Equal(["a", "b"], locator.List!(data).Take(2));
        Assert.Equal([0, 1], touched);
    }

    [Fact]
    public void Ordinal_refuses_a_negative_index_as_ENGINE_ERROR()
    {
        CliError error = Assert.Throws<CliError>(() => Locators.Ordinal(-1));

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
        Assert.Equal("1", Locators.Ordinal(0));
    }
}

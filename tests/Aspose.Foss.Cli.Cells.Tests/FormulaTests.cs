using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A formula is stored and never calculated; the order of value and formula in one set decides what is kept.
public sealed class FormulaTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public FormulaTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    private Cell Set(string props)
    {
        Cli.Create(book, $$"""{"set": "sheet/Sheet1/cell/B1", "props": {{props}}""" + "}");
        return new Workbook(new MemoryStream(File.ReadAllBytes(book))).Worksheets[0].Cells["B1"];
    }

    [Fact]
    public void A_value_set_before_the_formula_is_stored_as_the_formula_s_result()
    {
        Cell cell = Set("""{"value": 777, "formula": "SUM(1,2)"}""");

        Assert.Equal(("=SUM(1,2)", 777.0), (cell.Formula, Convert.ToDouble(cell.Value)));
    }

    [Fact]
    public void A_formula_set_alone_is_stored_without_a_result()
    {
        Cell cell = Set("""{"formula": "40+2"}""");

        Assert.Equal(("=40+2", null), (cell.Formula, cell.Value));
    }

    [Fact]
    public void A_value_set_after_the_formula_removes_the_formula()
    {
        Cell cell = Set("""{"formula": "SUM(1,2)", "value": 5}""");

        Assert.Equal(("", 5.0), (cell.Formula, Convert.ToDouble(cell.Value)));
    }

    [Fact]
    public void Text_set_as_a_value_stays_text_even_when_it_looks_like_a_formula()
    {
        Cell cell = Set("""{"value": "=1+1"}""");

        Assert.Equal((CellValueType.IsString, "=1+1", ""), (cell.Type, cell.Value, cell.Formula));
    }
}

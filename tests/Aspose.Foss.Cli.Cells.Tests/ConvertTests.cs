using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The PDF a convert writes is read back through the PDF product of the real executable.
public sealed class ConvertTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;
    private readonly string pdf;

    public ConvertTests()
    {
        book = workspace.PathOf("book.xlsx");
        pdf = workspace.PathOf("book.pdf");
    }

    public void Dispose() => workspace.Dispose();

    private JsonObject Convert() => Cli.Success("cells", "convert", book, "--to", "pdf", "--out", pdf);

    /// <summary>The text of each page of the PDF, in page order.</summary>
    private string[] Pages()
    {
        CliRun run = RealCli.Run("pdf", "read", pdf, "--kind", "page");
        Assert.True(run.ExitCode == 0, run.ToString());
        return [.. Cli.Objects(run.Result).Select(page => (string)page!["props"]!["text"]!)];
    }

    private static string Words(string text) => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Every_visible_sheet_is_converted_in_workbook_order_and_a_hidden_one_is_not()
    {
        Cli.Create(
            book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "Alpha"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "Secret"}, "props": {"visibilityType": "Hidden"}}""",
            """{"set": "sheet/Secret/cell/A1", "props": {"value": "Hush"}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "Second"}}""",
            """{"set": "sheet/Second/cell/A1", "props": {"value": "Beta"}}""");

        JsonObject result = Convert();

        Assert.Equal("pdf", (string?)result["format"]);
        Assert.Equal(pdf, (string?)result["output"]!["path"]);
        Assert.Equal(["Alpha", "Beta"], Pages().Select(Words));
    }

    [Fact]
    public void A_formula_shows_the_value_stored_as_its_result_and_one_without_a_result_shows_nothing()
    {
        Cli.Create(
            book,
            """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "Total"}}""",
            """{"set": "sheet/Sheet1/cell/B1", "props": {"value": 777, "formula": "SUM(1,2)"}}""",
            """{"set": "sheet/Sheet1/cell/C1", "props": {"formula": "40+2"}}""");

        Convert();

        // Nothing calculates the formulas: 3 and 42 would only appear if something did.
        Assert.Equal(["Total 777"], Pages().Select(Words));
    }

    [Fact]
    public void A_workbook_built_with_the_engine_converts_with_its_number_formats()
    {
        using (var workbook = new Workbook())
        {
            Cell cell = workbook.Worksheets[0].Cells["A1"];
            cell.PutValue(1234.5);
            Style style = cell.GetStyle();
            style.NumberFormat = "#,##0.00";
            cell.SetStyle(style);
            workbook.Save(book, SaveFormat.Xlsx);
        }

        Convert();

        Assert.Equal(["1,234.50"], Pages().Select(Words));
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("png")]
    public void Convert_writes_pdf_only_so_no_workbook_can_be_saved_anew_as_xlsx(string format)
    {
        Cli.Create(book);

        JsonObject error = Cli.Failure("FORMAT_UNSUPPORTED", 6, "cells", "convert", book, "--to", format, "--out", workspace.PathOf("out." + format));

        Assert.Equal(format, (string?)error["details"]!["requested"]);
        Assert.Equal(["pdf"], Cli.Strings(error["details"]!["available"]));
    }

    [Fact]
    public void An_out_path_that_is_not_a_pdf_is_refused_before_anything_is_written()
    {
        Cli.Create(book);
        string xlsx = workspace.PathOf("out.xlsx");

        JsonObject error = Cli.Failure("FORMAT_UNSUPPORTED", 6, "cells", "convert", book, "--to", "pdf", "--out", xlsx);

        Assert.Equal(".xlsx", (string?)error["details"]!["requested"]);
        Assert.Equal([".pdf"], Cli.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(xlsx));
    }

    [Fact]
    public void An_existing_output_is_kept_without_overwrite_and_replaced_with_it()
    {
        Cli.Create(book, """{"set": "sheet/Sheet1/cell/A1", "props": {"value": "Fresh"}}""");
        File.WriteAllText(pdf, "old");

        Cli.Failure("OUTPUT_EXISTS", 5, "cells", "convert", book, "--to", "pdf", "--out", pdf);
        Assert.Equal("old", File.ReadAllText(pdf));

        Cli.Success("cells", "convert", book, "--to", "pdf", "--out", pdf, "--overwrite");
        Assert.Equal(["Fresh"], Pages().Select(Words));
    }

    [Fact]
    public void A_file_that_is_not_a_workbook_is_corrupt_and_no_pdf_is_written()
    {
        File.WriteAllText(book, "not a workbook");

        Cli.Failure("FILE_CORRUPT", 3, "cells", "convert", book, "--to", "pdf", "--out", pdf);

        Assert.False(File.Exists(pdf));
    }
}

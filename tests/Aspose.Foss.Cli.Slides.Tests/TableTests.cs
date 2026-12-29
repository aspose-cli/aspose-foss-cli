using System.Text.Json.Nodes;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class TableTests
{
    [Fact]
    [Covers("add row in shape")]
    public void Adding_a_row_appends_one_shaped_like_the_last_with_empty_cells()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"add": "row", "in": "slide/1/shape/2"}]}""");

        Assert.Equal("slide/1/shape/2/row/4", (string?)Slides.Op(result, 0)["at"]);
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([20f, 30f, 40f, 40f], table.Rows.AsIEnumerable.Select(row => row.MinimalHeight));
            Assert.Equal(Texts(3, 3).Append(["", "", ""]), TextsOf(table));
        }
    }

    [Fact]
    [Covers("add column in shape")]
    public void Adding_a_column_appends_one_shaped_like_the_last_with_empty_cells()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"add": "column", "in": "slide/1/shape/2"}]}""");

        Assert.Equal("slide/1/shape/2/column/4", (string?)Slides.Op(result, 0)["at"]);
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([100f, 120f, 80f, 80f], table.Columns.AsIEnumerable.Select(column => column.Width));
            Assert.Equal(Texts(3, 3).Select(row => row.Append("").ToArray()), TextsOf(table));
        }
    }

    [Fact]
    [Covers("delete row")]
    public void Deleting_a_row_removes_its_cells_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"delete": "slide/1/shape/2/row/2"}]}""");

        Assert.Equal("slide/1/shape/2/row/2", (string?)Slides.Op(result, 0)["at"]);
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([20f, 40f], table.Rows.AsIEnumerable.Select(row => row.MinimalHeight));
            Assert.Equal([["r1c1", "r1c2", "r1c3"], ["r3c1", "r3c2", "r3c3"]], TextsOf(table));
        }
    }

    [Fact]
    [Covers("delete column")]
    public void Deleting_a_column_removes_its_cells_and_keeps_the_others()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, """{"ops": [{"delete": "slide/1/shape/2/column/1"}]}""");

        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([120f, 80f], table.Columns.AsIEnumerable.Select(column => column.Width));
            Assert.Equal([["r1c2", "r1c3"], ["r2c2", "r2c3"], ["r3c2", "r3c3"]], TextsOf(table));
        }
    }

    [Fact]
    [Covers("do merge_cells")]
    public void Merging_cells_makes_one_cell_with_the_first_cell_s_text_and_the_spans_stated()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"do": "merge_cells", "args": {"from": "slide/1/shape/2/cell/2/2", "to": "slide/1/shape/2/cell/3/3"}}]}
            """);

        JsonObject merge = Slides.Op(result, 0);
        Assert.Equal("slide/1/shape/2/cell/2/2", (string?)merge["at"]);
        Assert.Equal((2, 2, "r2c2"), ((int)merge["now"]!["rowSpan"]!, (int)merge["now"]!["columnSpan"]!, (string?)merge["now"]!["text"]));
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            ICell cell = table.Rows[1][1];
            Assert.Equal((2, 2, "r2c2"), (cell.RowSpan, cell.ColSpan, cell.TextFrame!.Text));
        }

        // A merged cell is one object, at its first row and column.
        Assert.Equal(
            ["cell/1/1", "cell/1/2", "cell/1/3", "cell/2/1", "cell/2/2", "cell/3/1"],
            Slides.Addresses(Expect.Success(Slides.Run("slides", "read", output, "--at", "slide/1/shape/2", "--kind", "cell")))
                .Select(at => at["slide/1/shape/2/".Length..]));
    }

    [Fact]
    public void A_set_earlier_in_the_batch_on_a_cell_a_merge_covers_reports_at_without_now()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"set": "slide/1/shape/2/cell/1/2", "props": {"text": "Covered"}},
                     {"do": "merge_cells", "args": {"from": "slide/1/shape/2/cell/1/1", "to": "slide/1/shape/2/cell/1/2"}}]}
            """);

        JsonObject set = Slides.Op(result, 0);
        Assert.Equal("slide/1/shape/2/cell/1/2", (string?)set["at"]);
        Assert.False(set.ContainsKey("now"));
        Assert.Equal(2, (int)Slides.Now(result, 1)["columnSpan"]!);
    }

    [Theory]
    [InlineData("row/2")]
    [InlineData("row/3")]
    [InlineData("column/1")]
    [InlineData("column/2")]
    public void Deleting_a_row_or_column_a_merged_cell_crosses_is_unsupported_and_writes_nothing(string part)
    {
        using var workspace = new Workspace();
        string deck = MakeMerged(workspace.PathOf("deck.pptx"));

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"delete": "slide/1/shape/2/{{{part}}}"}]}""", "FEATURE_UNSUPPORTED", 6);
    }

    [Theory]
    [InlineData("row/1", 2, 3, new[] { "r2c1", "r2c2", "r2c3", "r3c1", "r3c2" })]
    [InlineData("column/3", 3, 2, new[] { "r1c1", "r2c1", "r2c2", "r3c1", "r3c2" })]
    public void Deleting_a_row_or_column_no_merged_cell_crosses_works(string part, int rows, int columns, string[] texts)
    {
        using var workspace = new Workspace();
        string deck = MakeMerged(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, $$$"""{"ops": [{"delete": "slide/1/shape/2/{{{part}}}"}]}""");

        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal((rows, columns), (table.Rows.Count, table.Columns.Count));
        }

        Assert.Equal(texts, Slides.Objects(Expect.Success(Slides.Run("slides", "read", output, "--at", "slide/1/shape/2", "--kind", "cell")))
            .Select(cell => (string?)cell["props"]!["text"]));
    }

    // Rows, columns and cells are numbered by position, and an add or a delete renumbers them: a change
    // followed by an add or delete that moves its object, or deletes its row or column, is refused,
    // naming the change.
    [Theory]
    [InlineData("""{"set": "slide/1/shape/2/row/2", "props": {"height": 50}}""", """{"delete": "slide/1/shape/2/row/1"}""")]
    [InlineData("""{"set": "slide/1/shape/2/column/2", "props": {"width": 50}}""", """{"delete": "slide/1/shape/2/column/1"}""")]
    [InlineData("""{"set": "slide/1/shape/2/cell/2/2", "props": {"text": "x"}}""", """{"delete": "slide/1/shape/2/row/1"}""")]
    [InlineData("""{"set": "slide/1/shape/2/cell/2/2", "props": {"text": "x"}}""", """{"delete": "slide/1/shape/2/column/2"}""")]
    public void A_change_before_a_delete_that_renumbers_it_is_refused_and_writes_nothing(string change, string delete)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{{{change}}}, {{{delete}}}]}""", "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    // A delete behind the changed object leaves its position as it was.
    [Theory]
    [InlineData("row/1", """{"set": "slide/1/shape/2/row/1", "props": {"height": 50}}""", "row/3", new[] { 30f })]
    [InlineData("row/1", """{"set": "slide/1/shape/2/row/1", "props": {"height": 50}}""", "column/3", new[] { 30f, 40f })]
    [InlineData("column/1", """{"set": "slide/1/shape/2/column/1", "props": {"width": 50}}""", "column/3", new[] { 120f })]
    public void A_change_whose_position_a_later_delete_leaves_alone_succeeds_and_is_reported_deleted_when_deleted_too(string deleted, string change, string behind, float[] left)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, $$$"""
            {"ops": [{{{change}}}, {"delete": "slide/1/shape/2/{{{behind}}}"}, {"delete": "slide/1/shape/2/{{{deleted}}}"}]}
            """);

        Assert.Equal($"slide/1/shape/2/{deleted}", (string?)Slides.Op(result, 0)["at"]);
        Assert.False(Slides.Op(result, 0).ContainsKey("now"));
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal(left, deleted.StartsWith("row", StringComparison.Ordinal)
                ? table.Rows.AsIEnumerable.Select(row => row.MinimalHeight)
                : table.Columns.AsIEnumerable.Select(column => column.Width));
        }
    }

    [Fact]
    public void Merging_cells_of_two_tables_is_refused_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("deck.pptx"), presentation =>
        {
            ISlide slide = Deck.AddSlide(presentation, "Two");
            slide.Shapes!.AddTable(10, 10, [50, 50], [20, 20]);
            slide.Shapes.AddTable(10, 100, [50, 50], [20, 20]);
        });
        int[] ids;
        using (Presentation original = Deck.Open(deck))
        {
            ids = [.. Deck.Shapes(original.Slides[0]).Select(shape => shape.UniqueId)];
        }

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"do": "merge_cells", "args": {"from": "slide/1/shape/{{{ids[0]}}}/cell/1/1", "to": "slide/1/shape/{{{ids[1]}}}/cell/2/2"}}]}
            """, "OPS_INVALID", 4);
    }

    // r1c1 covers columns 1 and 2 of row 1; r2c3 covers rows 2 and 3 of column 3.
    [Theory]
    [InlineData("cell/1/1", "cell/2/2")]
    [InlineData("cell/1/3", "cell/2/3")]
    public void Merging_a_rectangle_that_holds_or_touches_a_merged_cell_is_unsupported_and_writes_nothing(string from, string to)
    {
        using var workspace = new Workspace();
        string deck = MakeMerged(workspace.PathOf("deck.pptx"));

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"do": "merge_cells", "args": {"from": "slide/1/shape/2/{{{from}}}", "to": "slide/1/shape/2/{{{to}}}"}}]}
            """, "FEATURE_UNSUPPORTED", 6);
    }

    // Only overlap with a merged cell is refused; a merge sharing an edge with one saves consistently.
    [Fact]
    public void A_merge_sharing_an_edge_with_a_merged_cell_saves_both_spans()
    {
        using var workspace = new Workspace();
        string deck = MakeMerged(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, """
            {"ops": [{"do": "merge_cells", "args": {"from": "slide/1/shape/2/cell/2/1", "to": "slide/1/shape/2/cell/2/2"}}]}
            """);

        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([(1, 2), (1, 2), (2, 1)], new[] { table.Rows[0][0], table.Rows[1][0], table.Rows[1][2] }.Select(cell => (cell.RowSpan, cell.ColSpan)));
        }

        Assert.Equal(
            ["cell/1/1", "cell/1/3", "cell/2/1", "cell/2/3", "cell/3/1", "cell/3/2"],
            Slides.Addresses(Expect.Success(Slides.Run("slides", "read", output, "--at", "slide/1/shape/2", "--kind", "cell")))
                .Select(at => at["slide/1/shape/2/".Length..]));
    }

    [Fact]
    public void A_merge_clear_of_an_earlier_merge_works_and_the_spans_stay_consistent()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, """
            {"ops": [{"do": "merge_cells", "args": {"from": "slide/1/shape/2/cell/1/1", "to": "slide/1/shape/2/cell/1/2"}},
                     {"do": "merge_cells", "args": {"from": "slide/1/shape/2/cell/3/1", "to": "slide/1/shape/2/cell/3/2"}}]}
            """);

        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([(1, 2), (1, 2)], new[] { table.Rows[0][0], table.Rows[2][0] }.Select(cell => (cell.RowSpan, cell.ColSpan)));
            Assert.All(table.Rows[1].AsIEnumerable, cell => Assert.Equal((1, 1), (cell.RowSpan, cell.ColSpan)));
        }

        Assert.Equal(
            ["cell/1/1", "cell/1/3", "cell/2/1", "cell/2/2", "cell/2/3", "cell/3/1", "cell/3/3"],
            Slides.Addresses(Expect.Success(Slides.Run("slides", "read", output, "--at", "slide/1/shape/2", "--kind", "cell")))
                .Select(at => at["slide/1/shape/2/".Length..]));
    }

    [Fact]
    public void A_row_changed_after_the_delete_that_renumbers_it_is_the_row_at_that_position_then()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"delete": "slide/1/shape/2/row/1"}, {"set": "slide/1/shape/2/row/1", "props": {"height": 55}},
                     {"delete": "slide/1/shape/2/column/1"}, {"set": "slide/1/shape/2/column/1", "props": {"width": 66}}]}
            """);

        Assert.Equal((55.0, 66.0), ((double)Slides.Now(result, 1)["height"]!, (double)Slides.Now(result, 3)["width"]!));
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal([55f, 40f], table.Rows.AsIEnumerable.Select(row => row.MinimalHeight));
            Assert.Equal([66f, 80f], table.Columns.AsIEnumerable.Select(column => column.Width));
            Assert.Equal("r2c2", table.Rows[0][0].TextFrame!.Text);
        }
    }

    [Fact]
    public void A_row_added_after_a_change_to_another_row_keeps_that_change()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, """
            {"ops": [{"set": "slide/1/shape/2/cell/1/1", "props": {"text": "Head"}}, {"add": "row", "in": "slide/1/shape/2"}]}
            """);

        Assert.Equal("Head", (string?)Slides.Now(result, 0)["text"]);
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal(("Head", 4), (table.Rows[0][0].TextFrame!.Text, table.Rows.Count));
        }
    }

    // The merged grid's r2c3 reaches the last row and lies in the last column.
    [Theory]
    [InlineData("row")]
    [InlineData("column")]
    public void Appending_after_a_last_row_or_column_that_holds_a_merged_cell_is_unsupported_and_writes_nothing(string add)
    {
        using var workspace = new Workspace();
        string deck = MakeMerged(workspace.PathOf("deck.pptx"));

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"add": "{{{add}}}", "in": "slide/1/shape/2"}]}""", "FEATURE_UNSUPPORTED", 6);
    }

    // r1c1 covers columns 1 and 2 of the first row only: neither the last row nor the last column holds it.
    [Fact]
    public void Appending_clear_of_a_merged_cell_adds_empty_unmerged_cells()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"), table => table.MergeCells(table.Rows[0][0], table.Rows[0][1], false));
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, """{"ops": [{"add": "row", "in": "slide/1/shape/2"}, {"add": "column", "in": "slide/1/shape/2"}]}""");

        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            ICell[] added = [.. table.Rows[3].AsIEnumerable, .. table.Rows.AsIEnumerable.Take(3).Select(row => row[3])];
            Assert.All(added, cell => Assert.Equal(("", 1, 1, false), (cell.TextFrame!.Text, cell.RowSpan, cell.ColSpan, cell.IsMergedCell)));
            Assert.Equal((1, 2), (table.Rows[0][0].RowSpan, table.Rows[0][0].ColSpan));
        }
    }

    [Fact]
    public void PowerPoint_2d_merge_xml_omits_covered_cells_from_read_search_and_direct_access()
    {
        using var workspace = new Workspace();
        string deck = MakePowerPoint2x2Merge(workspace.PathOf("deck.pptx"));

        Assert.Equal(
            ["slide/1/shape/2/cell/1/1"],
            Slides.Addresses(Expect.Success(Slides.Run("slides", "read", deck, "--at", "slide/1/shape/2", "--kind", "cell"))));
        JsonObject anchor = Slides.Props(deck, "slide/1/shape/2/cell/1/1");
        Assert.Equal((2, 2, "anchor"), ((int)anchor["rowSpan"]!, (int)anchor["columnSpan"]!, (string?)anchor["text"]));

        Assert.Empty(Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "covered"))["hits"]!.AsArray());
        Assert.Single(Expect.Success(Slides.Run("slides", "search", deck, "--pattern", "anchor"))["hits"]!.AsArray());

        foreach (string covered in new[] { "slide/1/shape/2/cell/1/2", "slide/1/shape/2/cell/2/1" })
        {
            Expect.Failure(Slides.Run("slides", "read", deck, "--at", covered), "ADDRESS_NOT_FOUND", 4);
            Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"set": "{{{covered}}}", "props": {"text": "Ghost"}}]}""", "ADDRESS_NOT_FOUND", 4);
        }
    }

    [Theory]
    [InlineData("row/1")]
    [InlineData("column/1")]
    public void Deleting_the_sole_row_or_column_is_unsupported_and_writes_nothing(string part)
    {
        using var workspace = new Workspace();
        string deck = MakeSingleCellTable(workspace.PathOf("deck.pptx"));

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"delete": "slide/1/shape/2/{{{part}}}"}]}""", "FEATURE_UNSUPPORTED", 6);
    }

    [Theory]
    [InlineData("row")]
    [InlineData("column")]
    public void Adding_a_row_or_column_to_a_degenerate_empty_table_is_unsupported_and_writes_nothing(string add)
    {
        using var workspace = new Workspace();
        string deck = MakeDegenerateTable(workspace.PathOf("deck.pptx"), removeRows: add == "row");

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"add": "{{{add}}}", "in": "slide/1/shape/2"}]}""", "FEATURE_UNSUPPORTED", 6);
    }

    [Theory]
    [InlineData("row", 3, 2)]
    [InlineData("column", 2, 3)]
    public void Adding_a_row_or_column_when_a_last_cell_has_no_text_body_succeeds_and_reopens(string add, int rows, int columns)
    {
        using var workspace = new Workspace();
        string deck = Make2x2WithoutLastCellTextBody(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{"add": "{{{add}}}", "in": "slide/1/shape/2"}]}""");

        Assert.Equal($"slide/1/shape/2/{add}/3", (string?)Slides.Op(result, 0)["at"]);
        ITable table = Reopen(output, out Presentation saved);
        using (saved)
        {
            Assert.Equal((rows, columns), (table.Rows.Count, table.Columns.Count));
        }

        Assert.NotEmpty(Slides.ReadAll(output));
    }

    [Theory]
    [InlineData("row/1", "height", "0")]
    [InlineData("row/1", "height", "-10")]
    [InlineData("column/1", "width", "0")]
    [InlineData("column/1", "width", "-5")]
    public void Non_positive_row_height_or_column_width_is_refused_and_writes_nothing(string part, string property, string value)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("deck.pptx"));

        Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""{"ops": [{"set": "slide/1/shape/2/{{{part}}}", "props": {"{{{property}}}": {{{value}}}}}]}""", "OPS_INVALID", 4);
    }

    /// <summary>One slide with a 2 by 2 table carrying ECMA-376 PowerPoint merge attributes on all four cells.</summary>
    private static string MakePowerPoint2x2Merge(string path)
    {
        Deck.Build(path, presentation =>
        {
            ITable table = Deck.AddSlide(presentation, "Only").Shapes!.AddTable(10, 10, [100, 100], [30, 30]);
            table.Rows[0][0].TextFrame!.Text = "anchor";
            table.Rows[0][1].TextFrame!.Text = "covered r1c2";
            table.Rows[1][0].TextFrame!.Text = "covered r2c1";
            table.Rows[1][1].TextFrame!.Text = "covered r2c2";
        });
        Deck.ChangePart(path, "ppt/slides/slide1.xml", part =>
        {
            XElement[] rows = [.. part.Descendants(Deck.A + "tbl").Single().Elements(Deck.A + "tr")];
            XElement[] row0 = [.. rows[0].Elements(Deck.A + "tc")];
            XElement[] row1 = [.. rows[1].Elements(Deck.A + "tc")];
            row0[0].SetAttributeValue("gridSpan", "2");
            row0[0].SetAttributeValue("rowSpan", "2");
            row0[1].SetAttributeValue("rowSpan", "2");
            row0[1].SetAttributeValue("hMerge", "1");
            row1[0].SetAttributeValue("gridSpan", "2");
            row1[0].SetAttributeValue("vMerge", "1");
            row1[1].SetAttributeValue("hMerge", "1");
            row1[1].SetAttributeValue("vMerge", "1");
        });
        return path;
    }

    private static string MakeSingleCellTable(string path) => Deck.Build(path, presentation =>
    {
        ITable table = Deck.AddSlide(presentation, "Only").Shapes!.AddTable(10, 10, [100], [30]);
        table.Rows[0][0].TextFrame!.Text = "only";
    });

    private static string MakeDegenerateTable(string path, bool removeRows)
    {
        MakeSingleCellTable(path);
        Deck.ChangePart(path, "ppt/slides/slide1.xml", part =>
        {
            XElement tbl = part.Descendants(Deck.A + "tbl").Single();
            if (removeRows)
            {
                tbl.Elements(Deck.A + "tr").Remove();
            }
            else
            {
                tbl.Element(Deck.A + "tblGrid")!.Elements(Deck.A + "gridCol").Remove();
                tbl.Descendants(Deck.A + "tc").Remove();
            }
        });
        return path;
    }

    private static string Make2x2WithoutLastCellTextBody(string path)
    {
        Deck.Build(path, presentation =>
        {
            ITable table = Deck.AddSlide(presentation, "Only").Shapes!.AddTable(10, 10, [100, 100], [30, 30]);
            table.Rows[0][0].TextFrame!.Text = "r1c1";
            table.Rows[0][1].TextFrame!.Text = "r1c2";
            table.Rows[1][0].TextFrame!.Text = "r2c1";
            table.Rows[1][1].TextFrame!.Text = "r2c2";
        });
        Deck.ChangePart(path, "ppt/slides/slide1.xml", part =>
        {
            XElement lastCell = part.Descendants(Deck.A + "tbl").Single().Elements(Deck.A + "tr").Last().Elements(Deck.A + "tc").Last();
            lastCell.Element(Deck.A + "txBody")!.Remove();
        });
        return path;
    }

    /// <summary>One slide with one table, 3 by 3, columns 100, 120 and 80 wide, rows 20, 30 and 40 high, each cell "r&lt;row&gt;c&lt;column&gt;".</summary>
    private static string MakeGrid(string path, Action<ITable>? change = null) => Deck.Build(path, presentation =>
    {
        ITable table = Deck.AddSlide(presentation, "Only").Shapes!.AddTable(10, 10, [100, 120, 80], [20, 30, 40]);
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                table.Rows[row][column].TextFrame!.Text = $"r{row + 1}c{column + 1}";
            }
        }

        change?.Invoke(table);
    });

    /// <summary>The grid with r1c1 merged across columns 1 and 2, and r2c3 down rows 2 and 3.</summary>
    private static string MakeMerged(string path) => MakeGrid(path, table =>
    {
        table.MergeCells(table.Rows[0][0], table.Rows[0][1], false);
        table.MergeCells(table.Rows[1][2], table.Rows[2][2], false);
    });

    private static string[][] Texts(int rows, int columns) =>
        [.. Enumerable.Range(1, rows).Select(row => Enumerable.Range(1, columns).Select(column => $"r{row}c{column}").ToArray())];

    private static string[][] TextsOf(ITable table) =>
        [.. table.Rows.AsIEnumerable.Select(row => row.AsIEnumerable.Select(cell => cell.TextFrame!.Text).ToArray())];

    private static ITable Reopen(string path, out Presentation saved)
    {
        saved = Deck.Open(path);
        return (ITable)Assert.Single(Deck.Shapes(saved.Slides[0]));
    }
}

using System.Globalization;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;
using Aspose.Slides.Foss.Drawing;

namespace Aspose.Foss.Cli.Slides.Tests;

public class TableReuseAcceptanceTests(ITestOutputHelper output)
{
    private const int LargeRows = 40;
    private const int LargeColumns = 16;

    [Fact]
    public void Reading_a_40x16_table_with_pagination_returns_all_640_cells_in_document_order_with_formatting()
    {
        using var workspace = new Workspace();
        (int Row, int Column, Color Fill, string FillHex, Color Border, string BorderHex, float BorderWidth)[] formatted =
        [
            (1, 1, Color.FromArgb(255, 0x11, 0x22, 0x33), "#112233", Color.FromArgb(255, 0xAA, 0x00, 0x00), "#AA0000", 1.5f),
            (15, 8, Color.FromArgb(255, 0x22, 0x44, 0x66), "#224466", Color.FromArgb(255, 0x00, 0x88, 0x44), "#008844", 2.0f),
            (32, 5, Color.FromArgb(255, 0x33, 0x66, 0x99), "#336699", Color.FromArgb(255, 0x44, 0x55, 0x66), "#445566", 2.5f),
            (40, 16, Color.FromArgb(255, 0xEE, 0xCC, 0x00), "#EECC00", Color.FromArgb(255, 0x12, 0x34, 0x56), "#123456", 3.0f),
        ];
        string deck = MakeLargeGrid(workspace.PathOf("large.pptx"), table =>
        {
            foreach ((int row, int column, Color fill, _, Color border, _, float borderWidth) in formatted)
            {
                ICell cell = table.Rows[row - 1][column - 1];
                cell.CellFormat.FillFormat.FillType = FillType.Solid;
                cell.CellFormat.FillFormat.SolidFillColor.Color = fill;
                cell.CellFormat.BorderTop.FillFormat.FillType = FillType.Solid;
                cell.CellFormat.BorderTop.FillFormat.SolidFillColor.Color = border;
                cell.CellFormat.BorderTop.Width = borderWidth;
            }
        });
        string tableAt = Deck.At(deck, 0, "Grid");

        long allocatedBefore = GC.GetTotalAllocatedBytes(true);
        List<JsonObject> pages = ReadPaginated(deck, tableAt, "cell", 500);
        long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        output.WriteLine($"40x16 read (--kind cell --limit 500, 2 pages): {allocated:N0} bytes");

        Assert.Equal(2, pages.Count);
        Assert.Equal(500, Slides.Objects(pages[0]).Length);
        Assert.Equal($"{tableAt}/cell/32/5", (string?)pages[0]["next"]);
        Assert.Equal(140, Slides.Objects(pages[1]).Length);
        Assert.False(pages[1].ContainsKey("next"));

        JsonObject[] cells = [.. pages.SelectMany(Slides.Objects)];
        Assert.Equal(LargeRows * LargeColumns, cells.Length);
        Assert.Equal(cells.Length, cells.Select(item => (string)item["at"]!).Distinct(StringComparer.Ordinal).Count());

        Dictionary<(int Row, int Column), (string FillHex, string BorderHex, double BorderWidth)> expectedFormat =
            formatted.ToDictionary(item => (item.Row, item.Column), item => (item.FillHex, item.BorderHex, (double)item.BorderWidth));

        int index = 0;
        for (int row = 1; row <= LargeRows; row++)
        {
            for (int column = 1; column <= LargeColumns; column++)
            {
                JsonObject item = cells[index++];
                Assert.Equal($"{tableAt}/cell/{row}/{column}", (string?)item["at"]);
                Assert.Equal("cell", (string?)item["kind"]);
                JsonObject props = item["props"]!.AsObject();
                Assert.Equal(CellText(row, column), (string?)props["text"]);
                Assert.Equal(1, (int)props["rowSpan"]!);
                Assert.Equal(1, (int)props["columnSpan"]!);

                if (expectedFormat.TryGetValue((row, column), out (string FillHex, string BorderHex, double BorderWidth) format))
                {
                    Assert.Equal(format.FillHex, (string?)props["fill.color"]);
                    Assert.Equal(format.BorderHex, (string?)props["border.top.color"]);
                    Assert.Equal(format.BorderWidth, (double)props["border.top.width"]!, 4);
                }
            }
        }

        JsonObject[] rows = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--at", tableAt, "--kind", "row", "--limit", "500")));
        Assert.Equal(LargeRows, rows.Length);
        for (int row = 1; row <= LargeRows; row++)
        {
            Assert.Equal($"{tableAt}/row/{row}", (string?)rows[row - 1]["at"]);
            Assert.Equal(RowHeight(row), (double)rows[row - 1]["props"]!["height"]!, 4);
        }

        JsonObject[] columns = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--at", tableAt, "--kind", "column", "--limit", "500")));
        Assert.Equal(LargeColumns, columns.Length);
        for (int column = 1; column <= LargeColumns; column++)
        {
            Assert.Equal($"{tableAt}/column/{column}", (string?)columns[column - 1]["at"]);
            Assert.Equal(ColumnWidth(column), (double)columns[column - 1]["props"]!["width"]!, 4);
        }
    }

    [Fact]
    public void Searching_a_40x16_table_across_limit_boundaries_finds_all_matching_cells_without_skip_or_duplication()
    {
        using var workspace = new Workspace();
        (int Row, int Column)[] targets =
        [
            (1, 1), (1, 16), (4, 7), (8, 2), (12, 15),
            (16, 4), (20, 8), (24, 12), (28, 1), (31, 16),
            (32, 4), (32, 5), (35, 9), (38, 14), (40, 16),
        ];
        string deck = MakeLargeGrid(workspace.PathOf("large-search.pptx"), table =>
        {
            foreach ((int row, int column) in targets)
            {
                table.Rows[row - 1][column - 1].TextFrame!.Text = $"prefix-MATCH-{row:D2}x{column:D2}";
            }
        });
        string tableAt = Deck.At(deck, 0, "Grid");

        long allocatedBefore = GC.GetTotalAllocatedBytes(true);
        List<(string At, string Row, string Text, int Offset)> hits = [];
        int windows = 0;
        string? from = null;
        while (true)
        {
            string[] args = from is null
                ? ["slides", "search", deck, "--at", tableAt, "--pattern", "MATCH-", "--limit", "5"]
                : ["slides", "search", deck, "--at", tableAt, "--pattern", "MATCH-", "--limit", "5", "--from", from];
            JsonObject page = Expect.Success(Slides.Run(args));
            windows++;
            foreach (JsonNode? hit in page["hits"]!.AsArray())
            {
                JsonObject obj = hit!.AsObject();
                hits.Add(((string)obj["at"]!, (string)obj["row"]!, (string)obj["text"]!, (int)obj["offset"]!));
            }

            if (page["next"] is not JsonNode next)
            {
                break;
            }

            from = (string)next!;
        }

        long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        output.WriteLine($"40x16 search (--limit 5, {windows} windows): {allocated:N0} bytes");

        Assert.True(windows >= 3, $"Expected at least 3 search windows, got {windows}");
        Assert.Equal(
            targets.Select(t => ($"{tableAt}/cell/{t.Row}/{t.Column}", "text", "MATCH-", 7)),
            hits);

        JsonObject regexResult = Expect.Success(Slides.Run("slides", "search", deck, "--at", tableAt, "--pattern", "MATCH-(01|20|40)x", "--regex"));
        Assert.False(regexResult.ContainsKey("next"));
        Assert.Equal(
            [
                ($"{tableAt}/cell/1/1", "text", "MATCH-01x", 7),
                ($"{tableAt}/cell/1/16", "text", "MATCH-01x", 7),
                ($"{tableAt}/cell/20/8", "text", "MATCH-20x", 7),
                ($"{tableAt}/cell/40/16", "text", "MATCH-40x", 7),
            ],
            regexResult["hits"]!.AsArray().Select(hit => ((string)hit!["at"]!, (string)hit["row"]!, (string)hit["text"]!, (int)hit["offset"]!)));
    }

    [Fact]
    public void Bulk_editing_all_640_cells_plus_paragraph_and_run_edits_matches_readback_and_reopen_cell_for_cell()
    {
        using var workspace = new Workspace();
        string deck = MakeLargeGrid(workspace.PathOf("large-edit.pptx"));
        string outPath = workspace.PathOf("large-edited.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        HashSet<(int Row, int Column)> multilineTargets = [(1, 1), (20, 8), (32, 5), (40, 16)];
        var opsArray = new JsonArray();

        for (int row = 1; row <= LargeRows; row++)
        {
            for (int column = 1; column <= LargeColumns; column++)
            {
                string updatedText = multilineTargets.Contains((row, column))
                    ? $"edited-r{row:D2}c{column:D2}\nsecond-line"
                    : $"edited-r{row:D2}c{column:D2}";
                var props = new JsonObject { ["text"] = updatedText };
                if ((row + column) % 5 == 0)
                {
                    props["fill.color"] = FillHexFor(row, column);
                    props["border.top.color"] = "#AA3300";
                    props["border.top.width"] = 1.5;
                }

                opsArray.Add(new JsonObject
                {
                    ["set"] = $"{tableAt}/cell/{row}/{column}",
                    ["props"] = props,
                });
            }
        }

        // Row and column edits in the same batch.
        opsArray.Add(new JsonObject { ["set"] = $"{tableAt}/row/1", ["props"] = new JsonObject { ["height"] = 28 } });
        opsArray.Add(new JsonObject { ["set"] = $"{tableAt}/row/{LargeRows}", ["props"] = new JsonObject { ["height"] = 36 } });
        opsArray.Add(new JsonObject { ["set"] = $"{tableAt}/column/1", ["props"] = new JsonObject { ["width"] = 52 } });
        opsArray.Add(new JsonObject { ["set"] = $"{tableAt}/column/{LargeColumns}", ["props"] = new JsonObject { ["width"] = 64 } });

        // Paragraph and run edits on selected cells after whole-text replacement.
        (int Row, int Column)[] orderedMultiline = [.. multilineTargets.OrderBy(t => t.Row).ThenBy(t => t.Column)];
        foreach ((int row, int column) in orderedMultiline)
        {
            opsArray.Add(new JsonObject
            {
                ["set"] = $"{tableAt}/cell/{row}/{column}/paragraph/2",
                ["props"] = new JsonObject { ["alignment"] = "Right" },
            });
            opsArray.Add(new JsonObject
            {
                ["set"] = $"{tableAt}/cell/{row}/{column}/paragraph/2/run/1",
                ["props"] = new JsonObject { ["fontBold"] = true, ["fill.color"] = "#0000FF" },
            });
        }

        string opsFile = workspace.Write("bulk-ops.json", new JsonObject { ["ops"] = opsArray }.ToJsonString());

        long allocatedBefore = GC.GetTotalAllocatedBytes(true);
        JsonObject result = Expect.Success(Slides.Run("slides", "edit", deck, "--ops", opsFile, "--out", outPath));
        long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        output.WriteLine($"40x16 bulk edit ({opsArray.Count} ops): {allocated:N0} bytes");

        JsonArray readback = result["ops"]!.AsArray();
        Assert.Equal(opsArray.Count, readback.Count);

        int opIndex = 0;
        for (int row = 1; row <= LargeRows; row++)
        {
            for (int column = 1; column <= LargeColumns; column++)
            {
                string expectedAt = $"{tableAt}/cell/{row}/{column}";
                string expectedText = multilineTargets.Contains((row, column))
                    ? $"edited-r{row:D2}c{column:D2}\nsecond-line"
                    : $"edited-r{row:D2}c{column:D2}";

                JsonObject op = readback[opIndex++]!.AsObject();
                Assert.Equal(expectedAt, (string?)op["at"]);
                JsonObject now = op["now"]!.AsObject();
                Assert.Equal(expectedText, (string?)now["text"]);

                if ((row + column) % 5 == 0)
                {
                    Assert.Equal(FillHexFor(row, column), (string?)now["fill.color"]);
                    Assert.Equal("#AA3300", (string?)now["border.top.color"]);
                    Assert.Equal(1.5, (double)now["border.top.width"]!, 4);
                }
            }
        }

        Assert.Equal(($"{tableAt}/row/1", 28.0), ((string?)readback[opIndex]!["at"], (double)readback[opIndex]!["now"]!["height"]!));
        opIndex++;
        Assert.Equal(($"{tableAt}/row/{LargeRows}", 36.0), ((string?)readback[opIndex]!["at"], (double)readback[opIndex]!["now"]!["height"]!));
        opIndex++;
        Assert.Equal(($"{tableAt}/column/1", 52.0), ((string?)readback[opIndex]!["at"], (double)readback[opIndex]!["now"]!["width"]!));
        opIndex++;
        Assert.Equal(($"{tableAt}/column/{LargeColumns}", 64.0), ((string?)readback[opIndex]!["at"], (double)readback[opIndex]!["now"]!["width"]!));
        opIndex++;

        foreach ((int row, int column) in orderedMultiline)
        {
            JsonObject paraOp = readback[opIndex++]!.AsObject();
            Assert.Equal($"{tableAt}/cell/{row}/{column}/paragraph/2", (string?)paraOp["at"]);
            Assert.Equal("Right", (string?)paraOp["now"]!["alignment"]);

            JsonObject runOp = readback[opIndex++]!.AsObject();
            Assert.Equal($"{tableAt}/cell/{row}/{column}/paragraph/2/run/1", (string?)runOp["at"]);
            Assert.True((bool)runOp["now"]!["fontBold"]!);
            Assert.Equal("#0000FF", (string?)runOp["now"]!["fill.color"]);
        }

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            Assert.Equal((LargeRows, LargeColumns), (table.Rows.Count, table.Columns.Count));
            Assert.Equal(28f, table.Rows[0].MinimalHeight);
            Assert.Equal(36f, table.Rows[LargeRows - 1].MinimalHeight);
            Assert.Equal(52f, table.Columns[0].Width);
            Assert.Equal(64f, table.Columns[LargeColumns - 1].Width);

            for (int row = 1; row <= LargeRows; row++)
            {
                for (int column = 1; column <= LargeColumns; column++)
                {
                    ICell cell = table.Rows[row - 1][column - 1];
                    string expectedText = multilineTargets.Contains((row, column))
                        ? $"edited-r{row:D2}c{column:D2}\nsecond-line"
                        : $"edited-r{row:D2}c{column:D2}";
                    Assert.Equal(expectedText, cell.TextFrame!.Text);

                    if ((row + column) % 5 == 0)
                    {
                        Assert.Equal(FillType.Solid, cell.CellFormat.FillFormat.FillType);
                        Assert.Equal(FillHexFor(row, column), ToHex(cell.CellFormat.FillFormat.SolidFillColor.Color));
                        Assert.Equal(FillType.Solid, cell.CellFormat.BorderTop.FillFormat.FillType);
                        Assert.Equal("#AA3300", ToHex(cell.CellFormat.BorderTop.FillFormat.SolidFillColor.Color));
                        Assert.Equal(1.5, cell.CellFormat.BorderTop.Width, 4);
                    }

                    if (multilineTargets.Contains((row, column)))
                    {
                        IParagraph second = cell.TextFrame.Paragraphs[1];
                        Assert.Equal("second-line", second.Text);
                        Assert.Equal(TextAlignment.Right, second.ParagraphFormat.Alignment);
                        IBasePortionFormat runFormat = second.Portions[0].PortionFormat!;
                        Assert.Equal(NullableBool.True, runFormat.FontBold);
                        Assert.Equal(FillType.Solid, runFormat.FillFormat!.FillType);
                        Assert.Equal("#0000FF", ToHex(runFormat.FillFormat.SolidFillColor.Color));
                    }
                }
            }
        }
    }

    [Fact]
    public void Editing_anchor_and_covered_cells_before_merge_reports_anchor_now_and_covered_deleted()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 4, 4);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "MergedAnchor", "fill.color": "#112233"}},
                {"set": "{{{tableAt}}}/cell/1/2", "props": {"text": "CoveredRight", "fill.color": "#445566"}},
                {"set": "{{{tableAt}}}/cell/2/2", "props": {"text": "CoveredDiag", "fill.color": "#778899"}},
                {"do": "merge_cells", "args": {"from": "{{{tableAt}}}/cell/1/1", "to": "{{{tableAt}}}/cell/2/2"}}
            ]}
            """);

        JsonObject anchorOp = Slides.Op(result, 0);
        Assert.Equal($"{tableAt}/cell/1/1", (string?)anchorOp["at"]);
        JsonObject anchorNow = anchorOp["now"]!.AsObject();
        Assert.Equal(("MergedAnchor", "#112233", 2, 2), ((string?)anchorNow["text"], (string?)anchorNow["fill.color"], (int)anchorNow["rowSpan"]!, (int)anchorNow["columnSpan"]!));

        JsonObject coveredRight = Slides.Op(result, 1);
        Assert.Equal($"{tableAt}/cell/1/2", (string?)coveredRight["at"]);
        Assert.False(coveredRight.ContainsKey("now"));

        JsonObject coveredDiag = Slides.Op(result, 2);
        Assert.Equal($"{tableAt}/cell/2/2", (string?)coveredDiag["at"]);
        Assert.False(coveredDiag.ContainsKey("now"));

        JsonObject mergeOp = Slides.Op(result, 3);
        Assert.Equal($"{tableAt}/cell/1/1", (string?)mergeOp["at"]);
        JsonObject mergeNow = mergeOp["now"]!.AsObject();
        Assert.Equal(("MergedAnchor", "#112233", 2, 2), ((string?)mergeNow["text"], (string?)mergeNow["fill.color"], (int)mergeNow["rowSpan"]!, (int)mergeNow["columnSpan"]!));

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            ICell anchor = table.Rows[0][0];
            Assert.Equal((2, 2, "MergedAnchor"), (anchor.RowSpan, anchor.ColSpan, anchor.TextFrame!.Text));
            Assert.Equal(FillType.Solid, anchor.CellFormat.FillFormat.FillType);
            Assert.Equal("#112233", ToHex(anchor.CellFormat.FillFormat.SolidFillColor.Color));
        }

        string[] remaining = [.. Slides.Addresses(Expect.Success(Slides.Run("slides", "read", outPath, "--at", tableAt, "--kind", "cell")))
            .Select(at => at[(tableAt.Length + 1)..])];
        Assert.Contains("cell/1/1", remaining);
        Assert.DoesNotContain("cell/1/2", remaining);
        Assert.DoesNotContain("cell/2/1", remaining);
        Assert.DoesNotContain("cell/2/2", remaining);
        Assert.Equal(13, remaining.Length);
    }

    [Fact]
    public void Editing_cells_rows_and_columns_then_deleting_behind_them_keeps_addresses_and_changes()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 4, 4);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/2", "props": {"text": "KeepCell", "fill.color": "#224466"}},
                {"set": "{{{tableAt}}}/row/2", "props": {"height": 48}},
                {"set": "{{{tableAt}}}/column/2", "props": {"width": 135}},
                {"delete": "{{{tableAt}}}/row/4"},
                {"delete": "{{{tableAt}}}/column/4"}
            ]}
            """);

        Assert.Equal($"{tableAt}/cell/1/2", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal(("KeepCell", "#224466"), ((string?)Slides.Now(result, 0)["text"], (string?)Slides.Now(result, 0)["fill.color"]));
        Assert.Equal($"{tableAt}/row/2", (string?)Slides.Op(result, 1)["at"]);
        Assert.Equal(48.0, (double)Slides.Now(result, 1)["height"]!, 4);
        Assert.Equal($"{tableAt}/column/2", (string?)Slides.Op(result, 2)["at"]);
        Assert.Equal(135.0, (double)Slides.Now(result, 2)["width"]!, 4);
        Assert.False(Slides.Op(result, 3).ContainsKey("now"));
        Assert.False(Slides.Op(result, 4).ContainsKey("now"));

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            Assert.Equal((3, 3), (table.Rows.Count, table.Columns.Count));
            ICell kept = table.Rows[0][1];
            Assert.Equal("KeepCell", kept.TextFrame!.Text);
            Assert.Equal(FillType.Solid, kept.CellFormat.FillFormat.FillType);
            Assert.Equal("#224466", ToHex(kept.CellFormat.FillFormat.SolidFillColor.Color));
            Assert.Equal(48f, table.Rows[1].MinimalHeight);
            Assert.Equal(135f, table.Columns[1].Width);
            Assert.Equal("r3c3", table.Rows[2][2].TextFrame!.Text);
        }
    }

    [Theory]
    [InlineData("cell/3/3", """{"text": "Stale"}""", "row/2")]
    [InlineData("cell/3/3", """{"text": "Stale"}""", "column/2")]
    [InlineData("cell/3/3", """{"text": "Stale"}""", "row/3")]
    [InlineData("cell/3/3", """{"text": "Stale"}""", "column/3")]
    [InlineData("row/3", """{"height": 55}""", "row/2")]
    [InlineData("column/3", """{"width": 140}""", "column/2")]
    [InlineData("cell/3/3/paragraph/1/run/1", """{"fontBold": true}""", "row/2")]
    [InlineData("cell/3/3/paragraph/1/run/1", """{"fontBold": true}""", "column/3")]
    public void Editing_then_deleting_a_row_or_column_ahead_or_at_the_cell_is_refused_with_stale_index_and_leaves_target_untouched(
        string editedPart, string editedProps, string deletedPart)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 4, 4);
        string tableAt = Deck.At(deck, 0, "Grid");
        string ops = $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "SafeBefore"}},
                {"set": "{{{tableAt}}}/{{{editedPart}}}", "props": {{{editedProps}}}},
                {"delete": "{{{tableAt}}}/{{{deletedPart}}}"}
            ]}
            """;

        string freshOut = workspace.PathOf("fresh.pptx");
        JsonObject freshError = Slides.Refused(deck, freshOut, ops, "OPS_INVALID", 4);
        Assert.Equal(1, (int)freshError["details"]!["index"]!);

        // Also verify an existing target passed with --overwrite is left byte-for-byte untouched.
        byte[] originalBytes = File.ReadAllBytes(deck);
        JsonObject overwriteError = Expect.Failure(
            Slides.Run("slides", "edit", deck, "--ops", ops, "--out", deck, "--overwrite"),
            "OPS_INVALID",
            4);
        Assert.Equal(1, (int)overwriteError["details"]!["index"]!);
        Assert.Equal(originalBytes, File.ReadAllBytes(deck));
    }

    [Fact]
    public void Appending_row_and_column_after_editing_existing_cells_then_editing_added_items_in_same_batch_persists_all()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 3, 3);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "Existing11", "fill.color": "#112233"}},
                {"set": "{{{tableAt}}}/cell/3/3", "props": {"text": "Existing33"}},
                {"add": "row", "in": "{{{tableAt}}}"},
                {"add": "column", "in": "{{{tableAt}}}"},
                {"set": "{{{tableAt}}}/row/4", "props": {"height": 55}},
                {"set": "{{{tableAt}}}/column/4", "props": {"width": 145}},
                {"set": "{{{tableAt}}}/cell/4/1", "props": {"text": "NewRowCell", "fill.color": "#CC0000"}},
                {"set": "{{{tableAt}}}/cell/1/4", "props": {"text": "NewColCell"}},
                {"set": "{{{tableAt}}}/cell/4/4", "props": {"text": "CornerCell", "border.bottom.color": "#008800", "border.bottom.width": 2}}
            ]}
            """);

        Assert.Equal(
            [
                $"{tableAt}/cell/1/1",
                $"{tableAt}/cell/3/3",
                $"{tableAt}/row/4",
                $"{tableAt}/column/4",
                $"{tableAt}/row/4",
                $"{tableAt}/column/4",
                $"{tableAt}/cell/4/1",
                $"{tableAt}/cell/1/4",
                $"{tableAt}/cell/4/4",
            ],
            Slides.Ats(result));
        Assert.Equal(("Existing11", "#112233"), ((string?)Slides.Now(result, 0)["text"], (string?)Slides.Now(result, 0)["fill.color"]));
        Assert.Equal("Existing33", (string?)Slides.Now(result, 1)["text"]);
        Assert.Equal(55.0, (double)Slides.Now(result, 4)["height"]!, 4);
        Assert.Equal(145.0, (double)Slides.Now(result, 5)["width"]!, 4);
        Assert.Equal(("NewRowCell", "#CC0000"), ((string?)Slides.Now(result, 6)["text"], (string?)Slides.Now(result, 6)["fill.color"]));
        Assert.Equal("NewColCell", (string?)Slides.Now(result, 7)["text"]);
        Assert.Equal(("CornerCell", "#008800", 2.0), ((string?)Slides.Now(result, 8)["text"], (string?)Slides.Now(result, 8)["border.bottom.color"], (double)Slides.Now(result, 8)["border.bottom.width"]!));

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            Assert.Equal((4, 4), (table.Rows.Count, table.Columns.Count));
            Assert.Equal([20f, 30f, 40f, 55f], table.Rows.AsIEnumerable.Select(row => row.MinimalHeight));
            Assert.Equal([100f, 120f, 80f, 145f], table.Columns.AsIEnumerable.Select(column => column.Width));
            Assert.Equal("Existing11", table.Rows[0][0].TextFrame!.Text);
            Assert.Equal("#112233", ToHex(table.Rows[0][0].CellFormat.FillFormat.SolidFillColor.Color));
            Assert.Equal("Existing33", table.Rows[2][2].TextFrame!.Text);
            Assert.Equal("NewRowCell", table.Rows[3][0].TextFrame!.Text);
            Assert.Equal("#CC0000", ToHex(table.Rows[3][0].CellFormat.FillFormat.SolidFillColor.Color));
            Assert.Equal("NewColCell", table.Rows[0][3].TextFrame!.Text);
            Assert.Equal("CornerCell", table.Rows[3][3].TextFrame!.Text);
            Assert.Equal(FillType.Solid, table.Rows[3][3].CellFormat.BorderBottom.FillFormat.FillType);
            Assert.Equal("#008800", ToHex(table.Rows[3][3].CellFormat.BorderBottom.FillFormat.SolidFillColor.Color));
            Assert.Equal(2.0, table.Rows[3][3].CellFormat.BorderBottom.Width, 4);
        }
    }

    [Theory]
    [InlineData("/paragraph/1", """{"alignment": "Right"}""")]
    [InlineData("/paragraph/1/run/1", """{"fontBold": true}""")]
    public void Whole_text_replacement_after_cell_paragraph_or_run_edit_is_refused_naming_stale_op(string childSuffix, string childProps)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 3, 3);
        string tableAt = Deck.At(deck, 0, "Grid");
        string ops = $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "Unrelated"}},
                {"set": "{{{tableAt}}}/cell/2/2{{{childSuffix}}}", "props": {{{childProps}}}},
                {"set": "{{{tableAt}}}/cell/2/2", "props": {"text": "Replaced\nLine"}}
            ]}
            """;

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), ops, "OPS_INVALID", 4);
        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Editing_cell_paragraph_and_run_after_whole_text_replacement_succeeds()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 3, 3);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/2/2", "props": {"text": "First line\nSecond line"}},
                {"set": "{{{tableAt}}}/cell/2/2/paragraph/2", "props": {"alignment": "Center"}},
                {"set": "{{{tableAt}}}/cell/2/2/paragraph/2/run/1", "props": {"fontBold": true, "fill.color": "#0055AA"}}
            ]}
            """);

        Assert.Equal("First line\nSecond line", (string?)Slides.Now(result, 0)["text"]);
        Assert.Equal("Center", (string?)Slides.Now(result, 1)["alignment"]);
        Assert.True((bool)Slides.Now(result, 2)["fontBold"]!);
        Assert.Equal("#0055AA", (string?)Slides.Now(result, 2)["fill.color"]);

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            IParagraph[] paragraphs = [.. table.Rows[1][1].TextFrame!.Paragraphs.AsIEnumerable];
            Assert.Equal(["First line", "Second line"], paragraphs.Select(p => p.Text));
            Assert.Equal(TextAlignment.Center, paragraphs[1].ParagraphFormat.Alignment);
            IBasePortionFormat runFormat = paragraphs[1].Portions[0].PortionFormat!;
            Assert.Equal(NullableBool.True, runFormat.FontBold);
            Assert.Equal(FillType.Solid, runFormat.FillFormat!.FillType);
            Assert.Equal("#0055AA", ToHex(runFormat.FillFormat.SolidFillColor.Color));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(13)]
    public void Paginating_over_table_with_merged_cells_lists_anchors_once_omits_covered_cells_and_resumes_cleanly(int limit)
    {
        using var workspace = new Workspace();
        const int rows = 8;
        const int columns = 6;
        (int R1, int C1, int R2, int C2)[] merges =
        [
            (1, 1, 1, 3), // horizontal merge at top-left
            (2, 1, 4, 1), // vertical merge along first column
            (2, 3, 3, 4), // 2x2 block merge in interior
            (5, 5, 5, 6), // horizontal merge touching last column
            (7, 5, 8, 6), // 2x2 block merge at bottom-right corner
        ];
        string deck = MakeGrid(workspace.PathOf("merged.pptx"), rows, columns, table =>
        {
            foreach ((int r1, int c1, int r2, int c2) in merges)
            {
                table.MergeCells(table.Rows[r1 - 1][c1 - 1], table.Rows[r2 - 1][c2 - 1], false);
            }
        });
        string tableAt = Deck.At(deck, 0, "Grid");

        var covered = new HashSet<(int Row, int Column)>();
        var spans = new Dictionary<(int Row, int Column), (int RowSpan, int ColSpan)>();
        foreach ((int r1, int c1, int r2, int c2) in merges)
        {
            spans[(r1, c1)] = (r2 - r1 + 1, c2 - c1 + 1);
            for (int r = r1; r <= r2; r++)
            {
                for (int c = c1; c <= c2; c++)
                {
                    if (r != r1 || c != c1)
                    {
                        covered.Add((r, c));
                    }
                }
            }
        }

        List<(string At, string Text, int RowSpan, int ColSpan)> expected = [];
        for (int r = 1; r <= rows; r++)
        {
            for (int c = 1; c <= columns; c++)
            {
                if (covered.Contains((r, c)))
                {
                    continue;
                }

                (int rowSpan, int colSpan) = spans.GetValueOrDefault((r, c), (1, 1));
                expected.Add(($"{tableAt}/cell/{r}/{c}", $"r{r}c{c}", rowSpan, colSpan));
            }
        }

        List<JsonObject> pages = ReadPaginated(deck, tableAt, "cell", limit);
        Assert.True(pages.Count >= 2, $"Expected multiple pages for limit {limit}");

        JsonObject[] actualObjects = [.. pages.SelectMany(Slides.Objects)];
        Assert.Equal(expected.Count, actualObjects.Length);
        Assert.Equal(
            expected,
            actualObjects.Select(item =>
            {
                JsonObject props = item["props"]!.AsObject();
                return ((string)item["at"]!, (string)props["text"]!, (int)props["rowSpan"]!, (int)props["columnSpan"]!);
            }));

        // Also check covered cells never appear and unfiltered pagination across the whole table matches.
        HashSet<string> actualAddresses = [.. actualObjects.Select(item => (string)item["at"]!)];
        foreach ((int r, int c) in covered)
        {
            Assert.DoesNotContain($"{tableAt}/cell/{r}/{c}", actualAddresses);
        }

        List<JsonObject> fullPages = ReadPaginated(deck, tableAt, null, limit: 11);
        JsonObject[] fullCells = [.. fullPages.SelectMany(Slides.Objects).Where(item => (string?)item["kind"] == "cell")];
        Assert.Equal(
            expected.Select(item => item.At),
            fullCells.Select(item => (string)item["at"]!));
    }

    [Fact]
    public void Deleting_a_row_or_column_then_editing_the_cell_now_at_that_position_targets_the_shifted_cell()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 4, 4);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "Touched"}},
                {"delete": "{{{tableAt}}}/row/2"},
                {"delete": "{{{tableAt}}}/column/2"},
                {"set": "{{{tableAt}}}/cell/2/2", "props": {"text": "ShiftedTarget", "fill.color": "#123456"}}
            ]}
            """);

        Assert.Equal("Touched", (string?)Slides.Now(result, 0)["text"]);
        Assert.Equal(("ShiftedTarget", "#123456"), ((string?)Slides.Now(result, 3)["text"], (string?)Slides.Now(result, 3)["fill.color"]));

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            Assert.Equal((3, 3), (table.Rows.Count, table.Columns.Count));
            string[][] texts = [.. table.Rows.AsIEnumerable.Select(row => row.AsIEnumerable.Select(cell => cell.TextFrame!.Text).ToArray())];
            Assert.Equal(
                [
                    ["Touched", "r1c3", "r1c4"],
                    ["r3c1", "ShiftedTarget", "r3c4"],
                    ["r4c1", "r4c3", "r4c4"],
                ],
                texts);
            Assert.Equal(FillType.Solid, table.Rows[1][1].CellFormat.FillFormat.FillType);
            Assert.Equal("#123456", ToHex(table.Rows[1][1].CellFormat.FillFormat.SolidFillColor.Color));
        }
    }

    [Fact]
    public void Addressing_a_cell_covered_by_an_earlier_merge_is_refused_while_editing_the_anchor_after_merge_succeeds()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("grid.pptx"), 4, 4);
        string tableAt = Deck.At(deck, 0, "Grid");

        string afterMergeOut = workspace.PathOf("after-merge.pptx");
        JsonObject merged = Slides.Edit(deck, afterMergeOut, $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "Before"}},
                {"do": "merge_cells", "args": {"from": "{{{tableAt}}}/cell/1/1", "to": "{{{tableAt}}}/cell/2/2"}},
                {"set": "{{{tableAt}}}/cell/1/1", "props": {"text": "AfterMerge", "fill.color": "#009988"}}
            ]}
            """);

        Assert.Equal(("AfterMerge", "#009988", 2, 2), ((string?)Slides.Now(merged, 2)["text"], (string?)Slides.Now(merged, 2)["fill.color"], (int)Slides.Now(merged, 2)["rowSpan"]!, (int)Slides.Now(merged, 2)["columnSpan"]!));
        ITable table = Reopen(afterMergeOut, out Presentation saved);
        using (saved)
        {
            ICell anchor = table.Rows[0][0];
            Assert.Equal((2, 2, "AfterMerge"), (anchor.RowSpan, anchor.ColSpan, anchor.TextFrame!.Text));
            Assert.Equal("#009988", ToHex(anchor.CellFormat.FillFormat.SolidFillColor.Color));
        }

        JsonObject error = Slides.Refused(deck, workspace.PathOf("covered-refused.pptx"), $$$"""
            {"ops": [
                {"set": "{{{tableAt}}}/cell/3/3", "props": {"text": "Warm"}},
                {"do": "merge_cells", "args": {"from": "{{{tableAt}}}/cell/1/1", "to": "{{{tableAt}}}/cell/2/2"}},
                {"set": "{{{tableAt}}}/cell/1/2", "props": {"text": "Covered"}}
            ]}
            """, "ADDRESS_NOT_FOUND", 4);
        Assert.Equal(2, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Two_tables_on_the_same_slide_are_read_and_edited_independently_without_cross_table_leakage()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("two-tables.pptx"), presentation =>
        {
            ISlide slide = Deck.AddSlide(presentation, "Dual");
            ITable tableA = slide.Shapes!.AddTable(10, 10, [60, 60, 60, 60], [20, 20, 20]);
            tableA.Name = "TableA";
            for (int r = 1; r <= 3; r++)
            {
                for (int c = 1; c <= 4; c++)
                {
                    tableA.Rows[r - 1][c - 1].TextFrame!.Text = $"A-r{r}c{c}";
                }
            }

            ITable tableB = slide.Shapes.AddTable(10, 120, [70, 70, 70], [25, 25, 25, 25]);
            tableB.Name = "TableB";
            for (int r = 1; r <= 4; r++)
            {
                for (int c = 1; c <= 3; c++)
                {
                    tableB.Rows[r - 1][c - 1].TextFrame!.Text = $"B-r{r}c{c}";
                }
            }
        });
        string atA = Deck.At(deck, 0, "TableA");
        string atB = Deck.At(deck, 0, "TableB");

        List<JsonObject> readPages = ReadPaginated(deck, "slide/1", "cell", limit: 7);
        JsonObject[] allCells = [.. readPages.SelectMany(Slides.Objects)];
        Assert.Equal(24, allCells.Length);
        Assert.Equal(12, allCells.Count(item => ((string)item["at"]!).StartsWith(atA + "/cell/", StringComparison.Ordinal)));
        Assert.Equal(12, allCells.Count(item => ((string)item["at"]!).StartsWith(atB + "/cell/", StringComparison.Ordinal)));

        string outPath = workspace.PathOf("two-tables-edited.pptx");
        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"set": "{{{atA}}}/cell/2/3", "props": {"text": "A-Edited"}},
                {"set": "{{{atB}}}/cell/3/2", "props": {"text": "B-Edited"}},
                {"add": "row", "in": "{{{atA}}}"},
                {"set": "{{{atA}}}/cell/4/4", "props": {"text": "A-Added"}},
                {"set": "{{{atB}}}/cell/4/3", "props": {"text": "B-Corner"}}
            ]}
            """);

        Assert.Equal("A-Edited", (string?)Slides.Now(result, 0)["text"]);
        Assert.Equal("B-Edited", (string?)Slides.Now(result, 1)["text"]);
        Assert.Equal("A-Added", (string?)Slides.Now(result, 3)["text"]);
        Assert.Equal("B-Corner", (string?)Slides.Now(result, 4)["text"]);

        using Presentation saved = Deck.Open(outPath);
        ITable savedA = (ITable)Deck.Named(saved.Slides[0], "TableA");
        ITable savedB = (ITable)Deck.Named(saved.Slides[0], "TableB");
        Assert.Equal((4, 4), (savedA.Rows.Count, savedA.Columns.Count));
        Assert.Equal((4, 3), (savedB.Rows.Count, savedB.Columns.Count));
        Assert.Equal("A-Edited", savedA.Rows[1][2].TextFrame!.Text);
        Assert.Equal("A-Added", savedA.Rows[3][3].TextFrame!.Text);
        Assert.Equal("B-Edited", savedB.Rows[2][1].TextFrame!.Text);
        Assert.Equal("B-Corner", savedB.Rows[3][2].TextFrame!.Text);
        Assert.Equal("A-r1c1", savedA.Rows[0][0].TextFrame!.Text);
        Assert.Equal("B-r1c1", savedB.Rows[0][0].TextFrame!.Text);
    }

    [Fact]
    public void Adding_row_and_column_with_inline_props_persists_height_and_width()
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("inline-add.pptx"), 3, 3);
        string outPath = workspace.PathOf("out.pptx");
        string tableAt = Deck.At(deck, 0, "Grid");

        JsonObject result = Slides.Edit(deck, outPath, $$$"""
            {"ops": [
                {"add": "row", "in": "{{{tableAt}}}", "props": {"height": 52}},
                {"add": "column", "in": "{{{tableAt}}}", "props": {"width": 144}}
            ]}
            """);

        Assert.Equal($"{tableAt}/row/4", (string?)Slides.Op(result, 0)["at"]);
        Assert.Equal(52.0, (double)Slides.Now(result, 0)["height"]!, 4);
        Assert.Equal($"{tableAt}/column/4", (string?)Slides.Op(result, 1)["at"]);
        Assert.Equal(144.0, (double)Slides.Now(result, 1)["width"]!, 4);

        ITable table = Reopen(outPath, out Presentation saved);
        using (saved)
        {
            Assert.Equal((4, 4), (table.Rows.Count, table.Columns.Count));
            Assert.Equal(52f, table.Rows[3].MinimalHeight);
            Assert.Equal(144f, table.Columns[3].Width);
        }
    }

    [Theory]
    [InlineData("row/999999999999999999")]
    [InlineData("column/999999999999999999")]
    [InlineData("cell/999999999999999999/1")]
    [InlineData("cell/1/999999999999999999")]
    public void Overflowing_table_ordinals_return_ADDRESS_NOT_FOUND(string segment)
    {
        using var workspace = new Workspace();
        string deck = MakeGrid(workspace.PathOf("overflow.pptx"), 3, 3);
        string tableAt = Deck.At(deck, 0, "Grid");

        Expect.Failure(Slides.Run("slides", "read", deck, "--at", $"{tableAt}/{segment}"), "ADDRESS_NOT_FOUND", 4);
    }

    private static List<JsonObject> ReadPaginated(string file, string at, string? kind, int limit)
    {
        List<JsonObject> pages = [];
        string? from = null;
        string limitText = limit.ToString(CultureInfo.InvariantCulture);
        while (true)
        {
            List<string> args = ["slides", "read", file, "--at", at, "--limit", limitText];
            if (kind is not null)
            {
                args.Add("--kind");
                args.Add(kind);
            }

            if (from is not null)
            {
                args.Add("--from");
                args.Add(from);
            }

            JsonObject page = Expect.Success(Slides.Run([.. args]));
            pages.Add(page);

            if (page["next"] is not JsonNode next)
            {
                return pages;
            }

            from = (string)next!;
        }
    }

    private static string MakeLargeGrid(string path, Action<ITable>? customize = null) => Deck.Build(path, presentation =>
    {
        double[] columnWidths = [.. Enumerable.Range(1, LargeColumns).Select(ColumnWidth)];
        double[] rowHeights = [.. Enumerable.Range(1, LargeRows).Select(RowHeight)];
        ITable table = Deck.AddSlide(presentation, "Data").Shapes!.AddTable(10, 10, columnWidths, rowHeights);
        table.Name = "Grid";
        for (int row = 1; row <= LargeRows; row++)
        {
            for (int column = 1; column <= LargeColumns; column++)
            {
                table.Rows[row - 1][column - 1].TextFrame!.Text = CellText(row, column);
            }
        }

        customize?.Invoke(table);
    });

    private static string MakeGrid(string path, int rows, int columns, Action<ITable>? customize = null) => Deck.Build(path, presentation =>
    {
        double[] columnWidths = rows == 3 && columns == 3
            ? [100, 120, 80]
            : [.. Enumerable.Range(1, columns).Select(c => 60.0 + c * 5.0)];
        double[] rowHeights = rows == 3 && columns == 3
            ? [20, 30, 40]
            : [.. Enumerable.Range(1, rows).Select(r => 20.0 + r * 2.0)];
        ITable table = Deck.AddSlide(presentation, "Only").Shapes!.AddTable(10, 10, columnWidths, rowHeights);
        table.Name = "Grid";
        for (int row = 1; row <= rows; row++)
        {
            for (int column = 1; column <= columns; column++)
            {
                table.Rows[row - 1][column - 1].TextFrame!.Text = $"r{row}c{column}";
            }
        }

        customize?.Invoke(table);
    });

    private static string CellText(int row, int column) => $"cell-r{row:D2}c{column:D2}";

    private static double RowHeight(int row) => 16.0 + (row % 5);

    private static double ColumnWidth(int column) => 36.0 + (column % 4) * 4.0;

    private static string FillHexFor(int row, int column)
    {
        int r = (row * 5) & 0xFF;
        int g = (column * 13) & 0xFF;
        int b = ((row + column) * 3) & 0xFF;
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private static string ToHex(Color? color)
    {
        Assert.NotNull(color);
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static ITable Reopen(string path, out Presentation saved)
    {
        saved = Deck.Open(path);
        return (ITable)Assert.Single(Deck.Shapes(saved.Slides[0]));
    }
}

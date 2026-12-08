using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class SearchTests
{
    private static Window<Hit> Search(string text, bool regex = false, bool matchCase = false, string? from = null, int limit = 500) =>
        Table.Search(ToyTable.Build(), ToyTable.Sample(), null, new Query(text, regex, matchCase), from, limit);

    [Fact]
    public void A_search_finds_text_in_searchable_rows_with_its_offset_in_the_row()
    {
        Hit[] hits = [.. Search("hello").Items];

        Hit caption = Assert.Single(hits, h => h.At == ToyTable.ShapeAddressWithSlashes);
        Assert.Equal(("caption", 0), (caption.Row, caption.Offset));
        Hit notes = Assert.Single(hits, h => h.At == "page/1/notes");
        Assert.Equal(("text", 8), (notes.Row, notes.Offset));
    }

    [Fact]
    public void A_search_does_not_look_in_rows_that_are_not_searchable()
    {
        Assert.Empty(Search("star").Items);
    }

    [Fact]
    public void A_conditional_row_is_searched_only_on_objects_that_meet_its_condition()
    {
        Hit hit = Assert.Single(Search("bright").Items);

        Assert.Equal(("page/2/shape/star", "label"), (hit.At, hit.Row));
    }

    [Fact]
    public void A_row_with_its_own_search_reports_the_engine_s_match_and_rectangle()
    {
        Hit page = Assert.Single(Search("world").Items);

        Assert.Equal(("page/1", "text", "world", 6, "1 2 3 4"), (page.At, page.Row, page.Text, page.Offset, page.Rect));
    }

    [Fact]
    public void Match_case_tells_upper_from_lower_case()
    {
        Assert.Contains(Search("quarterly").Items, h => h.At == "document");
        Assert.DoesNotContain(Search("quarterly", matchCase: true).Items, h => h.At == "document");
    }

    [Fact]
    public void A_pattern_is_a_regular_expression_only_with_regex()
    {
        Assert.Contains(Search("speak.r", regex: true).Items, h => h.At == "page/1/notes");
        Assert.Empty(Search("speak.r").Items);
    }

    [Fact]
    public void A_hit_s_text_is_the_matched_text()
    {
        Hit[] hits = [.. Search("H.LLO", regex: true).Items];

        Assert.Equal(
            [("page/1", "Hello"), (ToyTable.ShapeAddressWithSlashes, "hello"), ("page/1/notes", "hello")],
            hits.Select(h => (h.At, h.Text)));
    }

    // "o" hits: document 1, page/1 2, the text shape 2, page/1/notes 1, page/2 1.
    [Fact]
    public void Windows_chained_by_next_and_from_cover_every_hit_without_a_gap_or_a_repeat()
    {
        List<(string, string, int?)> seen = [];
        string? from = null;
        do
        {
            Window<Hit> window = Search("o", from: from, limit: 2);
            seen.AddRange(window.Items.Select(h => (h.At, h.Row, h.Offset)));
            from = window.Next;
        }
        while (from is not null);

        Assert.Equal(7, seen.Count);
        Assert.Equal(Search("o").Items.Select(h => (h.At, h.Row, h.Offset)), seen);
    }

    [Fact]
    public void A_window_finishes_the_hits_of_the_object_it_reached_its_limit_in()
    {
        Window<Hit> first = Search("o", limit: 2);

        Assert.Equal([("document", 13), ("page/1", 4), ("page/1", 7)], first.Items.Select(h => (h.At, h.Offset)));
        Assert.NotNull(first.Next);
        Assert.DoesNotContain(Search("o", from: first.Next, limit: 500).Items, h => h.At == "page/1" || h.At == "document");
    }
}

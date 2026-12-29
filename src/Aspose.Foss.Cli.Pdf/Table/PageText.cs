using Aspose.Foss.Cli.Core;
using Aspose.Pdf;
using Aspose.Pdf.Text;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>A page's text as the engine extracts and searches it.</summary>
internal static class PageText
{
    public static string Extract(Page page)
    {
        var absorber = new TextAbsorber();
        page.Accept(absorber);
        return absorber.Text;
    }

    /// <remarks>The engine places a match on the page but not in the extracted text, so a match has no offset.</remarks>
    public static IEnumerable<Match> Find(Page page, Query query)
    {
        if (query.Text.Length == 0)
        {
            return [];
        }

        if (query.Regex)
        {
            // Aspose.PDF's TextFragmentAbsorber ignores Regex.MatchTimeout; run the CLI's timed matcher first.
            _ = query.Match(Extract(page));
        }

        var absorber = new TextFragmentAbsorber(query.Text, new TextSearchOptions(query.Regex) { CaseSensitive = query.MatchCase });
        page.Accept(absorber);
        return [.. absorber.TextFragments
            .Where(static fragment => fragment.Text is { Length: > 0 })
            .Select(static fragment => new Match(fragment.Text, Rect: IsPlaced(fragment) ? PdfValues.Corners(fragment.Rectangle) : null))];
    }

    /// <summary>
    /// Whether the engine's rectangle says where the match is: around several lines it is the box of these lines, and
    /// for raised or lowered text it stays on the line and misses the match.
    /// </summary>
    private static bool IsPlaced(TextFragment fragment) =>
        fragment.Rectangle is { } r && r.URX > r.LLX && r.URY > r.LLY
        && !fragment.Text.Contains('\n')
        && fragment.Segments.All(static segment => segment.TextState.TextRise == 0);
}

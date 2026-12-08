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
        var absorber = new TextFragmentAbsorber(query.Text, new TextSearchOptions(query.Regex) { CaseSensitive = query.MatchCase });
        page.Accept(absorber);
        return [.. absorber.TextFragments.Select(static fragment => new Match(fragment.Text, Rect: IsPlaced(fragment) ? PdfValues.Corners(fragment.Rectangle) : null))];
    }

    /// <summary>
    /// Whether the engine's rectangle is where the match is, so that it can be redacted or written over. Around several
    /// lines it also holds what stands beside the match, and for raised or lowered text it stays on the line.
    /// </summary>
    private static bool IsPlaced(TextFragment fragment) =>
        !fragment.Text.Contains('\n') && fragment.Segments.All(static segment => segment.TextState.TextRise == 0);
}

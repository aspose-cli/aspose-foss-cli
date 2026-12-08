using System.Globalization;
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

    /// <remarks>The engine places a match on the page but not in the extracted text, so a match has a rectangle and no offset.</remarks>
    public static IEnumerable<Match> Find(Page page, Query query)
    {
        var absorber = new TextFragmentAbsorber(query.Text, new TextSearchOptions(query.Regex) { CaseSensitive = query.MatchCase });
        page.Accept(absorber);
        return [.. absorber.TextFragments.Select(static fragment => new Match(fragment.Text, Rect: Corners(fragment.Rectangle)))];
    }

    /// <summary>Written "left bottom right top", in points.</summary>
    private static string? Corners(Rectangle? rectangle) => rectangle is null
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"{rectangle.LLX} {rectangle.LLY} {rectangle.URX} {rectangle.URY}");
}

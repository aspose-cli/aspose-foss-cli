using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Pdf;

/// <summary>A list of pages such as 1-3,5, as the commands that select pages write it.</summary>
internal sealed class PageList
{
    private readonly (BigInteger First, BigInteger Last)[] ranges;

    private PageList((BigInteger First, BigInteger Last)[] ranges) => this.ranges = ranges;

    /// <summary>Reads the whole list before any page is looked for: a list that is not well formed is refused as such.</summary>
    public static PageList Parse(string written) => new([.. written.Split(',').Select(part => Range(part, written))]);

    /// <summary>The pages the list names, ascending, each once.</summary>
    public IReadOnlyList<int> In(int count)
    {
        var pages = new SortedSet<int>();
        foreach ((BigInteger first, BigInteger last) in ranges)
        {
            if (last > count)
            {
                throw PageNotFound(BigInteger.Max(first, count + 1), count);
            }

            pages.UnionWith(Enumerable.Range((int)first, (int)(last - first) + 1));
        }

        return [.. pages];
    }

    public static CliError PageNotFound(BigInteger page, int count)
    {
        var details = new JsonObject();
        Undeclared.Describe(details, page.ToString(CultureInfo.InvariantCulture),
            Enumerable.Range(1, count).Select(static number => number.ToString(CultureInfo.InvariantCulture)));
        return new CliError(ErrorCode.PAGE_NOT_FOUND, $"The document has no page {page}; it has {count} page(s).", details);
    }

    // A page number of any length is well formed; one past the document's pages is then a missing page, not a bad list.
    private static (BigInteger First, BigInteger Last) Range(string part, string written)
    {
        string[] ends = part.Split('-');
        if (ends.Length <= 2 && ends.All(IsPageNumber) && Number(ends[0]) <= Number(ends[^1]))
        {
            return (Number(ends[0]), Number(ends[^1]));
        }

        throw new CliError(ErrorCode.OPTION_INVALID, $"--pages expects page numbers and ranges such as 1-3,5, not '{written}'.",
            new JsonObject { ["requested"] = written });
    }

    private static bool IsPageNumber(string text) => text.Length > 0 && text[0] != '0' && text.All(char.IsAsciiDigit);

    private static BigInteger Number(string text) => BigInteger.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
}

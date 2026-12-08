using System.Globalization;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

// The host fixes the culture and swaps the process's default proxies on every call, so the
// tests of this assembly run one at a time, as the host's own tests do.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>The workbook every scenario reads, made with the engine's API in a test's workspace.</summary>
internal static class Book
{
    public const string Text = "hello";
    public const int Integer = 42;
    public const double Decimal = 3.25;
    public const string Chinese = "中文文本";
    public const string Greeting = "Say Hello";

    /// <summary>Sheet names in workbook order; the last two need a space and an escaped slash in an address.</summary>
    public static readonly string[] Sheets = ["Data", "My Sheet", "Q1/Q2"];

    /// <summary>
    /// Row 1 of <c>Data</c>: A1 text, B1 integer, C1 decimal, D1 boolean, E1 date, F1 a formula
    /// that has no cached value, G1 left empty, H1 Chinese text. A2 holds <see cref="Greeting"/>.
    /// </summary>
    public const string Row = "sheet/Data/range/A1:H2";

    public const string Formula = "B1+C1";

    public static string Write(Workspace workspace, string name = "book.xlsx")
    {
        using var workbook = new Workbook();
        workbook.Worksheets[0].Name = Sheets[0];
        workbook.Worksheets.Add(Sheets[1]);
        workbook.Worksheets.Add(Sheets[2]);

        Aspose.Cells_FOSS.Cells data =workbook.Worksheets[0].Cells;
        data["A1"].PutValue(Text);
        data["B1"].PutValue(Integer);
        data["C1"].PutValue(Decimal);
        data["D1"].PutValue(true);
        data["E1"].PutValue(new DateTime(2026, 9, 28));
        data["F1"].Formula = "=" + Formula;
        data["H1"].PutValue(Chinese);
        data["A2"].PutValue(Greeting);
        workbook.Worksheets[1].Cells["A1"].PutValue("space");
        workbook.Worksheets[2].Cells["A1"].PutValue("slash");

        string path = workspace.PathOf(name);
        workbook.Save(path, SaveFormat.Xlsx);
        return path;
    }

    /// <summary>The engine's own display text for a cell of <c>Data</c>, read under the en-US culture the host fixes.</summary>
    public static string DisplayText(string path, string a1)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            using var workbook = new Workbook(path);
            return workbook.Worksheets[Sheets[0]].Cells[a1].DisplayStringValue;
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}

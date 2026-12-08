using System.IO.Compression;
using System.Xml.Linq;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A workbook that refers outside itself in every way an xlsx can that the engine reads: hyperlinks,
// formulas that link to another workbook, and linked (not embedded) pictures. Every command that opens a
// workbook runs on it through the real executable, and none of the references may be followed.
public sealed class CanaryTests : IDisposable
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string RelationshipType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

    private readonly Workspace workspace = new();
    private readonly Canaries books;
    private readonly Canaries pictures;
    private readonly string book;

    public CanaryTests()
    {
        books = new Canaries(workspace.Root, "linked.xlsx");
        pictures = new Canaries(workspace.Root, "linked.png");
        book = Write(workspace.PathOf("refers.xlsx"));
    }

    public void Dispose()
    {
        books.Dispose();
        pictures.Dispose();
        workspace.Dispose();
    }

    /// <summary>Every way each reference is written: a URL, the sibling by a relative path, absolute paths and a UNC path.</summary>
    private static string[] Targets(Canaries canaries) =>
    [
        canaries.Url,
        Path.GetFileName(canaries.Sibling),
        new Uri(canaries.Outside).AbsoluteUri,
        canaries.Outside,
        .. canaries.Unc is string unc ? new[] { unc, new Uri(unc).AbsoluteUri } : [],
    ];

    private string Write(string path)
    {
        string[] links = Targets(books);
        string[] images = Targets(pictures);
        using (var workbook = new Workbook())
        {
            Worksheet sheet = workbook.Worksheets[0];
            for (int i = 0; i < links.Length; i++)
            {
                sheet.Hyperlinks.Add(i, 0, 1, 1, links[i]);
                sheet.Cells[i, 0].PutValue($"link {i + 1}");
                sheet.Cells[i, 1].PutValue(7);
                sheet.Cells[i, 1].Formula = $"=[{i + 1}]Sheet1!$A$1";
            }

            for (int i = 0; i < images.Length; i++)
            {
                sheet.Pictures.Add(i * 3, 4, i * 3 + 2, 6, Images.Png(2, 2));
            }

            workbook.Save(path, SaveFormat.Xlsx);
        }

        using ZipArchive package = ZipFile.Open(path, ZipArchiveMode.Update);
        LinkWorkbooks(package, links);
        LinkPictures(package, images);
        return path;
    }

    /// <summary>Adds one external link part per target, which the formula <c>[n]Sheet1!$A$1</c> names, as Excel writes them.</summary>
    private static void LinkWorkbooks(ZipArchive package, string[] targets)
    {
        XDocument workbook = Load(package, "xl/workbook.xml");
        XDocument workbookRelationships = Load(package, "xl/_rels/workbook.xml.rels");
        XDocument types = Load(package, "[Content_Types].xml");
        var references = new XElement(Main + "externalReferences");
        for (int n = 1; n <= targets.Length; n++)
        {
            string id = $"rIdLink{n}";
            references.Add(new XElement(Main + "externalReference", new XAttribute(R + "id", id)));
            workbookRelationships.Root!.Add(Relationship(id, "externalLink", $"externalLinks/externalLink{n}.xml"));
            types.Root!.Add(new XElement(ContentTypes + "Override",
                new XAttribute("PartName", $"/xl/externalLinks/externalLink{n}.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.externalLink+xml")));
            Save(package, $"xl/externalLinks/externalLink{n}.xml", new XDocument(
                new XElement(Main + "externalLink", new XAttribute(XNamespace.Xmlns + "r", R),
                    new XElement(Main + "externalBook", new XAttribute(R + "id", "rId1"),
                        new XElement(Main + "sheetNames", new XElement(Main + "sheetName", new XAttribute("val", "Sheet1"))),
                        new XElement(Main + "sheetDataSet",
                            new XElement(Main + "sheetData", new XAttribute("sheetId", 0),
                                new XElement(Main + "row", new XAttribute("r", 1),
                                    new XElement(Main + "cell", new XAttribute("r", "A1"), new XElement(Main + "v", 7)))))))));
            Save(package, $"xl/externalLinks/_rels/externalLink{n}.xml.rels", new XDocument(
                new XElement(Relationships + "Relationships", External(Relationship("rId1", "externalLinkPath", targets[n - 1])))));
        }

        workbook.Root!.Element(Main + "sheets")!.AddAfterSelf(references);
        Save(package, "xl/workbook.xml", workbook);
        Save(package, "xl/_rels/workbook.xml.rels", workbookRelationships);
        Save(package, "[Content_Types].xml", types);
    }

    /// <summary>Turns each embedded picture into one linked to a target: <c>r:link</c> in place of <c>r:embed</c>, an external relationship.</summary>
    private static void LinkPictures(ZipArchive package, string[] targets)
    {
        XNamespace drawingMain = "http://schemas.openxmlformats.org/drawingml/2006/main";
        XDocument drawing = Load(package, "xl/drawings/drawing1.xml");
        XDocument relationships = Load(package, "xl/drawings/_rels/drawing1.xml.rels");
        XElement[] blips = [.. drawing.Descendants(drawingMain + "blip")];
        Assert.Equal(targets.Length, blips.Length);
        for (int i = 0; i < blips.Length; i++)
        {
            string id = $"rIdPicture{i + 1}";
            blips[i].Attribute(R + "embed")!.Remove();
            blips[i].Add(new XAttribute(R + "link", id));
            relationships.Root!.Add(External(Relationship(id, "image", targets[i])));
        }

        Save(package, "xl/drawings/drawing1.xml", drawing);
        Save(package, "xl/drawings/_rels/drawing1.xml.rels", relationships);
    }

    private static XElement Relationship(string id, string type, string target) => new(Relationships + "Relationship",
        new XAttribute("Id", id), new XAttribute("Type", RelationshipType + type), new XAttribute("Target", target));

    private static XElement External(XElement relationship)
    {
        relationship.Add(new XAttribute("TargetMode", "External"));
        return relationship;
    }

    private static XDocument Load(ZipArchive package, string name)
    {
        using Stream stream = package.GetEntry(name)!.Open();
        return XDocument.Load(stream);
    }

    private static void Save(ZipArchive package, string name, XDocument document)
    {
        package.GetEntry(name)?.Delete();
        using Stream stream = package.CreateEntry(name).Open();
        document.Save(stream);
    }

    private void AssertUntouched()
    {
        books.AssertUntouched();
        pictures.AssertUntouched();
    }

    // The engine (26.10) loads no linked picture: it lists none, so those references stay in the package only.
    [Fact]
    public void The_engine_reads_the_hyperlinks_and_the_linking_formulas_of_the_workbook()
    {
        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Worksheet sheet = workbook.Worksheets[0];

        Assert.Equal(Targets(books), Enumerable.Range(0, sheet.Hyperlinks.Count).Select(i => sheet.Hyperlinks[i].Address));
        Assert.Equal("=[1]Sheet1!$A$1", sheet.Cells["B1"].Formula);
        AssertUntouched();
    }

    [Fact]
    public void Read_follows_no_reference()
    {
        CliRun all = RealCli.Run("cells", "read", book, "--limit", "500");
        CliRun cells = RealCli.Run("cells", "read", book, "--at", "sheet/Sheet1/range/A1:G20", "--limit", "500");

        Assert.True(all.ExitCode == 0 && cells.ExitCode == 0, $"{all}{Environment.NewLine}{cells}");
        AssertUntouched();
    }

    [Fact]
    public void Search_follows_no_reference()
    {
        CliRun all = RealCli.Run("cells", "search", book, "--pattern", "linked");
        CliRun cells = RealCli.Run("cells", "search", book, "--at", "sheet/Sheet1/range/A1:G20", "--pattern", "7");

        Assert.True(all.ExitCode == 0 && cells.ExitCode == 0, $"{all}{Environment.NewLine}{cells}");
        Assert.NotEmpty(all.Result["hits"]!.AsArray());
        AssertUntouched();
    }

    [Fact]
    public void Convert_follows_no_reference()
    {
        CliRun run = RealCli.Run("cells", "convert", book, "--to", "pdf", "--out", workspace.PathOf("refers.pdf"));

        Assert.True(run.ExitCode == 0, run.ToString());
        Assert.Null(run.Result["warnings"]);
        AssertUntouched();
    }
}

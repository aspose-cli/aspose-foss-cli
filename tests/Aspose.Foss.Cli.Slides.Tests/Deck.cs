using System.IO.Compression;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;
using Aspose.Slides.Foss.Drawing;
using Aspose.Slides.Foss.Export;

namespace Aspose.Foss.Cli.Slides.Tests;

/// <summary>Makes presentations with the engine and reads saved ones back with it, independently of the CLI.</summary>
internal static class Deck
{
    /// <summary>A presentation whose slides are exactly these, in this order, saved in the format of the path's extension.</summary>
    public static string Make(string path, params SlideSpec[] slides) => Build(path, presentation =>
    {
        foreach (SlideSpec spec in slides)
        {
            ISlide slide = AddSlide(presentation, spec.Name);
            foreach (BoxSpec box in spec.Boxes)
            {
                IAutoShape shape = slide.Shapes!.AddAutoShape(ShapeType.Rectangle, box.X, box.Y, box.Width, box.Height);
                shape.Name = box.Name;
                if (box.Text is not null)
                {
                    shape.AddTextFrame(box.Text);
                }
            }
        }
    });

    /// <summary>A presentation that starts without slides and is filled by <paramref name="fill"/>, then saved.</summary>
    public static string Build(string path, Action<Presentation> fill)
    {
        using var presentation = new Presentation();
        _ = presentation.Images.Count;
        while (presentation.Slides.Count > 0)
        {
            presentation.Slides.RemoveAt(0);
        }

        fill(presentation);
        presentation.Save(path, SaveFormatOf(path));
        return path;
    }

    public static ISlide AddSlide(Presentation presentation, string name)
    {
        ISlide slide = presentation.Slides.AddEmptySlide(presentation.LayoutSlides[0]);
        slide.Name = name;
        return slide;
    }

    /// <summary>
    /// Three slides, First, Second and Third. First holds Title ("Hello world") and Plain (no text given),
    /// Second holds Body ("world again"), Third is empty. Shape ids are the engine's, so a test asks
    /// <see cref="IdOf"/> for them.
    /// </summary>
    public static string MakeStandard(string path) => Make(path,
        new SlideSpec("First", new BoxSpec("Title", 72, 36, 288, 54, "Hello world"), new BoxSpec("Plain", 72, 144, 144, 72)),
        new SlideSpec("Second", new BoxSpec("Body", 36, 36, 108, 54, "world again")),
        new SlideSpec("Third"));

    /// <summary>
    /// A deck that holds one of everything the table knows:
    /// <list type="bullet">
    /// <item>Intro: Title, a rectangle with two paragraphs ("Hello" and "world", the second run bold, 28 points,
    /// Arial, red); Link, a connector; Logo, a picture of <see cref="LogoBytes"/>; notes "Speaker note".</item>
    /// <item>Data: Grid, a 3 by 3 table, each cell "r&lt;row&gt;c&lt;column&gt;", its first two cells of row 1 merged;
    /// Oval, an ellipse "Round" filled blue and outlined green 2 points wide; Photo, a picture of <see cref="PhotoBytes"/>.</item>
    /// <item>End: Closing, a rectangle "Thanks".</item>
    /// <item>Authors Ann (A) and Bob (B); comments "Check this" by Ann on Intro, "Numbers?" by Bob and "Agreed" by Ann on Data.</item>
    /// <item>Sections Opening (from Intro) and Body (from Data); title "Rich deck".</item>
    /// </list>
    /// </summary>
    public static string MakeRich(string path) => Build(path, presentation =>
    {
        presentation.DocumentProperties.Title = "Rich deck";
        IPPImage logo = presentation.Images.AddImage(LogoBytes);
        IPPImage photo = presentation.Images.AddImage(PhotoBytes);

        ISlide intro = AddSlide(presentation, "Intro");
        IAutoShape title = intro.Shapes!.AddAutoShape(ShapeType.Rectangle, 36, 36, 288, 72);
        title.Name = "Title";
        title.AddTextFrame("Hello");
        title.TextFrame!.Paragraphs.Add(Paragraph("world"));
        IBasePortionFormat format = title.TextFrame.Paragraphs[1].Portions[0].PortionFormat!;
        format.FontBold = NullableBool.True;
        format.FontHeight = 28;
        format.LatinFont = new FontData("Arial");
        format.FillFormat!.FillType = FillType.Solid;
        format.FillFormat.SolidFillColor.Color = Color.FromArgb(255, 255, 0, 0);
        intro.Shapes.AddConnector(ShapeType.StraightConnector1, 36, 150, 200, 0).Name = "Link";
        intro.Shapes.AddPictureFrame(ShapeType.Rectangle, 360, 36, 60, 40, logo).Name = "Logo";
        intro.NotesSlideManager.AddNotesSlide().NotesTextFrame.Text = "Speaker note";

        ISlide data = AddSlide(presentation, "Data");
        ITable grid = data.Shapes!.AddTable(36, 36, [100, 120, 80], [30, 30, 30]);
        grid.Name = "Grid";
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                grid.Rows[row][column].TextFrame!.Text = $"r{row + 1}c{column + 1}";
            }
        }

        grid.MergeCells(grid.Rows[0][0], grid.Rows[0][1], false);
        IAutoShape oval = data.Shapes.AddAutoShape(ShapeType.Ellipse, 360, 36, 100, 60);
        oval.Name = "Oval";
        oval.AddTextFrame("Round");
        oval.FillFormat.FillType = FillType.Solid;
        oval.FillFormat.SolidFillColor.Color = Color.FromArgb(255, 0, 0, 255);
        oval.LineFormat.FillFormat.FillType = FillType.Solid;
        oval.LineFormat.FillFormat.SolidFillColor.Color = Color.FromArgb(255, 0, 128, 0);
        oval.LineFormat.Width = 2;
        data.Shapes.AddPictureFrame(ShapeType.Rectangle, 360, 200, 80, 40, photo).Name = "Photo";

        ISlide end = AddSlide(presentation, "End");
        IAutoShape closing = end.Shapes!.AddAutoShape(ShapeType.Rectangle, 36, 36, 200, 50);
        closing.Name = "Closing";
        closing.AddTextFrame("Thanks");

        ICommentAuthor ann = presentation.CommentAuthors.AddAuthor("Ann", "A");
        ICommentAuthor bob = presentation.CommentAuthors.AddAuthor("Bob", "B");
        ann.Comments.AddComment("Check this", intro, new PointF(10, 10), new DateTime(2026, 1, 2, 3, 4, 5));
        bob.Comments.AddComment("Numbers?", data, new PointF(20, 20), new DateTime(2026, 2, 3, 4, 5, 6));
        ann.Comments.AddComment("Agreed", data, new PointF(30, 30), new DateTime(2026, 3, 4, 5, 6, 7));

        presentation.Sections.AddSection("Opening", intro);
        presentation.Sections.AddSection("Body", data);
    });

    public static readonly byte[] LogoBytes = Png.Red(3, 2);
    public static readonly byte[] PhotoBytes = Pictures.Jpeg(16, 8);

    public static Paragraph Paragraph(string text)
    {
        var paragraph = new Paragraph();
        paragraph.Portions.Add(new Portion(text));
        return paragraph;
    }

    /// <summary>The engine's id of the named shape on a slide (from 0), read from the file.</summary>
    public static int IdOf(string path, int slideIndex, string shapeName)
    {
        using Presentation presentation = Open(path);
        return IdOf(presentation, slideIndex, shapeName);
    }

    /// <summary>The address of the named shape on a slide (from 0), as the CLI writes it.</summary>
    public static string At(string path, int slideIndex, string shapeName) => $"slide/{slideIndex + 1}/shape/{IdOf(path, slideIndex, shapeName)}";

    /// <summary>
    /// One slide with three shapes, all holding the word "frame" where they can: Label, an auto shape with
    /// a text frame ("Has a frame"); Bare, an auto shape whose text body is removed; Link, a connector.
    /// Only Label has a text frame.
    /// </summary>
    public static string MakeFrameless(string path)
    {
        string draft = Make(path + ".draft" + Path.GetExtension(path), new SlideSpec("Only",
            new BoxSpec("Label", 10, 10, 100, 50, "Has a frame"),
            new BoxSpec("Bare", 10, 80, 100, 50, "frame to be removed")));
        using (Presentation presentation = Open(draft))
        {
            presentation.Slides[0].Shapes!.AddConnector(ShapeType.StraightConnector1, 10, 150, 100, 0).Name = "Link";
            presentation.Save(path, SaveFormatOf(path));
        }

        File.Delete(draft);
        ChangeShape(path, "Bare", shape => shape.Element(P + "txBody")!.Remove());
        return path;
    }

    /// <summary>
    /// One slide with Holder ("Inherited"), a body placeholder with no position of its own whose layout
    /// places it at 72, 108 (288 by 144), and Free, an ordinary rectangle at 10, 10. The engine reads
    /// Holder's position from the layout and ignores an assignment to it.
    /// </summary>
    public static string MakeInheritedPlaceholder(string path)
    {
        Make(path, new SlideSpec("Only",
            new BoxSpec("Holder", 10, 300, 50, 50, "Inherited"),
            new BoxSpec("Free", 10, 10, 100, 50)));
        ChangeShape(path, "Holder", shape =>
        {
            shape.Element(P + "nvSpPr")!.Element(P + "nvPr")!.Add(new XElement(P + "ph", new XAttribute("type", "body"), new XAttribute("idx", "1")));
            shape.Element(P + "spPr")!.Element(A + "xfrm")!.Remove();
        });
        ChangePart(path, "ppt/slideLayouts/slideLayout1.xml", layout => layout.Descendants(P + "spTree").Single().Add(
            new XElement(P + "sp",
                new XElement(P + "nvSpPr",
                    new XElement(P + "cNvPr", new XAttribute("id", "2"), new XAttribute("name", "Body Placeholder")),
                    new XElement(P + "cNvSpPr"),
                    new XElement(P + "nvPr", new XElement(P + "ph", new XAttribute("type", "body"), new XAttribute("idx", "1")))),
                new XElement(P + "spPr",
                    new XElement(A + "xfrm",
                        new XElement(A + "off", new XAttribute("x", 72 * EmuPerPoint), new XAttribute("y", 108 * EmuPerPoint)),
                        new XElement(A + "ext", new XAttribute("cx", 288 * EmuPerPoint), new XAttribute("cy", 144 * EmuPerPoint)))))));
        return path;
    }

    public const int EmuPerPoint = 12700;
    public static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    public static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    public static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    public static readonly XNamespace Rels = "http://schemas.openxmlformats.org/package/2006/relationships";
    public static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";

    /// <summary>Changes the auto shape of this name in whichever slide part holds it.</summary>
    private static void ChangeShape(string path, string shapeName, Action<XElement> change)
    {
        foreach (string slide in PartNames(path).Where(name => name.StartsWith("ppt/slides/slide", StringComparison.Ordinal)
            && name.EndsWith(".xml", StringComparison.Ordinal)))
        {
            bool found = false;
            ChangePart(path, slide, part =>
            {
                XElement? shape = part.Descendants(P + "sp")
                    .SingleOrDefault(shape => (string?)shape.Element(P + "nvSpPr")?.Element(P + "cNvPr")?.Attribute("name") == shapeName);
                if (shape is not null)
                {
                    change(shape);
                    found = true;
                }
            });
            if (found)
            {
                return;
            }
        }

        throw new ArgumentException($"no auto shape {shapeName} in {path}");
    }

    public static string[] PartNames(string path)
    {
        using ZipArchive zip = ZipFile.OpenRead(path);
        return [.. zip.Entries.Select(entry => entry.FullName)];
    }

    public static XDocument ReadPart(string path, string partName)
    {
        using ZipArchive zip = ZipFile.OpenRead(path);
        using Stream stream = zip.GetEntry(partName)!.Open();
        return XDocument.Load(stream);
    }

    public static void ChangePart(string path, string partName, Action<XDocument> change)
    {
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Update);
        ZipArchiveEntry entry = zip.GetEntry(partName)!;
        XDocument part;
        using (Stream read = entry.Open())
        {
            part = XDocument.Load(read);
        }

        change(part);
        using Stream write = entry.Open();
        write.SetLength(0);
        // The engine reads a part as text and refuses a byte order mark before the declaration.
        using var writer = System.Xml.XmlWriter.Create(write, new System.Xml.XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false) });
        part.Save(writer);
    }

    /// <summary>Puts a part into the package with a default content type for its extension.</summary>
    public static void AddPart(string path, string partName, byte[] bytes, string contentType)
    {
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            using Stream stream = zip.CreateEntry(partName).Open();
            stream.Write(bytes);
        }

        ChangePart(path, "[Content_Types].xml", types => types.Root!.AddFirst(
            new XElement(Types + "Default", new XAttribute("Extension", Path.GetExtension(partName).TrimStart('.')), new XAttribute("ContentType", contentType))));
    }

    /// <summary>Adds a relationship to the relationships part of <paramref name="partName"/> and returns its id.</summary>
    public static string AddRelationship(string path, string partName, string type, string target, bool external)
    {
        string rels = $"{Path.GetDirectoryName(partName)!.Replace('\\', '/')}/_rels/{Path.GetFileName(partName)}.rels";
        string id = "rIdTest" + Guid.NewGuid().ToString("N")[..8];
        ChangePart(path, rels, document => document.Root!.Add(new XElement(Rels + "Relationship",
            new XAttribute("Id", id), new XAttribute("Type", type), new XAttribute("Target", target),
            external ? new XAttribute("TargetMode", "External") : null)));
        return id;
    }

    /// <summary>
    /// Every internal relationship of the package whose target part is missing, as "source -> target".
    /// </summary>
    public static string[] DanglingRelationships(string path)
    {
        HashSet<string> parts = [.. PartNames(path)];
        var dangling = new List<string>();
        foreach (string rels in parts.Where(name => name.EndsWith(".rels", StringComparison.Ordinal)))
        {
            string sourceDirectory = rels[..rels.IndexOf("_rels/", StringComparison.Ordinal)];
            foreach (XElement relationship in ReadPart(path, rels).Root!.Elements(Rels + "Relationship"))
            {
                if ((string?)relationship.Attribute("TargetMode") == "External")
                {
                    continue;
                }

                string target = (string)relationship.Attribute("Target")!;
                string resolved = target.StartsWith('/') ? target[1..] : Normalize(sourceDirectory + target);
                if (!parts.Contains(resolved))
                {
                    dangling.Add($"{rels} -> {target}");
                }
            }
        }

        return [.. dangling];
    }

    private static string Normalize(string path)
    {
        var segments = new List<string>();
        foreach (string segment in path.Split('/'))
        {
            if (segment == "..")
            {
                segments.RemoveAt(segments.Count - 1);
            }
            else if (segment is not ("." or ""))
            {
                segments.Add(segment);
            }
        }

        return string.Join('/', segments);
    }

    // Pictures resolve only after Presentation.Images has been touched once (sdk-survey, Slides trap 11).
    public static Presentation Open(string path)
    {
        var presentation = new Presentation(path);
        _ = presentation.Images.Count;
        return presentation;
    }

    public static IShape[] Shapes(ISlide slide) => slide.Shapes!.ToArray();

    public static IShape Shape(ISlide slide, int id) => Shapes(slide).Single(shape => shape.UniqueId == id);

    public static IShape Named(ISlide slide, string name) => Shapes(slide).Single(shape => shape.Name == name);

    public static int IdOf(Presentation presentation, int slideIndex, string shapeName) =>
        Named(presentation.Slides[slideIndex], shapeName).UniqueId;

    public static string? TextOf(IShape shape) => (shape as IAutoShape)?.TextFrame?.Text;

    /// <summary>
    /// The content type of the package's main part. The engine reports every one of the three formats
    /// as Pptx once opened (sdk-survey, Slides trap 12), so only the package tells them apart.
    /// </summary>
    public static string MainContentType(string path) => ReadPart(path, "[Content_Types].xml").Root!.Elements(Types + "Override")
        .Single(part => (string?)part.Attribute("PartName") == "/ppt/presentation.xml")
        .Attribute("ContentType")!.Value;

    public const string PptxType = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";
    public const string PpsxType = "application/vnd.openxmlformats-officedocument.presentationml.slideshow.main+xml";
    public const string PotxType = "application/vnd.openxmlformats-officedocument.presentationml.template.main+xml";

    private static SaveFormat SaveFormatOf(string path) => Path.GetExtension(path) switch
    {
        ".pptx" => SaveFormat.Pptx,
        ".ppsx" => SaveFormat.Ppsx,
        ".potx" => SaveFormat.Potx,
        _ => throw new ArgumentException($"no presentation format for {path}"),
    };
}

internal sealed record SlideSpec(string Name, params BoxSpec[] Boxes);

/// <summary>A rectangle; with text it gets a text frame.</summary>
internal sealed record BoxSpec(string Name, float X, float Y, float Width, float Height, string? Text = null);

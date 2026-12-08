using System.IO.Compression;
using System.Xml.Linq;
using Aspose.Slides.Foss;
using Aspose.Slides.Foss.Export;

namespace Aspose.Foss.Cli.Slides.Tests;

/// <summary>Makes presentations with the engine and reads saved ones back with it, independently of the CLI.</summary>
internal static class Deck
{
    /// <summary>A presentation whose slides are exactly these, in this order, saved in the format of the path's extension.</summary>
    public static string Make(string path, params SlideSpec[] slides)
    {
        using var presentation = new Presentation();
        while (presentation.Slides.Count > 0)
        {
            presentation.Slides.RemoveAt(0);
        }

        foreach (SlideSpec spec in slides)
        {
            ISlide slide = presentation.Slides.AddEmptySlide(presentation.LayoutSlides[0]);
            slide.Name = spec.Name;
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

        presentation.Save(path, SaveFormatOf(path));
        return path;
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

    /// <summary>The engine's id of the named shape on a slide (from 0), read from the file.</summary>
    public static int IdOf(string path, int slideIndex, string shapeName)
    {
        using Presentation presentation = Open(path);
        return IdOf(presentation, slideIndex, shapeName);
    }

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
        RemoveTextBody(path, "Bare");
        return path;
    }

    /// <summary>
    /// Removes the text body of the named auto shape from the package, which leaves an auto shape without
    /// a text frame; the engine's API cannot take a text frame away.
    /// </summary>
    public static void RemoveTextBody(string path, string shapeName)
    {
        XNamespace p = "http://schemas.openxmlformats.org/presentationml/2006/main";
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Update);
        foreach (ZipArchiveEntry entry in zip.Entries.Where(entry => entry.FullName.StartsWith("ppt/slides/slide", StringComparison.Ordinal)).ToList())
        {
            XDocument slide;
            using (Stream read = entry.Open())
            {
                slide = XDocument.Load(read);
            }

            XElement? body = slide.Descendants(p + "sp")
                .SingleOrDefault(shape => (string?)shape.Element(p + "nvSpPr")?.Element(p + "cNvPr")?.Attribute("name") == shapeName)
                ?.Element(p + "txBody");
            if (body is null)
            {
                continue;
            }

            body.Remove();
            using Stream write = entry.Open();
            write.SetLength(0);
            // The engine reads a part as text and refuses a byte order mark before the declaration.
            using var writer = System.Xml.XmlWriter.Create(write, new System.Xml.XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false) });
            slide.Save(writer);
            return;
        }

        throw new ArgumentException($"no auto shape {shapeName} with a text body in {path}");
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

    public static int IdOf(Presentation presentation, int slideIndex, string shapeName) =>
        Shapes(presentation.Slides[slideIndex]).Single(shape => shape.Name == shapeName).UniqueId;

    public static string? TextOf(IShape shape) => (shape as IAutoShape)?.TextFrame?.Text;

    /// <summary>
    /// The content type of the package's main part. The engine reports every one of the three formats
    /// as Pptx once opened (sdk-survey, Slides trap 12), so only the package tells them apart.
    /// </summary>
    public static string MainContentType(string path)
    {
        using ZipArchive zip = ZipFile.OpenRead(path);
        using Stream stream = zip.GetEntry("[Content_Types].xml")!.Open();
        XNamespace types = "http://schemas.openxmlformats.org/package/2006/content-types";
        return XDocument.Load(stream).Root!.Elements(types + "Override")
            .Single(part => (string?)part.Attribute("PartName") == "/ppt/presentation.xml")
            .Attribute("ContentType")!.Value;
    }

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

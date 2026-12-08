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

    /// <summary>A one-slide presentation whose only shape is a connector, which has no text frame.</summary>
    public static string MakeWithConnector(string path)
    {
        using var presentation = new Presentation();
        while (presentation.Slides.Count > 0)
        {
            presentation.Slides.RemoveAt(0);
        }

        ISlide slide = presentation.Slides.AddEmptySlide(presentation.LayoutSlides[0]);
        slide.Shapes!.AddConnector(ShapeType.StraightConnector1, 10, 10, 100, 0).Name = "Link";
        presentation.Save(path, SaveFormatOf(path));
        return path;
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

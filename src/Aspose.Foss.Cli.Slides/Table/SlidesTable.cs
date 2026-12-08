using System.Globalization;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

internal static class SlidesTable
{
    public static DocumentTable<Presentation> Build()
    {
        ObjectKind<Presentation> presentation = Presentation();
        ObjectKind<ISlide> slide = Slide();
        ObjectKind<IShape> shape = Shape();

        DocumentTable<Presentation> table = new(presentation);
        table.Place(presentation, slide, SlideLocator(), AddSlide());
        table.Place(slide, shape, ShapeLocator(), AddShape());
        return table;
    }

    private static ObjectKind<Presentation> Presentation()
    {
        ObjectKind<Presentation> kind = new("presentation", "The presentation.");
        kind.Add(new Row<Presentation, int>("slideCount", "The number of slides.", ValueKinds.Integer, p => p.Slides.Count));
        return kind;
    }

    private static ObjectKind<ISlide> Slide()
    {
        ObjectKind<ISlide> kind = new("slide", "A slide.");
        kind.Add(new Row<ISlide, string>("name", "The slide's name.", ValueKinds.Text, s => s.Name) { Set = (s, v) => s.Name = v });
        kind.Add(new Row<ISlide, bool>("hidden", "Whether the slide is left out of the show.", ValueKinds.Boolean, s => s.Hidden) { Set = (s, v) => s.Hidden = v });
        return kind;
    }

    private static ObjectKind<IShape> Shape()
    {
        ObjectKind<IShape> kind = new("shape", "A shape on a slide. Lengths are in points.");
        kind.Add(new Row<IShape, string>("name", "The shape's name.", ValueKinds.Text, s => s.Name) { Set = (s, v) => s.Name = v });
        kind.Add(new Row<IShape, double>("x", "The left edge.", ValueKinds.Number, s => Points(s.X)) { Set = (s, v) => s.X = (float)v });
        kind.Add(new Row<IShape, double>("y", "The top edge.", ValueKinds.Number, s => Points(s.Y)) { Set = (s, v) => s.Y = (float)v });
        kind.Add(new Row<IShape, double>("width", "The width.", ValueKinds.Number, s => Points(s.Width)) { Set = (s, v) => s.Width = (float)v });
        kind.Add(new Row<IShape, double>("height", "The height.", ValueKinds.Number, s => Points(s.Height)) { Set = (s, v) => s.Height = (float)v });
        kind.Add(new Row<IAutoShape, string>("text", "The text, one paragraph per line.", ValueKinds.Text, s => s.TextFrame?.Text ?? "")
        {
            Set = (s, v) => s.TextFrame!.Text = v,
            Searchable = true,
        });
        return kind;
    }

    // The engine's slide id is 0 for every slide, so a slide is named by its position.
    private static Locator<Presentation, ISlide> SlideLocator() => new(
        "slide",
        [ValueKinds.Key("ordinal", "[1-9][0-9]{0,8}")],
        (p, s) => [(p.Slides.IndexOf(s) + 1).ToString(CultureInfo.InvariantCulture)],
        (p, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= p.Slides.Count ? [p.Slides[n - 1]] : [])
    {
        List = p => p.Slides,
        Delete = (p, s) => p.Slides.Remove(s),
    };

    // A shape's id is kept across a save and unique on its slide; its index in the collection is not stable.
    private static Locator<ISlide, IShape> ShapeLocator() => new(
        "shape",
        [ValueKinds.Key("id", "0|[1-9][0-9]*")],
        (s, shape) => [Id(shape)],
        (s, key) => s.Shapes!.Where(shape => Id(shape) == key[0]))
    {
        List = s => s.Shapes!,
        Delete = (s, shape) => s.Shapes!.Remove(shape),
        // The engine's reorder counts every shape in the z-order, the ones it does not list (charts) too.
        Move = (s, shape, to) => s.Shapes!.Reorder(to, shape),
    };

    // A new slide is always written with the first layout, whichever is given, so none is asked for.
    private static Adder<Presentation, ISlide> AddSlide() => new(
        "slide",
        "Appends an empty slide.",
        [],
        (p, args) => p.Slides.AddEmptySlide(p.LayoutSlides[0]));

    private static Adder<ISlide, IShape> AddShape() => new(
        "shape",
        "Adds a rectangle.",
        [
            Argument.Value("x", "The left edge.", ValueKinds.Number),
            Argument.Value("y", "The top edge.", ValueKinds.Number),
            Argument.Value("width", "The width.", ValueKinds.Number),
            Argument.Value("height", "The height.", ValueKinds.Number),
            Argument.Value("text", "The text, one paragraph per line.", ValueKinds.Text, required: false),
        ],
        (s, args) =>
        {
            IAutoShape added = s.Shapes!.AddAutoShape(ShapeType.Rectangle,
                (float)args.Get<double>("x"), (float)args.Get<double>("y"), (float)args.Get<double>("width"), (float)args.Get<double>("height"));
            if (args.Has("text"))
            {
                added.TextFrame!.Text = args.Get<string>("text");
            }

            return added;
        });

    private static string Id(IShape shape) => shape.UniqueId.ToString(CultureInfo.InvariantCulture);

    // The engine keeps lengths as floats; widening one to a double would show digits the float never had (28.8 as 28.799999237060547).
    private static double Points(float value) => double.Parse(value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}

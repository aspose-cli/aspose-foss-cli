using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>The shapes on a slide, named by the engine's shape id, and the shapes that can be added.</summary>
internal static class ShapeKinds
{
    /// <summary>The pictures a picture frame takes from a file.</summary>
    private static readonly Format[] Pictures =
    [
        new("png", ".png"), new("jpeg", ".jpg", ".jpeg"), new("gif", ".gif"), new("bmp", ".bmp"),
    ];

    public static ObjectKind<IShape> Shape()
    {
        ObjectKind<IShape> kind = new("shape", "A shape on a slide. Lengths are in points.");
        kind.Add(new Row<IShape, string>("type", "What the shape is: autoShape, connector, pictureFrame, table or group.", ValueKinds.Text, TypeOf));
        kind.Add(new Row<IShape, string>("name", "The shape's name.", ValueKinds.Text, s => s.Name) { Set = (s, v) => s.Name = v });
        // A placeholder that takes its position from the layout gets a whole new position when one of these is set.
        kind.Add(new Row<IShape, double>("x", "The left edge.", ValueKinds.Number, s => SlidesValues.Points(s.X)) { Set = (s, v) => s.X = (float)v });
        kind.Add(new Row<IShape, double>("y", "The top edge.", ValueKinds.Number, s => SlidesValues.Points(s.Y)) { Set = (s, v) => s.Y = (float)v });
        kind.Add(new Row<IShape, double>("width", "The width.", ValueKinds.Number, s => SlidesValues.Points(s.Width)) { Set = (s, v) => s.Width = (float)v });
        kind.Add(new Row<IShape, double>("height", "The height.", ValueKinds.Number, s => SlidesValues.Points(s.Height)) { Set = (s, v) => s.Height = (float)v });
        kind.Add(new Row<IShape, double>("rotation", "The clockwise rotation in degrees.", ValueKinds.Number, s => SlidesValues.Points(s.Rotation)) { Set = (s, v) => s.Rotation = (float)v });
        kind.Add(new Row<IShape, bool>("hidden", "Whether the shape is hidden.", ValueKinds.Boolean, s => s.Hidden) { Set = (s, v) => s.Hidden = v });
        kind.Add(new Row<IShape, string>("alternativeText", "The alternative text.", ValueKinds.Text, s => s.AlternativeText) { Set = (s, v) => s.AlternativeText = v });
        kind.Add(new Row<IGeometryShape, ShapeType>("shapeType", "The preset geometry.", ValueKinds.Enum<ShapeType>(), s => s.ShapeType));
        SlidesValues.AddFill<IShape, IGeometryShape>(kind, s => s.FillFormat);
        SlidesValues.AddLine<IShape, IGeometryShape>(kind, "line", s => s.LineFormat);
        kind.Add(new Row<IAutoShape, string>("text", "The text, one paragraph per line.", ValueKinds.Text, s => s.TextFrame!.Text)
        {
            // An auto shape without a text body has no text frame; the core then neither reads nor sets this row.
            When = s => s.TextFrame is not null,
            Set = (s, v) => s.TextFrame!.Text = v,
            Searchable = true,
        });
        kind.Add(new Row<IPictureFrame, string>("image", "The address of the picture the frame shows.", ValueKinds.Text, s => ImageKinds.AddressOf(s)!)
        {
            When = s => ImageKinds.AddressOf(s) is not null,
        });
        return kind;
    }

    // A shape's id is kept across a save and unique on its slide; its index in the collection is not stable.
    public static Locator<ISlide, IShape> Shapes() => new(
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

    public static Adder<ISlide, IShape>[] Adds() => [Rectangle(), AutoShape(), TextBox(), PictureFrame(), Table()];

    private static Adder<ISlide, IShape> Rectangle() => new(
        "shape",
        "Adds a rectangle.",
        [.. Bounds(), Argument.Value("text", "The text, one paragraph per line.", ValueKinds.Text, required: false)],
        (s, args) =>
        {
            IAutoShape added = s.Shapes!.AddAutoShape(ShapeType.Rectangle, X(args), Y(args), Width(args), Height(args));
            if (args.Has("text"))
            {
                added.TextFrame!.Text = args.Get<string>("text");
            }

            return added;
        });

    private static Adder<ISlide, IShape> AutoShape() => new(
        "autoShape",
        "Adds a shape of a common preset geometry, filled and outlined in the theme's colours.",
        [Argument.Value("shapeType", "The geometry.", CommonShapes), .. Bounds()],
        (s, args) => s.Shapes!.AddAutoShape(args.Get<ShapeType>("shapeType"), X(args), Y(args), Width(args), Height(args)));

    private static Adder<ISlide, IShape> TextBox() => new(
        "textBox",
        "Adds a text box: no fill, no line, the text centred.",
        [.. Bounds(), Argument.Value("text", "The text, one paragraph per line.", ValueKinds.Text)],
        (s, args) =>
        {
            IAutoShape added = s.Shapes!.AddAutoShape(ShapeType.Rectangle, X(args), Y(args), Width(args), Height(args), createFromTemplate: false);
            added.AddTextFrame(args.Get<string>("text"));
            return added;
        });

    private static Adder<ISlide, IShape> PictureFrame() => new(
        "pictureFrame",
        "Adds a picture from a file; the same picture added twice is stored once.",
        [Argument.File("image", "The picture file.", Pictures), .. Bounds()],
        (s, args) => s.Shapes!.AddPictureFrame(ShapeType.Rectangle, X(args), Y(args), Width(args), Height(args),
            s.Presentation!.Images.AddImage(args.Get<byte[]>("image"))));

    private static Adder<ISlide, IShape> Table() => new(
        "table",
        "Adds a table with empty cells, one column per width and one row per height.",
        [
            Argument.Value("x", "The left edge.", ValueKinds.Number),
            Argument.Value("y", "The top edge.", ValueKinds.Number),
            Argument.Value("columnWidths", "The width of each column, in points.", SlidesValues.Lengths),
            Argument.Value("rowHeights", "The height of each row, in points.", SlidesValues.Lengths),
        ],
        (s, args) => s.Shapes!.AddTable(X(args), Y(args), args.Get<double[]>("columnWidths"), args.Get<double[]>("rowHeights")));

    private static readonly ValueKind<ShapeType> CommonShapes = Subset(
        ShapeType.Rectangle, ShapeType.RoundCornerRectangle, ShapeType.Ellipse, ShapeType.Triangle, ShapeType.RightTriangle,
        ShapeType.Diamond, ShapeType.Pentagon, ShapeType.Hexagon, ShapeType.Octagon, ShapeType.Parallelogram, ShapeType.Trapezoid,
        ShapeType.Chevron, ShapeType.RightArrow, ShapeType.LeftArrow, ShapeType.UpArrow, ShapeType.DownArrow, ShapeType.LeftRightArrow,
        ShapeType.FivePointedStar, ShapeType.Heart, ShapeType.Cloud, ShapeType.Plus, ShapeType.Line);

    private static ValueKind<ShapeType> Subset(params ShapeType[] members)
    {
        string[] names = [.. members.Select(static member => member.ToString())];
        return new(
            new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(static name => (JsonNode)name)]) },
            value => value.ValueKind == JsonValueKind.String && names.Contains(value.GetString(), StringComparer.Ordinal)
                ? Enum.Parse<ShapeType>(value.GetString()!)
                : throw new FormatException($"the value is not one of {string.Join(", ", names)}"),
            static value => value.ToString());
    }

    private static Argument[] Bounds() =>
    [
        Argument.Value("x", "The left edge.", ValueKinds.Number),
        Argument.Value("y", "The top edge.", ValueKinds.Number),
        Argument.Value("width", "The width.", ValueKinds.Number),
        Argument.Value("height", "The height.", ValueKinds.Number),
    ];

    private static float X(Args args) => (float)args.Get<double>("x");

    private static float Y(Args args) => (float)args.Get<double>("y");

    private static float Width(Args args) => (float)args.Get<double>("width");

    private static float Height(Args args) => (float)args.Get<double>("height");

    private static string TypeOf(IShape shape) => shape switch
    {
        IPictureFrame => "pictureFrame",
        IConnector => "connector",
        IAutoShape => "autoShape",
        ITable => "table",
        _ => "group",
    };

    private static string Id(IShape shape) => shape.UniqueId.ToString(CultureInfo.InvariantCulture);
}

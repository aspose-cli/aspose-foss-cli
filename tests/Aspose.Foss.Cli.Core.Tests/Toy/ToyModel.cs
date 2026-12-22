using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Aspose.Foss.Cli.Core.Tests.Toy;

// A small engine object model: every shape of address and row the table language names.
public sealed class ToyDoc : IDisposable
{
    public bool Disposed { get; private set; }

    public void Dispose() => Disposed = true;

    public string Title { get; set; } = "";

    public int Version { get; set; } = 1;

    public List<Page> Pages { get; set; } = [];

    public Dictionary<string, Cell> Cells { get; set; } = [];

    public List<string> Attachments { get; set; } = [];

    // Kept on the document itself, as a real engine holds its own encryption state without putting it in the payload.
    [JsonIgnore]
    public string? Password { get; set; }
}

public sealed class Page
{
    public int Width { get; set; }

    public string Text { get; set; } = "";

    public double Margin { get; set; }

    public Align Align { get; set; }

    public List<Shape> Shapes { get; set; } = [];

    public Notes? Notes { get; set; }

    public Grid Grid { get; set; } = new();
}

[JsonPolymorphic]
[JsonDerivedType(typeof(Shape), "plain")]
[JsonDerivedType(typeof(TextShape), "text")]
[JsonDerivedType(typeof(ImageShape), "image")]
public class Shape
{
    public string Name { get; set; } = "";

    public int X { get; set; }

    public bool Framed { get; set; }

    public string Label { get; set; } = "";
}

public sealed class TextShape : Shape
{
    public string Caption { get; set; } = "";
}

public sealed class ImageShape : Shape
{
    public string Uri { get; set; } = "";
}

public enum Align
{
    Left,
    Center,
    Right,
    Justify,
}

public sealed class Notes
{
    public string Text { get; set; } = "";
}

public sealed class Cell
{
    public string Value { get; set; } = "";
}

public sealed class Grid
{
    public Dictionary<string, Cell> Cells { get; set; } = [];
}

public static class ToyFormats
{
    public static readonly Format Toy = new("toy", ".toy");

    public static readonly Format ToyX = new("toyx", ".toyx");

    public static readonly Format Bin = new("bin", ".bin");
}

public static class ToyTable
{
    public static readonly ValueKind<Align> AlignKind = ValueKinds.Enum(Align.Right, Align.Left);

    public const string ShapeNameWithSlashes = @"a/b\c";

    public const string ShapeAddressWithSlashes = @"page/1/shape/a\/b\\c";

    // Pages are keyed by position, shapes by name, cells by reference; notes have no key.
    public static DocumentTable<ToyDoc> Build() => Build(edges: false);

    // With a conditional add, the actions that remove objects or fail, and a grid on each page that is not listed but lists its cells.
    public static DocumentTable<ToyDoc> BuildWithEdges() => Build(edges: true);

    private static DocumentTable<ToyDoc> Build(bool edges)
    {
        ObjectKind<ToyDoc> document = new("document", "The toy document.");
        document.Add(new Row<ToyDoc, string>("title", "The title.", ValueKinds.Text, d => d.Title)
        {
            Set = (d, v) => d.Title = v,
            Searchable = true,
        });
        document.Add(new Row<ToyDoc, int>("version", "The format version.", ValueKinds.Integer, d => d.Version));

        ObjectKind<Page> page = new("page", "A page.");
        page.Add(new Row<Page, int>("width", "The width.", ValueKinds.Integer, p => p.Width) { Set = (p, v) => p.Width = Math.Max(v, 1) });
        page.Add(new Row<Page, double>("margin", "The margin.", ValueKinds.Number, p => p.Margin) { Set = (p, v) => p.Margin = v });
        page.Add(new Row<Page, string>("text", "The body text.", ValueKinds.Text, p => p.Text)
        {
            Set = (p, v) => p.Text = v != ToyFaults.Refused ? v : throw ToyFaults.Refuse("this text"),
            SearchWith = (p, q) => Find(p.Text, q).Select(m => new Match(m.Value, m.Index, "1 2 3 4")),
        });

        ObjectKind<Shape> shape = new("shape", "A shape on a page.");
        shape.Add(new Row<Shape, string>("name", "The name.", ValueKinds.Text, s => s.Name));
        // Like an engine member that can be set but does not take: an image keeps its position.
        shape.Add(new Row<Shape, int>("x", "The left edge.", ValueKinds.Integer, s => s.X)
        {
            Set = (s, v) =>
            {
                if (s is not ImageShape)
                {
                    s.X = v;
                }
            },
        });
        shape.Add(new Row<Shape, string>("label", "The label of a framed shape.", ValueKinds.Text, s => s.Label)
        {
            Set = (s, v) => s.Label = v,
            Searchable = true,
            When = s => s.Framed,
        });
        shape.Add(new Row<TextShape, string>("caption", "The caption of a text shape.", ValueKinds.Text, s => s.Caption)
        {
            Set = (s, v) => s.Caption = v,
            Searchable = true,
        });
        shape.Add(new Row<ImageShape, string>("uri", "The source of an image shape.", ValueKinds.Text, s => s.Uri) { Set = (s, v) => s.Uri = v });

        ObjectKind<Notes> notes = new("notes", "The notes of a page.");
        notes.Add(new Row<Notes, string>("text", "The notes text.", ValueKinds.Text, n => n.Text)
        {
            Set = (n, v) => n.Text = v,
            Searchable = true,
        });

        ObjectKind<Cell> cell = new("cell", "A cell, reached by its reference only.");
        cell.Add(new Row<Cell, string>("value", "The value.", ValueKinds.Text, c => c.Value)
        {
            Set = (c, v) => c.Value = v,
            Searchable = true,
        });

        if (edges)
        {
            // Like an engine call that takes only some members of its enumeration.
            page.Add(new Row<Page, Align>("align", "The alignment.", AlignKind, p => p.Align) { Set = (p, v) => p.Align = v });
            // Framing a shape gives it a label; unframing takes the label away.
            shape.Add(new Row<Shape, bool>("framed", "Whether the shape is framed.", ValueKinds.Boolean, s => s.Framed) { Set = (s, v) => s.Framed = v });
        }

        DocumentTable<ToyDoc> table = new(document);

        table.Place(document, page,
            new Locator<ToyDoc, Page>(
                "page",
                [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
                (d, p) => [(d.Pages.IndexOf(p) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)],
                (d, key) => int.Parse(key[0], System.Globalization.CultureInfo.InvariantCulture) is int n && n <= d.Pages.Count ? [d.Pages[n - 1]] : [])
            {
                List = d => d.Pages,
                Delete = (d, p) => d.Pages.Remove(p.Text != ToyFaults.Refused ? p : throw ToyFaults.Refuse("to delete this page")),
                Move = (d, p, to) =>
                {
                    d.Pages.Remove(p.Text != ToyFaults.Refused ? p : throw ToyFaults.Refuse("to move this page"));
                    d.Pages.Insert(to, p);
                },
            },
            new Adder<ToyDoc, Page>("page", "Appends a page.",
                [Argument.Value("width", "The width.", ValueKinds.Integer), Argument.Value("margin", "The margin.", ValueKinds.Number, required: false)],
                (d, args) =>
                {
                    Page added = new() { Width = args.Get<int>("width"), Margin = args.Has("margin") ? args.Get<double>("margin") : 0 };
                    d.Pages.Add(added);
                    return added;
                }));

        table.Place(page, shape,
            new Locator<Page, Shape>(
                "shape",
                [ValueKinds.Key("name", "^.+$")],
                (p, s) => [s.Name],
                (p, key) => p.Shapes.Where(s => s.Name == key[0]))
            {
                List = p => p.Shapes,
                Delete = (p, s) => p.Shapes.Remove(s),
            },
            new Adder<Page, Shape>("shape", "Adds a shape; with a caption it is a text shape.",
                [
                    Argument.Value("name", "The name.", ValueKinds.Text),
                    Argument.Value("caption", "The caption.", ValueKinds.Text, required: false),
                ],
                (p, args) =>
                {
                    if (args.Get<string>("name") == ToyFaults.Refused)
                    {
                        throw ToyFaults.Refuse("this shape");
                    }

                    Shape added = args.Has("caption")
                        ? new TextShape { Name = args.Get<string>("name"), Caption = args.Get<string>("caption") }
                        : new Shape { Name = args.Get<string>("name") };
                    p.Shapes.Add(added);
                    return added;
                }),
            new Adder<Page, Shape>("image", "Adds an image shape.",
                [
                    Argument.Value("name", "The name.", ValueKinds.Text),
                    Argument.Value("uri", "The source.", ValueKinds.Text),
                ],
                (p, args) =>
                {
                    ImageShape added = new() { Name = args.Get<string>("name"), Uri = args.Get<string>("uri") };
                    p.Shapes.Add(added);
                    return added;
                }));

        Locator<Page, Notes> notesLocator = new("notes", [], (p, n) => [], (p, key) => p.Notes is null ? [] : [p.Notes])
        {
            List = p => p.Notes is null ? [] : [p.Notes],
        };
        if (edges)
        {
            table.Place(page, notes, notesLocator,
                new Adder<Page, Notes>("notes", "Gives a page without notes its notes.", [Argument.Value("text", "The notes text.", ValueKinds.Text)],
                    (p, args) =>
                    {
                        Notes added = new() { Text = args.Get<string>("text") };
                        p.Notes = added;
                        return added;
                    })
                {
                    When = p => p.Notes is null,
                });
        }
        else
        {
            table.Place(page, notes, notesLocator);
        }

        table.Place(document, cell,
            new Locator<ToyDoc, Cell>(
                "cell",
                [ValueKinds.Key("ref", "^[A-Z][1-9][0-9]*$")],
                (d, c) => c.Value != ToyFaults.Refused ? [d.Cells.Single(pair => pair.Value == c).Key] : throw ToyFaults.Refuse("to name this cell"),
                (d, key) => d.Cells.TryGetValue(key[0], out Cell? found) ? [found] : []));

        if (edges)
        {
            ObjectKind<Grid> grid = new("grid", "The grid of a page, reached by its address only.");
            table.Place(page, grid, new Locator<Page, Grid>("grid", [], (p, g) => [], (p, key) => [p.Grid]));
            table.Place(grid, cell,
                new Locator<Grid, Cell>(
                    "cell",
                    [ValueKinds.Key("ref", "^[A-Z][1-9][0-9]*$")],
                    (g, c) => [g.Cells.Single(pair => pair.Value == c).Key],
                    (g, key) => g.Cells.TryGetValue(key[0], out Cell? found) ? [found] : [])
                {
                    List = g => g.Cells.Values,
                });
        }

        table.Action(new TableAction<ToyDoc>("stamp", "Appends text to a page's text.",
            [Argument.Value("text", "The text.", ValueKinds.Text), Argument.Address("target", "The page.", "page")],
            (d, args) =>
            {
                Page target = args.Get<Page>("target");
                target.Text += args.Get<string>("text");
                return new Effect(At: $"page/{d.Pages.IndexOf(target) + 1}");
            }));

        table.Action(new TableAction<ToyDoc>("count", "Counts the pages.", [],
            (d, args) => new Effect(Returned: JsonValue.Create(d.Pages.Count))));

        table.Action(new TableAction<ToyDoc>("attach", "Attaches a file's bytes.",
            [Argument.File("data", "The file.", ToyFormats.Bin)],
            (d, args) =>
            {
                byte[] bytes = args.Get<byte[]>("data");
                d.Attachments.Add(Convert.ToBase64String(bytes));
                return new Effect(Returned: JsonValue.Create(bytes.Length));
            }));

        table.Action(new TableAction<ToyDoc>("seal", "Attaches a file's bytes and sets the password.",
            [Argument.Password("key", "The variable of the new password."), Argument.File("data", "The file.", ToyFormats.Bin)],
            (d, args) =>
            {
                Secret password = args.Get<Secret>("key");
                d.Attachments.Add(Convert.ToBase64String(args.Get<byte[]>("data")));
                d.Password = password.Reveal();
                return new Effect { PasswordChanged = true, Password = password };
            }));

        table.Action(new TableAction<ToyDoc>("protect", "Sets the password.",
            [Argument.Password("password", "The variable of the new password.")],
            (d, args) =>
            {
                Secret password = args.Get<Secret>("password");
                d.Password = password.Reveal();
                return new Effect { PasswordChanged = true, Password = password };
            }));

        table.Action(new TableAction<ToyDoc>("append", "Appends the pages of another document.",
            [Argument.Document("source", "The other document.", password: "sourcePassword")],
            (d, args) =>
            {
                d.Pages.AddRange(args.Get<ToyDoc>("source").Pages);
                // Tells the test whether the password variable leaked into the handler's arguments.
                return new Effect(Returned: JsonValue.Create(args.Has("sourcePassword")));
            }));

        if (edges)
        {
            AddEdgeActions(table);
        }

        return table;
    }

    private static void AddEdgeActions(DocumentTable<ToyDoc> table)
    {
        // Reports what it removed unless told otherwise: "none" reports nothing, any other text is reported as it is.
        table.Action(new TableAction<ToyDoc>("drop", "Removes a page or a shape.",
            [Argument.Address("target", "The page or shape.", "page", "shape"), Argument.Value("report", "What to report as removed.", ValueKinds.Text, required: false)],
            (d, args) =>
            {
                string removed = Remove(d, args.Get<object>("target"));
                string[] deleted = !args.Has("report") ? [removed] : args.Get<string>("report") == "none" ? [] : [args.Get<string>("report")];
                return new Effect(Returned: JsonValue.Create(d.Pages.Count)) { Deleted = deleted };
            }));

        table.Action(new TableAction<ToyDoc>("fail", "Fails: \"cli\" or \"indexed\" with a CliError, anything else with another exception.",
            [Argument.Value("how", "How to fail.", ValueKinds.Text)],
            (d, args) => args.Get<string>("how") switch
            {
                "cli" => throw ToyFaults.Refuse("this action"),
                "indexed" => throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, ToyFaults.IndexedMessage, new JsonObject { ["index"] = ToyFaults.OwnIndex }),
                _ => throw new InvalidOperationException(ToyFaults.BrokenMessage),
            }));

        table.Action(new TableAction<ToyDoc>("unprotect", "Clears the password.", [],
            (d, _) =>
            {
                d.Password = null;
                return new Effect { PasswordChanged = true };
            }));
    }

    // Removes the object and returns the address it had, as the table writes it.
    private static string Remove(ToyDoc d, object target)
    {
        if (target is Page page)
        {
            string at = $"page/{d.Pages.IndexOf(page) + 1}";
            d.Pages.Remove(page);
            return at;
        }

        Shape shape = (Shape)target;
        Page owner = d.Pages.Single(p => p.Shapes.Contains(shape));
        string address = $"page/{d.Pages.IndexOf(owner) + 1}/shape/{shape.Name.Replace("\\", "\\\\").Replace("/", "\\/")}";
        owner.Shapes.Remove(shape);
        return address;
    }

    // document, page/1, page/1/shape/logo, page/1/shape/a\/b\\c, page/1/notes, page/2, page/2/shape/star, page/3; cell/B2 and page/1/grid/cell/A1 are not listed.
    public static ToyDoc Sample() => new()
    {
        Title = "Quarterly report",
        Version = 3,
        Pages =
        [
            new Page
            {
                Width = 100,
                Text = "Hello world",
                Shapes = [new Shape { Name = "logo", X = 1, Label = "bright logo" }, new TextShape { Name = ShapeNameWithSlashes, X = 2, Caption = "hello caption" }],
                Notes = new Notes { Text = "speaker hello" },
                Grid = new Grid { Cells = new() { ["A1"] = new Cell { Value = "hello grid" } } },
            },
            new Page { Width = 200, Text = "second", Shapes = [new Shape { Name = "star", X = 3, Framed = true, Label = "bright sky" }] },
            new Page { Width = 300, Text = "third" },
        ],
        Cells = new() { ["B2"] = new Cell { Value = "hello cell" } },
    };

    private static IEnumerable<System.Text.RegularExpressions.Match> Find(string text, Query query)
    {
        string pattern = query.Regex ? query.Text : Regex.Escape(query.Text);
        return Regex.Matches(text, pattern, query.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
    }
}

// The toy file: the document as JSON with its format and password. Like an engine that does
// not keep everything, it holds a width of at most 1000 and drops a shape named "volatile".
public static class ToyFile
{
    public const int MaxWidth = 1000;

    public const string Volatile = "volatile";

    private sealed record Content(string Format, string? Password, ToyDoc Doc);

    public static string Serialize(ToyDoc doc, Format format, string? password)
    {
        ToyDoc kept = JsonSerializer.Deserialize<ToyDoc>(JsonSerializer.Serialize(doc))!;
        foreach (Page page in kept.Pages)
        {
            page.Width = Math.Min(page.Width, MaxWidth);
            page.Shapes.RemoveAll(s => s.Name == Volatile);
        }

        return JsonSerializer.Serialize(new Content(format.Id, password, kept));
    }

    public static (ToyDoc Doc, string Format, string? Password) Deserialize(string text)
    {
        Content content = JsonSerializer.Deserialize<Content>(text)!;
        return (content.Doc, content.Format, content.Password);
    }

    public static ToyDoc RoundTrip(ToyDoc doc) => Deserialize(Serialize(doc, ToyFormats.Toy, null)).Doc;

    public static void Write(string path, ToyDoc doc, Format? format = null, string? password = null) =>
        File.WriteAllText(path, Serialize(doc, format ?? ToyFormats.Toy, password));

    public static (ToyDoc Doc, string Format, string? Password) Read(string path) => Deserialize(File.ReadAllText(path));
}

// Product handlers that refuse with a CliError, as an engine wrapper does, when they meet this value.
public static class ToyFaults
{
    public const string Refused = "refuse";

    public const string IndexedMessage = "The toy engine refuses this, at its own index.";

    public const string BrokenMessage = "The toy engine broke.";

    public const int OwnIndex = 7;

    public static CliError Refuse(string what) =>
        new(ErrorCode.FEATURE_UNSUPPORTED, Message(what), new JsonObject { ["reason"] = "toy" });

    public static string Message(string what) => $"The toy engine refuses {what}.";
}

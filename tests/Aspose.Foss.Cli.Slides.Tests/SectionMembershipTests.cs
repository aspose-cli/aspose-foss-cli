using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;
using Aspose.Slides.Foss.Drawing;

namespace Aspose.Foss.Cli.Slides.Tests;

// Deleting slides in a deck with sections: every section keeps exactly its slides, in order, minus
// the deleted ones, or the delete is refused and nothing is written. A delete that would empty a
// section is always refused. A deck that already holds an empty section takes no slide or section change.
public class SectionMembershipTests
{
    private static readonly XNamespace P14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";

    // Two layouts cover a one-slide and a several-slide section in each position.
    private static readonly int[][] Layouts = [[1, 3, 1], [3, 1, 2]];

    /// <summary>Every layout with each single slide deleted, and two pairs of deletes in both orders.</summary>
    public static TheoryData<string, string> Cases()
    {
        var cases = new TheoryData<string, string>();
        foreach (int[] sizes in Layouts)
        {
            string layout = string.Join(' ', sizes);
            int count = sizes.Sum();
            for (int slide = 1; slide <= count; slide++)
            {
                cases.Add(layout, slide.ToString(CultureInfo.InvariantCulture));
            }

            foreach ((int a, int b) in new[] { (2, count), (sizes[0] + 1, sizes[0] + 2) })
            {
                cases.Add(layout, $"{a} {b}");
                cases.Add(layout, $"{b} {a}");
            }
        }

        return cases;
    }

    /// <param name="deleted">The deleted slides by their number before the batch, in the order deleted.</param>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Deleting_slides_keeps_every_section_s_other_slides_in_order_or_is_refused_writing_nothing(string layout, string deleted)
    {
        using var workspace = new Workspace();
        int[] sizes = [.. layout.Split(' ').Select(size => int.Parse(size, CultureInfo.InvariantCulture))];
        string deck = MakeSectioned(workspace.PathOf("deck.pptx"), sizes);
        string output = workspace.PathOf("out.pptx");
        int[] gone = [.. deleted.Split(' ').Select(slide => int.Parse(slide, CultureInfo.InvariantCulture))];
        string[] expected = [.. Membership(deck).Select(section =>
            $"{section.Split(':')[0]}:{string.Join(' ', section.Split(':')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(name => !gone.Contains(int.Parse(name[1..], CultureInfo.InvariantCulture))))}")];
        // Each delete names the slide by where it is when the delete runs.
        string ops = string.Join(", ", gone.Select((slide, i) => $$$"""{"delete": "slide/{{{slide - gone[..i].Count(earlier => earlier < slide)}}}"}"""));

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", $$$"""{"ops": [{{{ops}}}]}""", "--out", output);

        if (expected.Any(section => section.EndsWith(':')))
        {
            Assert.True(run.ExitCode == 6 && (string?)run.Error["code"] == "FEATURE_UNSUPPORTED", $"emptying a section must be refused; {run}");
        }

        if (run.ExitCode != 0)
        {
            Expect.Failure(run, "FEATURE_UNSUPPORTED", 6);
            Assert.Contains("section", (string?)run.Error["message"], StringComparison.Ordinal);
            Assert.False(File.Exists(output));
            return;
        }

        Assert.Equal(expected, Membership(output));
        using Presentation saved = Deck.Open(output);
        Assert.Equal(expected, saved.Sections.Select(section => $"{section.Name}:{string.Join(' ', section.GetSlidesListOfSection().Select(slide => slide.Name))}"));
        string[] names = [.. saved.Slides.Select(slide => slide.Name)];
        Assert.Equal(
            saved.Sections.Select(section => ($"slide/{Array.IndexOf(names, section.GetSlidesListOfSection()[0].Name) + 1}", section.GetSlidesListOfSection().Count)),
            Slides.Objects(Expect.Success(Slides.Run("slides", "read", output, "--kind", "section")))
                .Select(item => ((string)item["props"]!["firstSlide"]!, (int)item["props"]!["slideCount"]!)));
    }

    [Fact]
    public void Deleting_a_section_and_then_its_first_slide_in_one_batch_works()
    {
        using var workspace = new Workspace();
        string deck = MakeSectioned(workspace.PathOf("deck.pptx"), [3, 2, 1]);
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, """{"ops": [{"delete": "section/2"}, {"delete": "slide/4"}]}""");

        Assert.Equal(["A:S1 S2 S3 S5", "C:S6"], Membership(output));
    }

    public static TheoryData<int> EmptyAt => [0, 1];

    [Theory]
    [MemberData(nameof(EmptyAt))]
    public void With_an_empty_section_slide_and_section_changes_are_unsupported_and_write_nothing(int empty)
    {
        using var workspace = new Workspace();
        string deck = MakeWithEmptySection(workspace.PathOf("deck.pptx"), empty);

        foreach (string ops in new[]
        {
            """{"ops": [{"delete": "slide/4"}]}""",
            """{"ops": [{"add": "section", "in": "presentation", "args": {"name": "New", "slide": "slide/4"}}]}""",
            """{"ops": [{"set": "section/1", "props": {"name": "Renamed"}}]}""",
            """{"ops": [{"delete": "section/3"}]}""",
        })
        {
            JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), ops, "FEATURE_UNSUPPORTED", 6);
            Assert.Contains("PowerPoint", (string?)error["message"], StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(EmptyAt))]
    public void With_an_empty_section_sections_read_without_their_slides(int empty)
    {
        using var workspace = new Workspace();
        string deck = MakeWithEmptySection(workspace.PathOf("deck.pptx"), empty);

        JsonObject[] sections = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--kind", "section")));

        Assert.Equal(3, sections.Length);
        Assert.All(sections, section => Assert.Equal(["name"], section["props"]!.AsObject().Select(row => row.Key)));
    }

    [Theory]
    [InlineData(0, """{"set": "slide/1/shape/2", "props": {"text": "Changed"}}""")]
    [InlineData(1, """{"set": "presentation", "props": {"title": "Changed"}}""")]
    [InlineData(0, """{"set": "slide/1/notes", "props": {"text": "Changed"}}""")]
    [InlineData(1, """{"set": "slide/2/comment/1", "props": {"text": "Changed"}}""")]
    public void With_an_empty_section_an_edit_that_leaves_slides_and_sections_alone_keeps_the_section_list(int empty, string op)
    {
        using var workspace = new Workspace();
        string deck = MakeWithEmptySection(workspace.PathOf("deck.pptx"), empty);
        string output = workspace.PathOf("out.pptx");

        Slides.Edit(deck, output, $$$"""{"ops": [{{{op}}}]}""");

        Assert.Equal(SectionIds(deck), SectionIds(output));
    }

    /// <summary>Slides S1, S2, … with sections A, B, C… of these sizes, in order.</summary>
    private static string MakeSectioned(string path, int[] sizes) => Deck.Build(path, presentation =>
    {
        ISlide[] slides = [.. Enumerable.Range(1, sizes.Sum()).Select(n => Deck.AddSlide(presentation, $"S{n}"))];
        for (int i = 0, start = 0; i < sizes.Length; start += sizes[i], i++)
        {
            presentation.Sections.AddSection(((char)('A' + i)).ToString(), slides[start]);
        }
    });

    /// <summary>
    /// Slides S1 to S4, each with a box, S1 with notes and S2 with a comment, in sections A (S1, S2) and
    /// B (S3, S4), and an empty section E first or between them. The engine cannot make an empty
    /// section, so it is written into the package.
    /// </summary>
    private static string MakeWithEmptySection(string path, int at)
    {
        Deck.Build(path, presentation =>
        {
            ISlide[] slides = [.. Enumerable.Range(1, 4).Select(n => Deck.AddSlide(presentation, $"S{n}"))];
            foreach (ISlide slide in slides)
            {
                slide.Shapes!.AddAutoShape(ShapeType.Rectangle, 10, 10, 100, 50).AddTextFrame("Box");
            }

            slides[0].NotesSlideManager.AddNotesSlide().NotesTextFrame.Text = "Notes";
            presentation.CommentAuthors.AddAuthor("Ann", "A").Comments.AddComment("Note", slides[1], new PointF(1, 1), new DateTime(2026, 1, 1));
            presentation.Sections.AddSection("A", slides[0]);
            presentation.Sections.AddSection("B", slides[2]);
        });
        Deck.ChangePart(path, "ppt/presentation.xml", part => part.Descendants(P14 + "section").ElementAt(at).AddBeforeSelf(
            new XElement(P14 + "section", new XAttribute("name", "E"), new XAttribute("id", "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}"),
                new XElement(P14 + "sldIdLst"))));
        Assert.Equal(at == 0 ? ["E:", "A:S1 S2", "B:S3 S4"] : ["A:S1 S2", "E:", "B:S3 S4"], Membership(path));
        return path;
    }

    /// <summary>The section list in the package, each as its name and its member slide ids.</summary>
    private static string[] SectionIds(string path) => [.. Deck.ReadPart(path, "ppt/presentation.xml").Descendants(P14 + "section").Select(section =>
        $"{section.Attribute("name")!.Value}:{string.Join(' ', section.Descendants(P14 + "sldId").Select(id => id.Attribute("id")!.Value))}")];

    /// <summary>
    /// The section list in the package, each as its name and its member slides' names: a slide id is
    /// matched to the slide at the same position of the package's slide list, which is the engine's order.
    /// </summary>
    private static string[] Membership(string path)
    {
        XElement presentation = Deck.ReadPart(path, "ppt/presentation.xml").Root!;
        string[] ids = [.. presentation.Element(Deck.P + "sldIdLst")!.Elements(Deck.P + "sldId").Select(id => id.Attribute("id")!.Value)];
        string[] names;
        using (Presentation opened = Deck.Open(path))
        {
            names = [.. opened.Slides.Select(slide => slide.Name)];
        }

        return [.. presentation.Descendants(P14 + "section").Select(section =>
            $"{section.Attribute("name")!.Value}:{string.Join(' ', section.Descendants(P14 + "sldId").Select(id => names[Array.IndexOf(ids, id.Attribute("id")!.Value)]))}")];
    }
}

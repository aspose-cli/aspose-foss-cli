using System.Xml.Linq;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// No command follows what a presentation refers to: linked pictures, hyperlinks and other external
// relationships, each pointed at a web address, a file beside the deck, a file outside its directory
// and, on Windows, a UNC path. Run through the real executable, in its own process.
public class CanaryTests
{
    private const string ImageType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image";
    private const string HyperlinkType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink";
    private const string OleType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/oleObject";

    [Fact]
    public void No_command_follows_what_the_presentation_refers_to()
    {
        using var workspace = new Workspace();
        using var canaries = new Canaries(workspace.Root, "canary.png");
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string title = Deck.At(deck, 0, "Title");
        string[] targets =
        [
            canaries.Url, "canary.png", canaries.Sibling, new Uri(canaries.Outside).AbsoluteUri, canaries.Outside,
            .. canaries.Unc is null ? Array.Empty<string>() : [canaries.Unc, new Uri(canaries.Unc).AbsoluteUri],
        ];
        Plant(deck, targets);
        canaries.AssertUntouched();

        string[][] commands =
        [
            ["slides", "read", deck, "--limit", "500"],
            ["slides", "search", deck, "--pattern", "e"],
            ["slides", "edit", deck, "--ops", $$$"""{"ops": [{"set": "{{{title}}}", "props": {"name": "Edited"}}]}""", "--out", workspace.PathOf("edited.pptx")],
            ["slides", "convert", deck, "--to", "pptx", "--out", workspace.PathOf("converted.pptx")],
            ["slides", "convert", deck, "--to", "ppsx", "--out", workspace.PathOf("converted.ppsx")],
            ["slides", "convert", deck, "--to", "potx", "--out", workspace.PathOf("converted.potx")],
            ["slides", "extract", deck, "--what", "images", "--out-dir", workspace.PathOf("images")],
        ];

        foreach (string[] command in commands)
        {
            CliRun run = RealCli.Run(command);
            Assert.True(run.ExitCode == 0, $"{command[1]}: {run}");
            // The planted pictures are in what the engine reads, so the references were seen, not skipped.
            Assert.True(command[1] != "read" || run.Stdout.Contains("Linked 901", StringComparison.Ordinal), run.Stdout);
        }

        canaries.AssertUntouched();
    }

    /// <summary>
    /// On the first slide, a picture linked to each target and a hyperlink on a shape to each target;
    /// on the slide and on the presentation, an OLE relationship to each target that nothing refers to.
    /// </summary>
    private static void Plant(string deck, string[] targets)
    {
        const string slide = "ppt/slides/slide1.xml";
        string[] pictures = [.. targets.Select(target => Deck.AddRelationship(deck, slide, ImageType, target, external: true))];
        string[] links = [.. targets.Select(target => Deck.AddRelationship(deck, slide, HyperlinkType, target, external: true))];
        foreach (string target in targets)
        {
            Deck.AddRelationship(deck, slide, OleType, target, external: true);
            Deck.AddRelationship(deck, "ppt/presentation.xml", OleType, target, external: true);
        }

        Deck.ChangePart(deck, slide, part =>
        {
            XElement tree = part.Descendants(Deck.P + "spTree").Single();
            int id = 900;
            foreach ((string picture, string link) in pictures.Zip(links))
            {
                id++;
                tree.Add(new XElement(Deck.P + "pic",
                    new XElement(Deck.P + "nvPicPr",
                        new XElement(Deck.P + "cNvPr", new XAttribute("id", id), new XAttribute("name", $"Linked {id}"),
                            new XElement(Deck.A + "hlinkClick", new XAttribute(Deck.R + "id", link))),
                        new XElement(Deck.P + "cNvPicPr"),
                        new XElement(Deck.P + "nvPr")),
                    new XElement(Deck.P + "blipFill",
                        new XElement(Deck.A + "blip", new XAttribute(Deck.R + "link", picture)),
                        new XElement(Deck.A + "stretch", new XElement(Deck.A + "fillRect"))),
                    new XElement(Deck.P + "spPr",
                        new XElement(Deck.A + "xfrm",
                            new XElement(Deck.A + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                            new XElement(Deck.A + "ext", new XAttribute("cx", Deck.EmuPerPoint * 10), new XAttribute("cy", Deck.EmuPerPoint * 10))),
                        new XElement(Deck.A + "prstGeom", new XAttribute("prst", "rect"), new XElement(Deck.A + "avLst")))));
            }
        });
    }
}

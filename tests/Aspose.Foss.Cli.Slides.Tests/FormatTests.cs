using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class FormatTests
{
    [Theory]
    [MemberData(nameof(CreateTests.Formats), MemberType = typeof(CreateTests))]
    public void An_edit_writes_the_format_of_its_input(string format, string contentType)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck." + format));
        string output = workspace.PathOf("out." + format);

        JsonObject result = Slides.Edit(deck, output, """{"ops": [{"set": "slide/1", "props": {"name": "Edited"}}]}""");

        Assert.Equal(format, (string?)result["format"]);
        Assert.Equal(contentType, Deck.MainContentType(output));
        using Presentation saved = Deck.Open(output);
        Assert.Equal("Edited", saved.Slides[0].Name);
    }

    [Fact]
    public void An_out_with_another_format_s_extension_is_refused_and_nothing_is_written()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.ppsx");

        CliRun run = Slides.Run("slides", "edit", deck, "--ops", """{"ops": [{"set": "slide/1", "props": {"name": "Edited"}}]}""", "--out", output);

        Expect.Failure(run, "FORMAT_UNSUPPORTED", 6);
        Assert.False(File.Exists(output));
    }

    public static TheoryData<string> Commands => ["read", "search", "edit", "convert", "extract"];

    // Plain text, and a workbook package renamed to .pptx, which the engine would open as an empty presentation.
    [Theory]
    [MemberData(nameof(Commands))]
    public void A_file_that_is_not_a_presentation_is_file_corrupt_for_every_command_and_nothing_is_published(string command)
    {
        using var workspace = new Workspace();
        string text = workspace.Write("notes.pptx", "These are plain notes, not a presentation.");
        string workbook = MakeWorkbook(workspace.PathOf("book.pptx"));

        foreach (string file in new[] { text, workbook })
        {
            string output = workspace.PathOf(command == "extract" ? "images" : "out.pptx");
            string[] args = command switch
            {
                "read" => ["slides", "read", file],
                "search" => ["slides", "search", file, "--pattern", "a"],
                "edit" => ["slides", "edit", file, "--ops", """{"ops": [{"set": "presentation", "props": {"title": "T"}}]}""", "--out", output],
                "convert" => ["slides", "convert", file, "--to", "pptx", "--out", output],
                _ => ["slides", "extract", file, "--what", "images", "--out-dir", output],
            };

            Expect.Failure(Slides.Run(args), "FILE_CORRUPT", 3);
            Assert.False(Path.Exists(output), $"{command} published {output}");
        }
    }

    [Fact]
    public void A_deck_without_slides_still_opens()
    {
        using var workspace = new Workspace();
        string deck = Deck.Build(workspace.PathOf("empty.pptx"), _ => { });

        JsonObject result = Expect.Success(Slides.Run("slides", "read", deck));

        Assert.Equal(0, (int)Slides.Objects(result)[0]["props"]!["slideCount"]!);
        Expect.Success(Slides.Run("slides", "convert", deck, "--to", "potx", "--out", workspace.PathOf("empty.potx")));
    }

    /// <summary>The smallest spreadsheet package: content types, a root relationship and a workbook with one sheet.</summary>
    private static string MakeWorkbook(string path)
    {
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        void Put(string name, string xml)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(xml);
        }

        Put("[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>
            """);
        Put("_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
            """);
        Put("xl/workbook.xml", """
            <?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Sheet1" sheetId="1" r:id="rId1"/></sheets></workbook>
            """);
        Put("xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>
            """);
        Put("xl/worksheets/sheet1.xml", """
            <?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData/></worksheet>
            """);
        return path;
    }
}

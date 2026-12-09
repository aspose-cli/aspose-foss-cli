using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The toy engine can tell the format a file holds: a file named .toy here may hold a toyx document.
public sealed class ExtensionFormatTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("aspose-foss-core-tests-").FullName;

    private readonly ToyEngine engine = new();

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private string Stage => Directory.CreateDirectory(Path.Combine(dir, "stage")).FullName;

    private string Write(string name, ToyDoc doc, bool toyx)
    {
        string path = Path.Combine(dir, name);
        ToyFile.Write(path, doc, toyx ? ToyFormats.ToyX : ToyFormats.Toy);
        return path;
    }

    private object Run(CommandSpec command, Dictionary<string, object?> values, string? fileName = null) =>
        command.Run(new Call(new Args(values), fileName is null ? null : Stage, fileName, new FakeInputs(), _ => { }));

    [Fact]
    public void A_read_takes_the_format_from_the_extension()
    {
        string input = Write("input.toy", ToyTable.Sample(), toyx: true);

        ReadResult result = (ReadResult)Run(TableCommands.Read(engine.Access()), new() { ["file"] = input, ["limit"] = 50 });

        Assert.Equal("toy", result.Format);
    }

    [Theory]
    [InlineData("input")]
    [InlineData("source")]
    public void An_edit_takes_each_document_s_format_from_its_extension_and_writes_the_input_s(string holdsToyx)
    {
        string input = Write("input.toy", ToyTable.Sample(), holdsToyx == "input");
        string source = Write("source.toy", new ToyDoc { Pages = [new Page { Width = 9, Text = "appended" }] }, holdsToyx == "source");

        EditResult result = (EditResult)Run(TableCommands.Edit(engine.Access()),
            new() { ["file"] = input, ["ops"] = Json.Parse($$"""{"ops": [{"do": "append", "args": {"source": "{{Json.PathIn(source)}}"} }]}""") },
            "out.toy");

        Assert.Equal("toy", result.Format);
        (ToyDoc saved, string format, _) = ToyFile.Read(Path.Combine(Stage, "out.toy"));
        Assert.Equal("toy", format);
        Assert.Equal("appended", saved.Pages[^1].Text);
    }
}

using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ImageTests
{
    /// <summary>One picture of each format the contract names for adding, with the extension the contract writes it with.</summary>
    private static readonly (string File, byte[] Bytes, string ContentType, string Extension)[] Sources =
    [
        ("a.png", Png.Red(4, 3), "image/png", ".png"),
        ("b.jpg", Pictures.Jpeg(16, 8), "image/jpeg", ".jpg"),
        ("c.gif", Pictures.Gif(), "image/gif", ".gif"),
        ("d.bmp", Pictures.Bmp(5, 2), "image/bmp", ".bmp"),
    ];

    [Fact]
    [Covers("add pictureFrame in slide")]
    public void Adding_picture_frames_stores_each_picture_s_bytes_once_however_often_it_is_added()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string[] files = [.. Sources.Select(source => Write(workspace, source.File, source.Bytes))];
        string ops = string.Join(", ", files.Append(files[0]).Select((file, i) =>
            new JsonObject { ["add"] = "pictureFrame", ["in"] = "slide/3", ["args"] = new JsonObject { ["image"] = file, ["x"] = 10 + 60 * i, ["y"] = 20, ["width"] = 50, ["height"] = 40 } }.ToJsonString()));

        JsonObject result = Slides.Edit(deck, output, $$$"""{"ops": [{{{ops}}}]}""");

        Assert.Equal(["image/1", "image/2", "image/3", "image/4", "image/1"], Enumerable.Range(0, 5).Select(i => (string?)Slides.Now(result, i)["image"]));
        using Presentation saved = Deck.Open(output);
        IPictureFrame[] frames = [.. Deck.Shapes(saved.Slides[2]).Cast<IPictureFrame>()];
        Assert.Equal(Sources.Select(source => source.Bytes).Append(Sources[0].Bytes), frames.Select(frame => frame.PictureFormat!.Picture.Image!.BinaryData));
        Assert.Equal([10f, 20f, 50f, 40f], [frames[0].X, frames[0].Y, frames[0].Width, frames[0].Height]);
        Assert.Equal(4, saved.Images.Count);
        Assert.Equal(4, Deck.PartNames(output).Count(name => name.StartsWith("ppt/media/", StringComparison.Ordinal)));
    }

    [Fact]
    public void Images_and_extract_are_one_sequence_of_the_pictures_bytes_leaving_out_media_that_is_no_image()
    {
        using var workspace = new Workspace();
        string deck = MakeGallery(workspace.PathOf("deck.pptx"));
        string directory = workspace.PathOf("images");

        JsonObject result = Expect.Success(Slides.Run("slides", "extract", deck, "--what", "images", "--out-dir", directory));
        JsonObject[] images = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--kind", "image")));

        string[] names = [.. Sources.Select((source, i) => $"image-{i + 1}{source.Extension}")];
        string[] ats = [.. Sources.Select((_, i) => $"image/{i + 1}")];
        Assert.Equal("images", (string?)result["what"]);
        Assert.Equal(names.Zip(ats), result["items"]!.AsArray().Select(item => ((string)item!["file"]!, (string)item["at"]!)));
        Assert.Equal(names.Select(name => Path.Combine(directory, name)), result["outputs"]!.AsArray().Select(output => (string?)output!["path"]));
        Assert.Equal(names, Directory.GetFiles(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(Sources.Select(source => source.Bytes), names.Select(name => File.ReadAllBytes(Path.Combine(directory, name))));
        Assert.Equal(ats, images.Select(image => (string?)image["at"]));
        Assert.Equal(Sources.Select(source => (source.ContentType, source.Bytes.Length)),
            images.Select(image => ((string)image["props"]!["contentType"]!, (int)image["props"]!["sizeBytes"]!)));
        Assert.Equal([(4, 3), (16, 8), (1, 1), (5, 2)], images.Select(image => ((int)image["props"]!["width"]!, (int)image["props"]!["height"]!)));
    }

    [Fact]
    public void A_picture_frame_s_image_is_the_address_of_its_picture()
    {
        using var workspace = new Workspace();
        string deck = MakeGallery(workspace.PathOf("deck.pptx"));

        JsonObject[] shapes = Slides.Objects(Expect.Success(Slides.Run("slides", "read", deck, "--kind", "shape")));

        Assert.Equal(["image/4", "image/3", "image/2", "image/1"], shapes.Select(shape => (string?)shape["props"]!["image"]));
    }

    [Fact]
    public void Extracting_from_a_deck_without_pictures_publishes_an_empty_directory()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string directory = workspace.PathOf("images");

        JsonObject result = Expect.Success(Slides.Run("slides", "extract", deck, "--what", "images", "--out-dir", directory));

        Assert.Empty(result["items"]!.AsArray());
        Assert.Empty(result["outputs"]!.AsArray());
        Assert.Empty(Directory.GetFileSystemEntries(directory));
    }

    [Theory]
    [InlineData("--what", "media", "OPTION_INVALID", 2)]
    [InlineData("--out", "out.png", "USAGE_ERROR", 2)]
    public void Extract_refuses_what_it_does_not_offer(string option, string value, string code, int exitCode)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string[] args = option == "--what"
            ? ["slides", "extract", deck, "--what", value, "--out-dir", workspace.PathOf("images")]
            : ["slides", "extract", deck, "--what", "images", "--out", workspace.PathOf(value)];

        JsonObject error = Expect.Failure(Slides.Run(args), code, exitCode);

        Assert.Equal(option == "--what" ? value : "--out", (string?)error["details"]!["requested"]);
        Assert.False(Directory.Exists(workspace.PathOf("images")));
    }

    [Fact]
    public void Adding_a_picture_frame_with_non_image_bytes_returns_file_corrupt_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string fake = Write(workspace, "fake.png", "not actually a png"u8.ToArray());
        string ops = new JsonObject
        {
            ["ops"] = new JsonArray(new JsonObject
            {
                ["add"] = "pictureFrame",
                ["in"] = "slide/3",
                ["args"] = new JsonObject { ["image"] = fake, ["x"] = 10, ["y"] = 20, ["width"] = 50, ["height"] = 40 },
            }),
        }.ToJsonString();

        Slides.Refused(deck, workspace.PathOf("out.pptx"), ops, "FILE_CORRUPT", 3);
    }

    /// <summary>
    /// One slide with a picture frame of each source in reverse order, so that the frames' order is not
    /// the pictures', and a video part that sorts before every picture in ppt/media.
    /// </summary>
    private static string MakeGallery(string path)
    {
        Deck.Build(path, presentation =>
        {
            IPPImage[] images = [.. Sources.Select(source => presentation.Images.AddImage(source.Bytes))];
            ISlide slide = Deck.AddSlide(presentation, "Gallery");
            for (int i = images.Length - 1; i >= 0; i--)
            {
                slide.Shapes!.AddPictureFrame(ShapeType.Rectangle, 10 + 60 * i, 10, 50, 50, images[i]);
            }
        });
        Deck.AddPart(path, "ppt/media/clip0.mp4", [0x00, 0x00, 0x00, 0x18, .. "ftypmp42"u8, 0, 0, 0, 0], "video/mp4");
        return path;
    }

    private static string Write(Workspace workspace, string name, byte[] bytes)
    {
        string path = workspace.PathOf(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}

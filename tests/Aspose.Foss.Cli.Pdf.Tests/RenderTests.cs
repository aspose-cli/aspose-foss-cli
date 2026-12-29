using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class RenderTests
{
    [Fact]
    public void Render_writes_one_png_per_page_named_by_its_page_number()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta", "Gamma");
        string pages = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--out-dir", pages));

        Assert.Equal("png", (string?)result["format"]);
        Assert.Equal([1, 2, 3], result["pages"]!.AsArray().Select(page => (int)page!));
        string[] expected = [.. new[] { 1, 2, 3 }.Select(number => Path.Combine(pages, $"page-{number}.png"))];
        Assert.Equal(expected, result["outputs"]!.AsArray().Select(item => (string)item!["path"]!));
        Assert.Equal(expected, Directory.GetFiles(pages).Order(StringComparer.Ordinal));
        Assert.All(expected, path => Engine.PngSize(path));
    }

    [Theory]
    [InlineData(72)]
    [InlineData(144)]
    public void A_png_page_has_the_pixel_size_of_the_page_at_the_dpi(int dpi)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha", 300, 400)]);
        string pages = workspace.PathOf("pages");

        Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--dpi", dpi.ToString(System.Globalization.CultureInfo.InvariantCulture), "--out-dir", pages));

        (int width, int height) = Engine.PngSize(Path.Combine(pages, "page-1.png"));
        Assert.InRange(width, (300 * dpi / 72) - 1, (300 * dpi / 72) + 1);
        Assert.InRange(height, (400 * dpi / 72) - 1, (400 * dpi / 72) + 1);
    }

    [Fact]
    public void Without_dpi_a_page_is_rendered_at_150()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha", 288, 432)]);
        string pages = workspace.PathOf("pages");

        Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--out-dir", pages));

        (int width, int height) = Engine.PngSize(Path.Combine(pages, "page-1.png"));
        Assert.InRange(width, 599, 601);
        Assert.InRange(height, 899, 901);
    }

    [Fact]
    public void Render_to_jpeg_writes_jpeg_files_named_page_N_jpg()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha", 300, 400), new PageSpec("Beta", 300, 400)]);
        string pages = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Cli.Run("pdf", "render", file, "--to", "jpeg", "--dpi", "72", "--out-dir", pages));

        Assert.Equal("jpeg", (string?)result["format"]);
        string[] expected = [Path.Combine(pages, "page-1.jpg"), Path.Combine(pages, "page-2.jpg")];
        Assert.Equal(expected, Directory.GetFiles(pages).Order(StringComparer.Ordinal));
        Assert.All(expected, path =>
        {
            (int width, int height) = Engine.JpegSize(path);
            Assert.InRange(width, 299, 301);
            Assert.InRange(height, 399, 401);
        });
    }

    [Fact]
    public void Render_pages_renders_only_the_listed_pages()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three", "Four", "Five");
        string pages = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--pages", "1-2,4", "--out-dir", pages));

        Assert.Equal([1, 2, 4], result["pages"]!.AsArray().Select(page => (int)page!));
        Assert.Equal(
            [Path.Combine(pages, "page-1.png"), Path.Combine(pages, "page-2.png"), Path.Combine(pages, "page-4.png")],
            Directory.GetFiles(pages).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Render_reports_the_pages_ascending_and_once_each()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three", "Four");
        string pages = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--pages", "4,1-2,2", "--out-dir", pages));

        Assert.Equal([1, 2, 4], result["pages"]!.AsArray().Select(page => (int)page!));
        Assert.Equal(3, Directory.GetFiles(pages).Length);
    }

    [Fact]
    public void A_page_out_of_range_is_PAGE_NOT_FOUND_naming_the_first_missing_page_and_the_available_range()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three");
        string pages = workspace.PathOf("pages");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--pages", "2-5", "--out-dir", pages), "PAGE_NOT_FOUND", 4);

        Assert.Equal("4", (string?)error["details"]!["requested"]);
        Assert.Equal(["1", "2", "3"], Expect.Strings(error["details"]!["available"]));
        Assert.False(Directory.Exists(pages));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1-x")]
    [InlineData("3-1")]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("01-02")]
    [InlineData("1,,2")]
    [InlineData("1;2")]
    public void A_malformed_pages_value_is_OPTION_INVALID(string value)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two");
        string pages = workspace.PathOf("pages");

        Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--pages", value, "--out-dir", pages), "OPTION_INVALID", 2);
        Assert.False(Directory.Exists(pages));
    }

    [Theory]
    [InlineData("2147483648", "2147483648")]
    [InlineData("1-99999999999999999999", null)]
    public void A_page_number_of_any_length_out_of_range_is_PAGE_NOT_FOUND(string value, string? requested)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three");
        string pages = workspace.PathOf("pages");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--pages", value, "--out-dir", pages), "PAGE_NOT_FOUND", 4);

        Assert.Equal(["1", "2", "3"], Expect.Strings(error["details"]!["available"]));
        if (requested is not null)
        {
            Assert.Equal(requested, (string?)error["details"]!["requested"]);
        }

        Assert.False(Directory.Exists(pages));
    }

    [Fact]
    public void A_range_whose_long_start_exceeds_its_end_is_OPTION_INVALID()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three");
        string pages = workspace.PathOf("pages");

        Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--pages", "99999999999999999999-1", "--out-dir", pages), "OPTION_INVALID", 2);
        Assert.False(Directory.Exists(pages));
    }

    [Theory]
    [InlineData("5,bad")]
    [InlineData("bad,5")]
    public void A_malformed_part_is_OPTION_INVALID_even_beside_a_page_out_of_range(string value)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three");
        string pages = workspace.PathOf("pages");

        Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--pages", value, "--out-dir", pages), "OPTION_INVALID", 2);
        Assert.False(Directory.Exists(pages));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("71")]
    [InlineData("601")]
    public void A_dpi_outside_72_to_600_is_OPTION_INVALID(string dpi)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One");

        Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--dpi", dpi, "--out-dir", workspace.PathOf("pages")), "OPTION_INVALID", 2);
    }

    [Fact]
    public void Render_to_a_format_it_lacks_is_FORMAT_UNSUPPORTED_naming_png_and_jpeg()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "render", file, "--to", "gif", "--out-dir", workspace.PathOf("pages")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(["jpeg", "png"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Render_into_a_directory_that_exists_is_OUTPUT_EXISTS_and_leaves_it_untouched()
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("in.pdf"), "One");
        string pages = Directory.CreateDirectory(workspace.PathOf("pages")).FullName;

        Expect.Failure(Cli.Run("pdf", "render", file, "--to", "png", "--out-dir", pages), "OUTPUT_EXISTS", 5);
        Assert.Empty(Directory.GetFileSystemEntries(pages));
    }
}

using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

/// <summary>Documents written by hand in PDF syntax, where a test must know their exact bytes or refer outside them.</summary>
internal static class Samples
{
    private const string Font = "/Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>";

    /// <summary>Page 1 draws a 4 x 3 picture twice, page 2 a 2 x 2 picture once.</summary>
    public static string Pictures(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im1 5 0 R >> >> /Contents 6 0 R >>")
        .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im2 7 0 R >> >> /Contents 8 0 R >>")
        .Stream(5, "/Type /XObject /Subtype /Image /Width 4 /Height 3 /ColorSpace /DeviceRGB /BitsPerComponent 8", Pixels(4 * 3, 1))
        .Stream(6, "", "q 100 0 0 75 72 600 cm /Im1 Do Q q 40 0 0 30 300 600 cm /Im1 Do Q")
        .Stream(7, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8", Pixels(2 * 2, 2))
        .Stream(8, "", "q 50 0 0 50 72 600 cm /Im2 Do Q")
        .Save(path);

    /// <summary>
    /// Page 1 shows a picture of incompressible bytes, so that a file holding it is at least
    /// <see cref="NoiseBytes"/> long; page 2 shows only text.
    /// </summary>
    public static string Noise(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im1 5 0 R >> >> /Contents 6 0 R >>")
        .Object(4, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 7 0 R >>")
        .Stream(5, "/Type /XObject /Subtype /Image /Width 300 /Height 300 /ColorSpace /DeviceRGB /BitsPerComponent 8", NoiseData)
        .Stream(6, "", "q 300 0 0 300 72 400 cm /Im1 Do Q")
        .Stream(7, "", "BT /F1 12 Tf 72 700 Td (Only text) Tj ET")
        .Save(path);

    public const int NoiseBytes = 300 * 300 * 3;

    public static readonly byte[] NoiseData = new Random(4711).GetItems<byte>([.. Enumerable.Range(0, 256).Select(value => (byte)value)], NoiseBytes);

    /// <summary>
    /// One page and these embedded files, named exactly as given: the engine's own API would strip a
    /// path from a name, and a test needs names that try to escape the output directory.
    /// </summary>
    public static string Attachments(string path, params (string Name, byte[] Bytes)[] files)
    {
        var pdf = new RawPdf()
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>");
        var names = new List<string>();
        for (int index = 0; index < files.Length; index++)
        {
            (string name, byte[] bytes) = files[index];
            int spec = 10 + (2 * index);
            pdf.Object(spec, $"<< /Type /Filespec /F {RawPdf.Literal(name)} /UF {RawPdf.Literal(name)} /EF << /F {spec + 1} 0 R >> >>")
                .Stream(spec + 1, $"/Type /EmbeddedFile /Params << /Size {bytes.Length} >>", bytes);
            // Keys in file order, so that the name tree lists the files in the order given.
            names.Add($"({index:D3}) {spec} 0 R");
        }

        return pdf.Object(1, $"<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [{string.Join(' ', names)}] >> >> >>").Save(path);
    }

    /// <summary>One page with a drop-down "city" offering "Paris" and "東京", the second written in UTF-16, which the engine's API would store as question marks.</summary>
    public static string CityDropDown(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R] >>")
        .Object(4, $"<< /Type /Annot /Subtype /Widget /FT /Ch /Ff 131072 /T (city) /Rect [72 420 272 440] /P 3 0 R /DA (/Helv 12 Tf 0 g) /Opt [(Paris) <FEFF{Convert.ToHexString(System.Text.Encoding.BigEndianUnicode.GetBytes("東京"))}>] /V (Paris) >>")
        .Save(path);

    public const string SecretText = "TOPSECRET-4711";

    /// <summary>One page with the secret line at 72, 700 and a public line at 72, 600, in a standard font and an uncompressed stream.</summary>
    public static string Secret(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 4 0 R >>")
        .Stream(4, "", $"BT /F1 12 Tf 72 700 Td ({SecretText}) Tj ET BT /F1 12 Tf 72 600 Td (Public line) Tj ET")
        .Save(path);

    /// <summary>
    /// One page whose every way out points at a canary: a GoToR link and a Launch link to each file
    /// canary, a URI link and an open action to the web canary, a file attachment annotation and an
    /// embedded-files entry that only name the file, and a picture whose data is that external file.
    /// </summary>
    public static string Referencing(string path, Canaries canaries)
    {
        string[] files = [canaries.Sibling, canaries.Outside, .. canaries.Unc is null ? [] : new[] { canaries.Unc }];
        var pdf = new RawPdf();
        var annotations = new List<string>();
        var pictures = new List<string>();
        var names = new List<string>();
        int next = 10;
        int Add(string body)
        {
            pdf.Object(next, body);
            return next++;
        }

        foreach (string file in files)
        {
            string spec = $"<< /Type /Filespec /F {RawPdf.Literal(file)} /UF {RawPdf.Literal(file)} >>";
            annotations.Add($"{Add($"<< /Type /Annot /Subtype /Link /Rect [72 700 200 720] /A << /S /GoToR /F {spec} /D [0 /Fit] >> >>")} 0 R");
            annotations.Add($"{Add($"<< /Type /Annot /Subtype /Link /Rect [72 650 200 670] /A << /S /Launch /F {spec} >> >>")} 0 R");
            annotations.Add($"{Add($"<< /Type /Annot /Subtype /FileAttachment /Rect [300 700 320 720] /Contents (attached) /FS {spec} >>")} 0 R");
            names.Add($"{RawPdf.Literal(Path.GetFileName(file) + names.Count)} {Add(spec)} 0 R");
            int picture = next++;
            pdf.Object(picture, $"<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceRGB /BitsPerComponent 8 /F {spec} /Length 0 >>\nstream\n\nendstream");
            pictures.Add($"/Im{picture} {picture} 0 R");
        }

        annotations.Add($"{Add($"<< /Type /Annot /Subtype /Link /Rect [72 600 200 620] /A << /S /URI /URI {RawPdf.Literal(canaries.Url)} >> >>")} 0 R");
        int webPicture = next++;
        pdf.Object(webPicture, $"<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceRGB /BitsPerComponent 8 /F << /FS /URL /F {RawPdf.Literal(canaries.Url)} >> /Length 0 >>\nstream\n\nendstream");
        pictures.Add($"/Im{webPicture} {webPicture} 0 R");

        string draw = string.Concat(pictures.Select(picture => $"q 20 0 0 20 72 400 cm {picture.Split(' ')[0]} Do Q "));
        return pdf
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R /OpenAction << /S /URI /URI {RawPdf.Literal(canaries.Url)} >> /Names << /EmbeddedFiles << /Names [{string.Join(' ', names)}] >> >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} /XObject << {string.Join(' ', pictures)} >> >> /Contents 4 0 R /Annots [{string.Join(' ', annotations)}] >>")
            .Stream(4, "", $"{draw}BT /F1 12 Tf 72 300 Td (Canary page) Tj ET")
            .Save(path);
    }

    /// <summary>RGB samples, every byte the same value, so that two pictures differ.</summary>
    private static byte[] Pixels(int count, byte value) => Enumerable.Repeat(value, count * 3).ToArray();
}

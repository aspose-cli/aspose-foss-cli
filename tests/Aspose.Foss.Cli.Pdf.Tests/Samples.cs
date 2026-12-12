using Aspose.Foss.Cli.TestKit;
using SkiaSharp;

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

    /// <summary>Whether a stream of the file holds the ten pixels of the noise picture that start here.</summary>
    public static bool HoldsNoise(string path, int column, int row) =>
        RawPdf.Streams(path).Any(stream => RawPdf.IndexOf(stream, NoiseData.AsSpan(3 * ((row * 300) + column), 30)) >= 0);

    /// <summary>
    /// One page and these embedded files, named exactly as given: the engine's own API would strip a
    /// path from a name, and a test needs names that try to escape the output directory.
    /// </summary>
    public static string Attachments(string path, params (string Name, byte[] Bytes)[] files) =>
        Attachments(path, [.. files.Select(file => (file.Name, file.Name, file.Bytes))]);

    /// <summary>Embedded files whose plain name (<c>/F</c>) and Unicode name (<c>/UF</c>) are given apart.</summary>
    public static string Attachments(string path, (string Plain, string Unicode, byte[] Bytes)[] files)
    {
        var pdf = new RawPdf()
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>");
        var names = new List<string>();
        for (int index = 0; index < files.Length; index++)
        {
            (string plain, string unicode, byte[] bytes) = files[index];
            int spec = 10 + (2 * index);
            pdf.Object(spec, $"<< /Type /Filespec /F {RawPdf.Literal(plain)} /UF {RawPdf.Literal(unicode)} /EF << /F {spec + 1} 0 R >> >>")
                .Stream(spec + 1, $"/Type /EmbeddedFile /Params << /Size {bytes.Length} >>", bytes);
            // Keys in file order, so that the name tree lists the files in the order given.
            names.Add($"({index:D3}) {spec} 0 R");
        }

        return pdf.Object(1, $"<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [{string.Join(' ', names)}] >> >> >>").Save(path);
    }

    private const string FormResources = "/DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >>";

    /// <summary>
    /// One page of fields as real files hold them: "name" (value "Ann"), a field with no /T and one
    /// with an empty /T, "parent" holding the text field "child" (value "Kid"), and the radio group
    /// "size" with two buttons, "loose" (value "Free"), whose merged field and control is on no page, and "bare" (value "Initial"), a field with no control at all.
    /// </summary>
    public static string Fields(string path) => new RawPdf()
        .Object(1, $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [10 0 R 11 0 R 12 0 R 13 0 R 15 0 R 19 0 R 20 0 R] {FormResources} >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 4 0 R /Annots [10 0 R 11 0 R 12 0 R 14 0 R 16 0 R 17 0 R] >>")
        .Stream(4, "", "BT /F1 12 Tf 72 750 Td (Form page) Tj ET")
        .Object(10, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann) /Rect [72 700 272 720] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(11, "<< /Type /Annot /Subtype /Widget /FT /Tx /V (Nameless) /Rect [72 650 272 670] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(12, "<< /Type /Annot /Subtype /Widget /FT /Tx /T () /V (Empty name) /Rect [72 600 272 620] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(13, "<< /T (parent) /Kids [14 0 R] >>")
        .Object(14, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (child) /V (Kid) /Parent 13 0 R /Rect [72 550 272 570] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(15, "<< /FT /Btn /Ff 49152 /T (size) /V /S /Kids [16 0 R 17 0 R] >>")
        .Object(16, "<< /Type /Annot /Subtype /Widget /Parent 15 0 R /AS /S /Rect [72 500 92 520] /P 3 0 R /AP << /N << /S 18 0 R /Off 18 0 R >> >> >>")
        .Object(17, "<< /Type /Annot /Subtype /Widget /Parent 15 0 R /AS /Off /Rect [100 500 120 520] /P 3 0 R /AP << /N << /L 18 0 R /Off 18 0 R >> >> >>")
        .Stream(18, "/Type /XObject /Subtype /Form /BBox [0 0 20 20]", "")
        .Object(19, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (loose) /V (Free) /Rect [300 700 500 720] /DA (/Helv 12 Tf 0 g) >>")
        .Object(20, "<< /FT /Tx /T (bare) /V (Initial) >>")        .Save(path);

    /// <summary>
    /// Two pages with text, and one form construct where <paramref name="form"/> says: "under" a named
    /// field on page 1 at 72 700 272 720, "other page" the same on page 2, "nested" a field inside
    /// another on page 1, "unnamed" a field without /T on page 1, "bare" a field with no control at
    /// all, "orphan" a widget on page 1 that no field of the form owns. Page 1 is displayed turned
    /// clockwise by <paramref name="rotate"/> degrees.
    /// </summary>
    public static string OneFormConstruct(string path, string form, int rotate = 0)
    {
        const string Widget = "/Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 12 Tf 0 g) /Rect [72 700 272 720]";
        (string fields, string firstAnnots, string secondAnnots, string objects) = form switch
        {
            "under" => ("10 0 R", "10 0 R", "", $"10|<< {Widget} /T (field) /V (Value) /P 3 0 R >>"),
            "other page" => ("10 0 R", "", "10 0 R", $"10|<< {Widget} /T (field) /V (Value) /P 4 0 R >>"),
            "nested" => ("11 0 R", "10 0 R", "", $"10|<< {Widget} /T (child) /V (Value) /Parent 11 0 R /P 3 0 R >>~11|<< /T (parent) /Kids [10 0 R] >>"),
            "unnamed" => ("10 0 R", "10 0 R", "", $"10|<< {Widget} /V (Value) /P 3 0 R >>"),
            "bare" => ("10 0 R", "", "", "10|<< /FT /Tx /T (bare) /V (Value) >>"),
            _ => ("", "10 0 R", "", $"10|<< {Widget} /T (orphan) /V (Value) /P 3 0 R >>"),
        };
        var pdf = new RawPdf()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [{fields}] {FormResources} >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Rotate {rotate} /Resources << {Font} >> /Contents 5 0 R /Annots [{firstAnnots}] >>")
            .Object(4, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 6 0 R /Annots [{secondAnnots}] >>")
            .Stream(5, "", "BT /F1 12 Tf 72 600 Td (First page) Tj ET")
            .Stream(6, "", "BT /F1 12 Tf 72 600 Td (Second page) Tj ET");
        foreach (string item in objects.Split('~'))
        {
            string[] parts = item.Split('|');
            pdf.Object(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), parts[1]);
        }

        return pdf.Save(path);
    }

    /// <summary>
    /// One page with text and a form that is XFA only: no AcroForm field, no widget, one XFA field
    /// form1.page1.name holding "Ann" in its data (built as the engine's own XfaDataBindingTests do).
    /// <paramref name="variant"/>: "packets" stores the XFA as an array of packets, "one stream" as one
    /// XDP document, "unnamed field" gives the field no name, "no field" leaves the template without one.
    /// </summary>
    public static string XfaOnly(string path, string variant = "packets")
    {
        string field = variant switch { "unnamed field" => "<field/>", "no field" => "", _ => "<field name=\"name\"/>" };
        string template = $"<template xmlns=\"http://www.xfa.org/schema/xfa-template/3.3/\"><subform name=\"form1\"><subform name=\"page1\">{field}</subform></subform></template>";
        const string Datasets = "<xfa:datasets xmlns:xfa=\"http://www.xfa.org/schema/xfa-data/1.0/\"><xfa:data><form1><page1><name>Ann</name></page1></form1></xfa:data></xfa:datasets>";
        var pdf = new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm 5 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 4 0 R >>")
            .Stream(4, "", "BT /F1 12 Tf 72 700 Td (XFA page) Tj ET");
        return (variant == "one stream"
                ? pdf.Object(5, "<< /Fields [] /XFA 6 0 R >>").Stream(6, "", $"<xdp:xdp xmlns:xdp=\"http://ns.adobe.com/xdp/\">{template}{Datasets}</xdp:xdp>")
                : pdf.Object(5, "<< /Fields [] /XFA [(template) 6 0 R (datasets) 7 0 R] >>").Stream(6, "", template).Stream(7, "", Datasets))
            .Save(path);
    }

    /// <summary>
    /// Two pages without form fields: on page 1 a note at 72 300 92 320 and a link at 300 100 400 120;
    /// on page 2 a note and a link at 72 300 272 320. Page 1 is displayed turned clockwise by
    /// <paramref name="rotate"/> degrees.
    /// </summary>
    public static string NotesAndLinks(string path, int rotate = 0) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Rotate {rotate} /Annots [10 0 R 11 0 R] >>")
        .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [12 0 R 13 0 R] >>")
        .Object(10, "<< /Type /Annot /Subtype /Text /Rect [72 300 92 320] /Contents (Note one) >>")
        .Object(11, "<< /Type /Annot /Subtype /Link /Rect [300 100 400 120] /A << /S /URI /URI (https://example.invalid/one) >> >>")
        .Object(12, "<< /Type /Annot /Subtype /Text /Rect [72 300 92 320] /Contents (Note two) >>")
        .Object(13, "<< /Type /Annot /Subtype /Link /Rect [72 300 272 320] /A << /S /URI /URI (https://example.invalid/two) >> >>")
        .Save(path);

    /// <summary>One page with a note that has a pop-up, and a link after them.</summary>
    public static string NoteWithPopup(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R 6 0 R] >>")
        .Object(4, "<< /Type /Annot /Subtype /Text /Rect [400 700 420 720] /Contents (Note one) /T (Reviewer) /Popup 5 0 R >>")
        .Object(5, "<< /Type /Annot /Subtype /Popup /Rect [420 600 560 700] /Parent 4 0 R >>")
        .Object(6, "<< /Type /Annot /Subtype /Link /Rect [72 600 200 620] /A << /S /URI /URI (https://example.invalid/) >> >>")
        .Save(path);

    /// <summary>
    /// Page 1 draws the noise picture; page 2 has an empty content stream; both pages share one
    /// resource dictionary that holds the picture.
    /// </summary>
    public static string BlankBesideNoise(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources 5 0 R /Contents 6 0 R >>")
        .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources 5 0 R /Contents 7 0 R >>")
        .Object(5, "<< /XObject << /Im1 8 0 R >> >>")
        .Stream(6, "", "q 300 0 0 300 72 400 cm /Im1 Do Q")
        .Stream(7, "", "")
        .Stream(8, "/Type /XObject /Subtype /Image /Width 300 /Height 300 /ColorSpace /DeviceRGB /BitsPerComponent 8", NoiseData)
        .Save(path);

    /// <summary>
    /// Two pages, 400 x 600, that inherit one resource dictionary from the page tree: the structure on which the engine's
    /// pruning of unused streams dropped what a page still draws. Page 1 shows text. Page 2 fills <see cref="TiledArea"/>
    /// with a tiling pattern and <see cref="MaskedArea"/> blue through a soft mask; the pattern and the mask's group draw
    /// the picture Tint and take the shared dictionary as their resources. No content stream of a page names Tint.
    /// </summary>
    public static string SharedTint(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /Resources 5 0 R >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 600] /Contents 6 0 R >>")
        .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 600] /Contents 7 0 R >>")
        .Object(5, $"<< {Font} /Pattern << /Tile 8 0 R >> /ExtGState << /Opacity 9 0 R >> /XObject << /Tint 11 0 R >> >>")
        .Stream(6, "", "BT /F1 12 Tf 20 80 Td (Page one) Tj ET")
        .Stream(7, "", "BT /F1 12 Tf 20 80 Td (Page two) Tj ET q /Pattern cs /Tile scn 30 200 100 60 re f Q q /Opacity gs 0 0 1 rg 180 200 80 80 re f Q")
        .Stream(8, "/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 10 10] /XStep 10 /YStep 10 /Resources 5 0 R", "q 8 0 0 8 0 0 cm /Tint Do Q")
        .Object(9, "<< /Type /ExtGState /SMask << /Type /Mask /S /Luminosity /G 10 0 R >> >>")
        .Stream(10, "/Type /XObject /Subtype /Form /BBox [180 200 260 280] /Group << /S /Transparency /CS /DeviceRGB >> /Resources 5 0 R", "q 80 0 0 80 180 200 cm /Tint Do Q")
        .Stream(11, "/Type /XObject /Subtype /Image /Width 4 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8", [.. Enumerable.Repeat<byte[]>([255, 64, 64], 16).SelectMany(pixel => pixel)])
        .Save(path);

    /// <summary>Where page 2 of <see cref="SharedTint"/> draws, as left, bottom, right, top.</summary>
    public static readonly (int Left, int Bottom, int Right, int Top) TiledArea = (30, 200, 130, 260), MaskedArea = (180, 200, 260, 280);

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
    /// One page with the secret line and a public line 20 points under it, twice: along the page's own
    /// axes, as on a page that was turned after it was written, and upright on the page as it is displayed,
    /// turned clockwise by <paramref name="rotate"/> degrees, as on a page made to be read turned. The
    /// entries given are those of the page and of the page tree above it; every line is inside both boxes
    /// the tests use, 0 0 612 792 and 110 60 600 780.
    /// </summary>
    public static string TurnedSecrets(string path, int rotate, string pageEntries, string treeEntries = "")
    {
        string upright = rotate switch { 90 => "0 1 -1 0 612 0", 180 => "-1 0 0 -1 612 792", 270 => "0 -1 1 0 0 792", _ => "1 0 0 1 0 0" };
        static string Lines(int y) => $"BT /F1 12 Tf 172 {y} Td ({SecretText}) Tj ET BT /F1 12 Tf 172 {y - 20} Td (Public line) Tj ET";
        return new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, $"<< /Type /Pages /Kids [3 0 R] /Count 1 {treeEntries} >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R {pageEntries} /Resources << {Font} >> /Contents 4 0 R >>")
            .Stream(4, "", $"{Lines(700)} q {upright} cm {Lines(400)} Q")
            .Save(path);
    }

    /// <summary>One empty page, 612 x 792 points before it is displayed turned clockwise by <paramref name="rotate"/> degrees.</summary>
    public static string TurnedBlank(string path, int rotate) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Rotate {rotate} >>")
        .Save(path);

    /// <summary>One page with these entries (its boxes, its rotation) and this content, which has the font F1.</summary>
    public static string OnePage(string path, string pageEntries, string content = "") => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R {pageEntries} /Resources << {Font} >> /Contents 4 0 R >>")
        .Stream(4, "", content)
        .Save(path);

    /// <summary>
    /// Both pages draw the same form XObject, 300 x 60 points at 72 710, with the secret line at 200 750 and "Lower line"
    /// at 72 715, and the same noise picture, 300 points square at 72 400; page 1 draws them once more, small, from 420 400
    /// to 510 520. The pages refer to one resource dictionary, or inherit one from the page tree. The file has a title, a
    /// bookmark to each page, a link from page 1 to page 2 and one from page 2 to the web.
    /// </summary>
    public static string SharedDrawings(string path, bool inherited)
    {
        const string Shared = "/Resources 5 0 R", Draw = "q 1 0 0 1 72 710 cm /Fm1 Do Q q 300 0 0 300 72 400 cm /Im1 Do Q";
        (string tree, string page) = inherited ? (Shared, "") : ("", Shared);
        return new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Outlines 10 0 R >>")
            .Object(2, $"<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 612 792] {tree} >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R {page} /Contents 6 0 R /Annots [<< /Type /Annot /Subtype /Link /Rect [72 100 200 120] /Dest [4 0 R /Fit] >>] >>")
            .Object(4, $"<< /Type /Page /Parent 2 0 R {page} /Contents 7 0 R /Annots [<< /Type /Annot /Subtype /Link /Rect [72 100 200 120] /A << /S /URI /URI (https://example.invalid/) >> >>] >>")
            .Object(5, $"<< {Font} /XObject << /Fm1 8 0 R /Im1 9 0 R >> >>")
            .Stream(6, "", $"{Draw} q .3 0 0 .3 420 400 cm /Fm1 Do q 300 0 0 300 0 100 cm /Im1 Do Q Q BT /F1 12 Tf 72 300 Td (Public line) Tj ET 0 0 1 rg 400 200 30 20 re f")
            .Stream(7, "", $"{Draw} BT /F1 12 Tf 72 300 Td (Second page) Tj ET")
            .Stream(8, $"/Type /XObject /Subtype /Form /BBox [0 0 300 60] /Resources << {Font} >>", $"BT /F1 12 Tf 128 40 Td ({SecretText}) Tj ET BT /F1 12 Tf 0 5 Td (Lower line) Tj ET")
            .Stream(9, "/Type /XObject /Subtype /Image /Width 300 /Height 300 /ColorSpace /DeviceRGB /BitsPerComponent 8", NoiseData)
            .Object(10, "<< /Type /Outlines /First 11 0 R /Last 12 0 R /Count 2 >>")
            .Object(11, "<< /Title (To page 1) /Parent 10 0 R /Next 12 0 R /Dest [3 0 R /Fit] >>")
            .Object(12, "<< /Title (To page 2) /Parent 10 0 R /Prev 11 0 R /Dest [4 0 R /Fit] >>")
            .Object(13, "<< /Title (Shared drawings) /Creator (Test maker) >>")
            .Save(path, "/Info 13 0 R");
    }

    /// <summary>
    /// One page with "Form page", the text field "name" at 72 600 272 620, filled with the secret, and under it a check
    /// box that is not checked and whose appearances have no resources.
    /// </summary>
    public static string FilledForm(string path) => new RawPdf()
        .Object(1, $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [5 0 R 6 0 R] {FormResources} >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 4 0 R /Annots [5 0 R 6 0 R] >>")
        .Stream(4, "", "BT /F1 12 Tf 72 700 Td (Form page) Tj ET")
        .Object(5, $"<< /Type /Annot /Subtype /Widget /P 3 0 R /FT /Tx /T (name) /V ({SecretText}) /DA (/Helv 12 Tf 0 g) /Rect [72 600 272 620] /AP << /N 7 0 R >> >>")
        .Object(6, "<< /Type /Annot /Subtype /Widget /P 3 0 R /FT /Btn /T (agree) /V /Off /AS /Off /Rect [72 560 92 580] /AP << /N << /Yes 8 0 R /Off 9 0 R >> >> >>")
        .Stream(7, $"/Type /XObject /Subtype /Form /BBox [0 0 200 20] /Resources << {Font} >>", $"BT /F1 12 Tf 2 6 Td ({SecretText}) Tj ET")
        .Stream(8, "/Type /XObject /Subtype /Form /BBox [0 0 20 20]", "1 1 18 18 re S 1 1 m 19 19 l S")
        .Stream(9, "/Type /XObject /Subtype /Form /BBox [0 0 20 20]", "1 1 18 18 re S")
        .Save(path);

    /// <summary>
    /// One page of a tagged document, displayed turned clockwise by 90 degrees and cropped to 63 18 774 504 as displayed:
    /// the secret line, there at 690 to 720 from the left, is a link to a mail address that has the secret too, and the
    /// structure tree refers to the link.
    /// </summary>
    public static string TaggedLink(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /MarkInfo << /Marked true >> /StructTreeRoot 6 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /CropBox [108 63 594 774] /Rotate 90 /Resources << {Font} >> /Contents 4 0 R /Annots [5 0 R] /StructParents 0 >>")
        .Stream(4, "", $"/Link << /MCID 0 >> BDC BT /F1 12 Tf 172 700 Td ({SecretText}) Tj ET EMC BT /F1 12 Tf 172 600 Td (Public line) Tj ET")
        .Object(5, $"<< /Type /Annot /Subtype /Link /Rect [172 696 290 714] /StructParent 1 /A << /S /URI /URI (mailto:{SecretText}@example.invalid) >> >>")
        .Object(6, "<< /Type /StructTreeRoot /K 7 0 R /ParentTree << /Nums [0 [7 0 R] 1 7 0 R] >> >>")
        .Object(7, "<< /Type /StructElem /S /Link /P 6 0 R /Pg 3 0 R /K [0 << /Type /OBJR /Obj 5 0 R /Pg 3 0 R >>] >>")
        .Save(path);

    /// <summary>One page with the secret line at 72 700 and "Public line", and the secret in the title, in a bookmark and in an attached text too.</summary>
    public static string SecretBesideThePage(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /Outlines 5 0 R /Names << /EmbeddedFiles << /Names [(notes) 7 0 R] >> >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << {Font} >> /Contents 4 0 R >>")
        .Stream(4, "", $"BT /F1 12 Tf 72 700 Td ({SecretText}) Tj ET BT /F1 12 Tf 72 600 Td (Public line) Tj ET")
        .Object(5, "<< /Type /Outlines /First 6 0 R /Last 6 0 R /Count 1 >>")
        .Object(6, $"<< /Title ({SecretText}) /Parent 5 0 R /Dest [3 0 R /Fit] >>")
        .Object(7, "<< /Type /Filespec /F (notes.txt) /UF (notes.txt) /EF << /F 8 0 R >> >>")
        .Stream(8, "/Type /EmbeddedFile", SecretText)
        .Object(9, $"<< /Title ({SecretText}) >>")
        .Save(path, "/Info 9 0 R");

    /// <summary>
    /// Two pages and three fields that keep their controls apart from themselves: "once" (value "One") with one
    /// control, at 72 700 272 720 on page 1, "twice" (value "Two") with a control on each page, and the radio group
    /// "size" (value "S") with two buttons on page 1.
    /// </summary>
    public static string Controls(string path)
    {
        const string Widget = "/Type /Annot /Subtype /Widget";
        return new RawPdf()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [10 0 R 12 0 R 15 0 R] {FormResources} >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [11 0 R 13 0 R 16 0 R 17 0 R] >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [14 0 R] >>")
            .Object(10, "<< /FT /Tx /T (once) /V (One) /DA (/Helv 12 Tf 0 g) /Kids [11 0 R] >>")
            .Object(11, $"<< {Widget} /Parent 10 0 R /Rect [72 700 272 720] /P 3 0 R >>")
            .Object(12, "<< /FT /Tx /T (twice) /V (Two) /DA (/Helv 12 Tf 0 g) /Kids [13 0 R 14 0 R] >>")
            .Object(13, $"<< {Widget} /Parent 12 0 R /Rect [72 600 272 620] /P 3 0 R >>")
            .Object(14, $"<< {Widget} /Parent 12 0 R /Rect [72 600 272 620] /P 4 0 R >>")
            .Object(15, "<< /FT /Btn /Ff 49152 /T (size) /V /S /Kids [16 0 R 17 0 R] >>")
            .Object(16, $"<< {Widget} /Parent 15 0 R /AS /S /Rect [72 500 92 520] /P 3 0 R /AP << /N << /S 18 0 R /Off 18 0 R >> >> >>")
            .Object(17, $"<< {Widget} /Parent 15 0 R /AS /Off /Rect [100 500 120 520] /P 3 0 R /AP << /N << /L 18 0 R /Off 18 0 R >> >> >>")
            .Stream(18, "/Type /XObject /Subtype /Form /BBox [0 0 20 20]", "")
            .Save(path);
    }

    public const string PathUnder ="210 510 30 20 re", PathBeside = "400 100 30 20 re";

    /// <summary>
    /// One page with three filled rectangles in an uncompressed stream, for a redaction of 200 500 260 560:
    /// one under that area, one from 150 540 to 230 550, partly under it, and one beside it.
    /// </summary>
    public static string Drawings(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R >>")
        .Stream(4, "", $"1 0 0 rg {PathUnder} f 0 0 1 rg 150 540 80 10 re f 0 1 0 rg {PathBeside} f")
        .Save(path);

    /// <summary>One page with an orange JPEG picture, 160 pixels square, at 100 400, one point a pixel.</summary>
    public static string OrangeJpeg(string path)
    {
        using var picture = new SKBitmap(160, 160);
        picture.Erase(new SKColor(255, 128, 0));
        using SKData jpeg = picture.Encode(SKEncodedImageFormat.Jpeg, 95);
        return new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im1 5 0 R >> >> /Contents 4 0 R >>")
            .Stream(4, "", "q 160 0 0 160 100 400 cm /Im1 Do Q")
            .Stream(5, "/Type /XObject /Subtype /Image /Width 160 /Height 160 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode", jpeg.ToArray())
            .Save(path);
    }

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

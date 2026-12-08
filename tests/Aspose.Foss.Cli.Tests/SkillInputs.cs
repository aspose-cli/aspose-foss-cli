using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf.Forms;
using Aspose.Pdf.Text;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Tests;

/// <summary>The files and environment variables the examples of a product page start from, as the page describes them.</summary>
internal static class SkillInputs
{
    /// <summary>Writes the input files of the page into the workspace and returns its environment variables.</summary>
    public static Dictionary<string, string> Prepare(string page, Workspace workspace)
    {
        switch (page)
        {
            case "cells.md":
                WriteStock(workspace.PathOf("stock.xlsx"));
                return [];
            case "pdf.md":
                string certificatePassword = Guid.NewGuid().ToString("N");
                WriteForm(workspace.PathOf("form.pdf"));
                workspace.Write("logo.png", Png.Red(60, 40));
                workspace.Write("signer.pfx", Certificates.Pfx(certificatePassword));
                return new() { ["PFX_PASSWORD"] = certificatePassword, ["PDF_PASSWORD"] = Guid.NewGuid().ToString("N") };
            case "slides.md":
                WriteDeck(workspace.PathOf("deck.pptx"));
                workspace.Write("logo.png", Png.Red(60, 40));
                return [];
            default:
                throw new ArgumentException($"{page} is new: prepare the inputs its examples start from");
        }
    }

    private static void WriteStock(string path)
    {
        using var workbook = new Workbook();
        Worksheet sheet = workbook.Worksheets[0];
        sheet.Name = "Stock";
        object[][] rows = [["Item", "Qty", "Price"], ["Pens", 5, 1.5], ["Ink", 12, 8]];
        for (int row = 0; row < rows.Length; row++)
        {
            for (int column = 0; column < rows[row].Length; column++)
            {
                sheet.Cells[row, column].PutValue(rows[row][column]);
            }
        }

        workbook.Save(path, Aspose.Cells_FOSS.SaveFormat.Xlsx);
    }

    private static void WriteForm(string path)
    {
        using var document = new Aspose.Pdf.Document();
        Aspose.Pdf.Page page = document.Pages.Add(612, 792);
        new TextBuilder(page).AppendText(new TextFragment("Application form") { Position = new Position(72, 720) });
        document.Form.Add(new TextBoxField(page, new Aspose.Pdf.Rectangle(72, 660, 272, 680)) { PartialName = "applicant" }, 1);
        document.Form.Add(new CheckboxField(page, new Aspose.Pdf.Rectangle(72, 620, 92, 640)) { PartialName = "approved" }, 1);
        var city = new ComboBoxField(page, new Aspose.Pdf.Rectangle(72, 580, 272, 600)) { PartialName = "city" };
        city.AddOption("Berlin");
        city.AddOption("Paris");
        document.Form.Add(city, 1);
        document.Save(path);
    }

    private static void WriteDeck(string path)
    {
        using var presentation = new Presentation();
        presentation.Slides.RemoveAt(0);
        foreach (string text in new[] { "Quarterly report", "Results", "Next steps" })
        {
            ISlide slide = presentation.Slides.AddEmptySlide(presentation.LayoutSlides[0]);
            slide.Shapes!.AddAutoShape(ShapeType.Rectangle, 36, 36, 400, 60).AddTextFrame(text);
        }

        presentation.Save(path, Aspose.Slides.Foss.Export.SaveFormat.Pptx);
    }
}

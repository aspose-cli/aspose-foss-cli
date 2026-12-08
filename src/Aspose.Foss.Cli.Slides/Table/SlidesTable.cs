using Aspose.Foss.Cli.Core;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Table;

/// <summary>Where each kind sits. What a kind holds is declared in the file of its subject.</summary>
internal static class SlidesTable
{
    public static DocumentTable<Presentation> Build()
    {
        ObjectKind<Presentation> presentation = SlideKinds.Presentation();
        ObjectKind<ISlide> slide = SlideKinds.Slide();
        ObjectKind<IShape> shape = ShapeKinds.Shape();
        ObjectKind<TextParagraph> paragraph = TextKinds.Paragraph();
        ObjectKind<TableCell> cell = TableKinds.Cell();
        ObjectKind<INotesSlide> notes = NotesAndComments.Notes();

        DocumentTable<Presentation> table = new(presentation);
        // No add: the engine links every new slide to slideLayout1.xml, a part a presentation need not have.
        table.Place(presentation, slide, SlideKinds.Slides());
        table.Place(slide, shape, ShapeKinds.Shapes(), ShapeKinds.Adds());
        table.Place(shape, paragraph, TextKinds.Paragraphs<IShape>(Frame, ShapeKinds.TextHolder), TextKinds.AddParagraph<IShape>(Frame, ShapeKinds.TextHolder));
        table.Place(shape, TableKinds.Row(), TableKinds.Rows(), TableKinds.AddRow());
        table.Place(shape, TableKinds.Column(), TableKinds.Columns(), TableKinds.AddColumn());
        table.Place(shape, cell, TableKinds.Cells());
        table.Place(cell, paragraph, TextKinds.Paragraphs<TableCell>(c => c.Engine.TextFrame, TableKinds.TextHolder), TextKinds.AddParagraph<TableCell>(c => c.Engine.TextFrame, TableKinds.TextHolder));
        table.Place(slide, notes, NotesAndComments.NotesOf(), NotesAndComments.AddNotes());
        table.Place(notes, paragraph, TextKinds.Paragraphs<INotesSlide>(n => n.NotesTextFrame, NotesAndComments.NotesHolder), TextKinds.AddParagraph<INotesSlide>(n => n.NotesTextFrame, NotesAndComments.NotesHolder));
        table.Place(slide, NotesAndComments.Comment(), NotesAndComments.Comments(), NotesAndComments.AddComment());
        // No add: the engine appends a new run after a paragraph's end mark, which the format does not allow.
        table.Place(paragraph, TextKinds.Run(), TextKinds.Runs());
        table.Place(presentation, SectionKinds.Section(), SectionKinds.Sections(), SectionKinds.AddSection());
        table.Place(presentation, NotesAndComments.Author(), NotesAndComments.Authors(), NotesAndComments.AddAuthor());
        table.Place(presentation, ImageKinds.Image(), ImageKinds.Images());
        table.Action(TableKinds.MergeCells());
        return table;
    }

    private static ITextFrame? Frame(IShape shape) => (shape as IAutoShape)?.TextFrame;
}

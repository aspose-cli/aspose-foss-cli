using Aspose.Foss.Cli.Pdf;
using Aspose.Foss.Cli.TestKit;
using Xunit.Sdk;

namespace Aspose.Foss.Cli.Tests;

// The tool that makes "a declaration is the capability" enforceable must itself fail on a gap.
public class PersistenceToolTests
{
    private const string Ops = """
        {"root": "document",
         "kinds": [{"name": "document", "rows": [{"name": "title", "set": true}, {"name": "pageCount"}]},
                   {"name": "page", "delete": true, "move": true, "rows": [{"name": "rotation", "set": true}]},
                   {"name": "bookmark", "rows": []}],
         "adds": [{"name": "page", "in": "document"}, {"name": "bookmark", "in": "document"}, {"name": "bookmark", "in": "bookmark"}],
         "actions": [{"name": "encrypt"}]}
        """;

    private static readonly Persistence Toy = new("toy", ".toy", args => new CliRun(0, args.Length == 1 ? """{"products": []}""" : Ops, ""));

    private static readonly SetCase[] AllSets = [new("document.title", "T"), new("page.rotation", "on90")];

    private static readonly string[] AllNamed = ["add page in document", "add bookmark in document", "add bookmark in bookmark", "delete page", "move page", "do encrypt"];

    [Fact]
    public void The_declarations_are_the_settable_rows_and_the_ops_that_use_adds_in_their_parents_deletes_moves_and_actions()
    {
        Assert.Equal(["document.title", "page.rotation"], Toy.Settable);
        Assert.Equal(AllNamed, Toy.Named);
    }

    [Fact]
    public void Cases_for_every_declaration_and_nothing_else_pass() => Toy.AssertCovered(AllSets, AllNamed);

    [Fact]
    public void A_declaration_without_a_case_fails_naming_it()
    {
        var failure = Assert.Throws<TrueException>(() => Toy.AssertCovered(AllSets[..1], AllNamed[1..]));

        Assert.Contains("declared without a case: [set page.rotation, add page in document]", failure.Message);
    }

    // The same name below another parent is another engine call, so a case for one parent leaves the other missing.
    [Fact]
    public void An_add_with_a_case_below_one_parent_is_missing_below_another()
    {
        var failure = Assert.Throws<TrueException>(() => Toy.AssertCovered(AllSets, AllNamed.Where(name => name != "add bookmark in bookmark")));

        Assert.Contains("declared without a case: [add bookmark in bookmark]", failure.Message);
    }

    [Fact]
    public void A_case_for_what_is_not_declared_fails_naming_it()
    {
        var failure = Assert.Throws<TrueException>(() => Toy.AssertCovered([.. AllSets, new("page.color", "red")], [.. AllNamed, "do sign"]));

        Assert.Contains("a case for what is not declared: [set page.color, do sign]", failure.Message);
    }

    // Cells has no edit; PDF with edit hidden from its listing stands for it here.
    [Fact]
    public void A_product_without_edit_is_checked_through_create_with_the_preparing_ops()
    {
        List<string> commands = [];
        var withoutEdit = new Persistence("pdf", ".pdf", args =>
        {
            commands.Add(args[0] == "schema" ? "schema" : args[1]);
            CliRun run = InProcessCli.Run([PdfProduct.Definition], args);
            return args is ["schema"] ? new CliRun(0, run.Stdout.Replace("\"name\":\"edit\"", "\"name\":\"hidden\""), "") : run;
        });

        withoutEdit.Check(new("page.rotation", "on270") { Prepare = ["""{"add": "page", "in": "document"}"""] });

        Assert.DoesNotContain("edit", commands);
        Assert.Equal(2, commands.Count(command => command == "create"));
    }
}

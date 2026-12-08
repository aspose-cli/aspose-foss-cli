using System.Text.Json;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

internal sealed record SkillFile(string Name, string Text);

/// <summary>What the agent Skill consists of: the page of each product that has one, and the index an agent reads first.</summary>
internal static class SkillFiles
{
    /// <summary>The index is last: written in this order, it never points to a page that is not there yet.</summary>
    public static IReadOnlyList<SkillFile> Of(IReadOnlyList<ProductDefinition> products)
    {
        ProductDefinition[] included = [.. products.Where(product => product.Commands.Count > 0 && product.SkillPage is not null)];
        return
        [
            .. included.Select(product => new SkillFile(PageName(product), product.SkillPage!())),
            new SkillFile("SKILL.md", Index(included)),
        ];
    }

    private static string PageName(ProductDefinition product) => $"{product.Id}.md";

    // A JSON string is a YAML string too, on one line whatever characters it holds.
    private static string Index(IReadOnlyList<ProductDefinition> products) =>
        EmbeddedText.Read(typeof(SkillFiles).Assembly, "SKILL.md")
            .Replace("{{description}}", JsonSerializer.Serialize(Description(products), Wire.Options))
            .Replace("{{products}}", Table(products));

    private static string Description(IReadOnlyList<ProductDefinition> products) =>
        "Work with document files on this machine through the aspose-foss command line. Use it for any of these tasks: "
        + string.Join(' ', products.Select(product => product.Description));

    private static string Table(IReadOnlyList<ProductDefinition> products) => string.Join('\n',
    [
        "| Page | Command | What it does |",
        "|---|---|---|",
        .. products.Select(product => $"| [{PageName(product)}]({PageName(product)}) | `aspose-foss {product.Id}` | {product.Description} |"),
    ]);
}

using System.Reflection;

namespace Aspose.Foss.Cli.Tests;

public class ArchitectureTests
{
    private static readonly string[] Platform = ["Aspose.Foss.Cli.Core", "Aspose.Foss.Cli.Host"];

    // A product is reached through its definition alone, so nothing else of it can be depended on.
    [Fact]
    public void A_product_assembly_exposes_exactly_one_public_type()
    {
        List<Assembly> products = [.. Assembly.Load("aspose-foss").GetReferencedAssemblies()
            .Where(name => name.Name!.StartsWith("Aspose.Foss.Cli.", StringComparison.Ordinal) && !Platform.Contains(name.Name))
            .Select(Assembly.Load)];

        Assert.NotEmpty(products);
        Assert.All(products, product => Assert.Single(product.GetExportedTypes()));
    }
}

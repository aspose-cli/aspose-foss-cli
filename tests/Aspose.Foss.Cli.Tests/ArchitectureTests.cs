using System.Reflection;

namespace Aspose.Foss.Cli.Tests;

public class ArchitectureTests
{
    private static readonly string[] Platform = ["Aspose.Foss.Cli.Core", "Aspose.Foss.Cli.Host"];

    // A product is reached through its definition alone, so nothing else of it can be depended on.
    [Fact]
    public void A_product_assembly_exposes_one_type_with_one_member()
    {
        List<Assembly> products = [.. Assembly.Load("aspose-foss").GetReferencedAssemblies()
            .Where(name => name.Name!.StartsWith("Aspose.Foss.Cli.", StringComparison.Ordinal) && !Platform.Contains(name.Name))
            .Select(Assembly.Load)];

        Assert.NotEmpty(products);
        Assert.All(products, product =>
        {
            Type type = Assert.Single(product.GetExportedTypes());
            Assert.Equal(product.GetName().Name!.Split('.')[^1] + "Product", type.Name);

            MemberInfo member = Assert.Single(
                type.GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                member => member is not MethodBase { IsSpecialName: true });
            Assert.Equal("Definition", member.Name);
        });
    }
}

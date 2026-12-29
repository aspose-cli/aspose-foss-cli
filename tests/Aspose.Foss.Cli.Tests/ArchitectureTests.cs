using System.Reflection;
using System.Runtime.InteropServices;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Tests;

public class ArchitectureTests
{
    private const string CoreAssembly = "Aspose.Foss.Cli.Core";
    private const string HostAssembly = "Aspose.Foss.Cli.Host";
    private static readonly string[] Platform = [CoreAssembly, HostAssembly];
    private static readonly string RuntimeDirectory = RuntimeEnvironment.GetRuntimeDirectory();

    private static List<Assembly> Products() => [.. Assembly.Load("aspose-foss").GetReferencedAssemblies()
        .Where(name => name.Name!.StartsWith("Aspose.Foss.Cli.", StringComparison.Ordinal) && !Platform.Contains(name.Name))
        .Select(Assembly.Load)];

    // A product is reached through its definition alone, so nothing else of it can be depended on.
    [Fact]
    public void A_product_assembly_exposes_one_type_with_one_member()
    {
        List<Assembly> products = Products();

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

    [Fact]
    public void Core_references_the_BCL_only()
    {
        string[] nonBcl = NonBclReferences(Assembly.Load(CoreAssembly));

        Assert.Empty(nonBcl);
    }

    [Fact]
    public void Host_exposes_only_CliHost_and_references_only_Core_SystemCommandLine_and_the_BCL()
    {
        Assembly host = Assembly.Load(HostAssembly);

        Type type = Assert.Single(host.GetExportedTypes());
        Assert.Equal("CliHost", type.Name);

        string[] allowed = [CoreAssembly, "System.CommandLine"];
        string[] unexpected = [.. NonBclReferences(host).Except(allowed, StringComparer.OrdinalIgnoreCase)];
        Assert.Empty(unexpected);
    }

    [Fact]
    public void Every_product_assembly_references_only_Core_its_own_engine_and_the_BCL()
    {
        List<Assembly> products = Products();
        Assert.NotEmpty(products);

        Assert.All(products, product =>
        {
            Type type = Assert.Single(product.GetExportedTypes());
            var definition = (ProductDefinition)type.GetProperty("Definition")!.GetValue(null)!;
            List<string> allowed = [CoreAssembly, definition.Engine];
            if (definition.Id == "cells")
            {
                allowed.Add("SkiaSharp");
            }

            string[] unexpected = [.. NonBclReferences(product).Except(allowed, StringComparer.OrdinalIgnoreCase)];
            Assert.True(unexpected.Length == 0, $"{product.GetName().Name} references disallowed assemblies: {string.Join(", ", unexpected)}");
        });
    }

    private static string[] NonBclReferences(Assembly assembly) => [.. assembly.GetReferencedAssemblies()
        .Select(reference => reference.Name!)
        .Where(name => !IsBcl(name))];

    // Shared framework assemblies live directly in the .NET runtime directory; NuGet packages and project references do not.
    private static bool IsBcl(string name) => File.Exists(Path.Combine(RuntimeDirectory, name + ".dll"));
}

using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints the declared project folder extensions covering a path.</summary>
public sealed class RulesExtensionsTests
{
    /// <summary>A path under a declared structure extension prints the extension path, reason and allowed file suffixes.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPathUnderExtensionPrintsExtension()
    {
        using var root = CopyFixtureWithExtension();
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Rulebooks/CountryTables.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("Project extensions:", result.Output);
        Assert.Contains("- apps/api/src/Rulebooks: Concrete jurisdiction knowledge sets holding dated country law tables outside modules. [files *Tables.cs; subfolders concept]", result.Output);
    }

    /// <summary>A path outside every declared extension prints no project extensions section.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPathOutsideExtensionsPrintsNone()
    {
        using var root = CopyFixtureWithExtension();
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Project extensions:", result.Output);
    }

    /// <summary>Copies the rules-basic fixture to a temporary root with one structure extension and one file under it.</summary>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyFixtureWithExtension()
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-extensions");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.AppendAllText(project, """
            structure:
              extensions:
                - path: apps/api/src/Rulebooks
                  reason: Concrete jurisdiction knowledge sets holding dated country law tables outside modules.
                  files:
                    - "*Tables.cs"
                  subfolders: concept
            """);

        var added = Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "CountryTables.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(added)!);
        File.WriteAllText(added, "sealed class CountryTables;\n");
        return temp;
    }
}

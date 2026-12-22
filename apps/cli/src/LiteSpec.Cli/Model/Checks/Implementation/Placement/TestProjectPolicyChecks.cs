using System.Xml.Linq;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>Enforces test project dependency boundaries, banned test packages, and scale-split recommendations across test roots.</summary>
/// <follows>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</follows>
#pragma warning disable SA1600, SA1611, SA1615
internal static class TestProjectPolicyChecks
{
    private const int ScaleSplitFileThreshold = 400;

    private static readonly string[] ProhibitedExactPackages =
    [
        "NSubstitute",
        "Moq",
        "FakeItEasy",
        "FluentAssertions",
        "Shouldly",
        "AutoFixture",
        "Bogus",
        "Respawn",
    ];

    private static readonly string[] ProhibitedPrefixes =
    [
        "LightBDD.",
        "Verify.",
    ];

    /// <summary>Scans every test project under <c>testRoots</c> for prohibited packages, forbidden project references, and monolithic suites past 400 source files.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var product = SourceRoots.ProductName(model.Config);
        if (product.IndexOfAny(['*', '?']) >= 0)
        {
            product = string.Empty;
        }

        foreach (var root in model.Config.TestRoots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var dir in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
            {
                var projectName = Path.GetFileName(dir);
                var csproj = Directory.EnumerateFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
                if (csproj is null)
                {
                    continue;
                }

                CheckMonolithScale(dir, projectName, csproj, findings);

                XDocument doc;
                try
                {
                    doc = XDocument.Load(csproj);
                }
                catch (System.Xml.XmlException)
                {
                    continue;
                }

                CheckProhibitedPackages(doc, projectName, csproj, findings);
                CheckDependencyBoundaries(doc, product, projectName, csproj, findings);
            }
        }
    }

    private static void CheckMonolithScale(string dir, string projectName, string csproj, List<Finding> findings)
    {
        var parts = projectName.Split('.');
        if (parts.Length != 2 && !(parts.Length == 3 && (parts[2].Equals("Tests", StringComparison.OrdinalIgnoreCase))))
        {
            return;
        }

        var isMonolith = projectName.EndsWith(".IntegrationTests", StringComparison.OrdinalIgnoreCase)
            || projectName.EndsWith(".Integration.Tests", StringComparison.OrdinalIgnoreCase)
            || projectName.EndsWith(".AcceptanceTests", StringComparison.OrdinalIgnoreCase)
            || projectName.EndsWith(".Acceptance.Tests", StringComparison.OrdinalIgnoreCase);
        if (!isMonolith)
        {
            return;
        }

        var csCount = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Count(f =>
            {
                var norm = f.Replace('\\', '/');
                return !norm.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                    && !norm.Contains("/obj/", StringComparison.OrdinalIgnoreCase);
            });
        if (csCount >= ScaleSplitFileThreshold)
        {
            findings.Add(new Finding(
                "test-project-oversized",
                $"Test project '{projectName}' holds {csCount} C# files (threshold {ScaleSplitFileThreshold}); split into TestKit, per-module, and CrossModule/Flows projects.",
                csproj,
                1,
                projectName));
        }
    }

    private static void CheckProhibitedPackages(XDocument doc, string projectName, string csproj, List<Finding> findings)
    {
        foreach (var pkg in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
        {
            var id = pkg.Attribute("Include")?.Value?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            if (ProhibitedExactPackages.Any(banned => string.Equals(id, banned, StringComparison.OrdinalIgnoreCase))
                || ProhibitedPrefixes.Any(prefix => id!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                findings.Add(new Finding(
                    "test-package-unauthorized",
                    $"Test project '{projectName}' references prohibited package '{id}'.",
                    csproj,
                    1,
                    id));
            }
        }
    }

    private static void CheckDependencyBoundaries(XDocument doc, string product, string projectName, string csproj, List<Finding> findings)
    {
        var parts = projectName.Split('.');
        if (parts.Length != 3)
        {
            return;
        }

        var prefix = product.Length > 0 ? product : parts[0];
        var scope = parts[1];
        var plane = parts[2];

        if (string.Equals(plane, "TestKit", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var rawRefs = doc.Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Replace('\\', '/'))
            .ToList();

        var refs = rawRefs
            .Select(v => Path.GetFileNameWithoutExtension(v))
            .ToList();

        var isRulebookUnit = string.Equals(scope, "Rulebooks", StringComparison.OrdinalIgnoreCase)
            || rawRefs.Any(v =>
                v.Contains("/Rulebooks/", StringComparison.OrdinalIgnoreCase)
                && string.Equals(Path.GetFileNameWithoutExtension(v), $"{prefix}.{scope}", StringComparison.OrdinalIgnoreCase));

        foreach (var target in refs)
        {
            var allowed = true;
            string? reason = null;

            if (string.Equals(plane, "UnitTests", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(scope, "Kernel", StringComparison.OrdinalIgnoreCase))
                {
                    allowed = string.Equals(target, $"{prefix}.Kernel", StringComparison.OrdinalIgnoreCase);
                    reason = $"Kernel UnitTests may reference only '{prefix}.Kernel'.";
                }
                else if (isRulebookUnit)
                {
                    allowed = target.StartsWith($"{prefix}.Rulebooks", StringComparison.OrdinalIgnoreCase)
                        || target.StartsWith($"{prefix}.{scope}", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(target, $"{prefix}.Kernel", StringComparison.OrdinalIgnoreCase);
                    reason = "Rulebook UnitTests may reference only rulebook assemblies and Kernel.";
                }
                else
                {
                    allowed = string.Equals(target, $"{prefix}.{scope}", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(target, $"{prefix}.{scope}.Contracts", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(target, $"{prefix}.Kernel", StringComparison.OrdinalIgnoreCase);
                    reason = $"Per-module UnitTests '{projectName}' may reference only '{prefix}.{scope}', its Contracts, and '{prefix}.Kernel'.";
                }
            }
            else if (string.Equals(plane, "IntegrationTests", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(scope, "CrossModule", StringComparison.OrdinalIgnoreCase))
            {
                allowed = string.Equals(target, $"{prefix}.IntegrationTests.TestKit", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(target, $"{prefix}.{scope}", StringComparison.OrdinalIgnoreCase)
                    || target.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(target, $"{prefix}.Kernel", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(target, $"{prefix}.Platform", StringComparison.OrdinalIgnoreCase);
                reason = $"Per-module IntegrationTests '{projectName}' may reference only TestKit, its own module, Contracts, Kernel, and Platform.";
            }
            else if (string.Equals(plane, "AcceptanceTests", StringComparison.OrdinalIgnoreCase))
            {
                allowed = string.Equals(target, $"{prefix}.AcceptanceTests.TestKit", StringComparison.OrdinalIgnoreCase)
                    || target.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase);
                reason = $"AcceptanceTests '{projectName}' may reference only AcceptanceTests.TestKit and Contracts (HTTP contract boundary).";
            }

            if (!allowed)
            {
                findings.Add(new Finding(
                    "test-project-dependency-drift",
                    $"Test project '{projectName}' references '{target}'. {reason}",
                    csproj,
                    1,
                    target));
            }
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615

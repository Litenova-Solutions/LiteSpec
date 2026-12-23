using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace LiteSpec.Analyzers.Tests.Packaging;

/// <summary>Tests for the Lock 1 transitive packaging of the LiteSpec.Analyzers package.</summary>
public sealed class AnalyzerPackagingTests
{
    /// <summary>The transitive props carry no WarningsNotAsErrors carve-out for traceability rules.</summary>
    [Fact(DisplayName = "Transitive props carry no WarningsNotAsErrors carve-out")]
    public void PropsCarryNoWarningsNotAsErrorsCarveOut()
    {
        var props = File.ReadAllText(PackagingFile("LiteSpec.Analyzers.props"));

        Assert.DoesNotContain("WarningsNotAsErrors", props);
        Assert.Contains("<CompilerVisibleProperty Include=\"LiteSpecRoot\" />", props);
        Assert.Contains("<CompilerVisibleProperty Include=\"LiteSpecProjectFile\" />", props);
        Assert.Contains(
            "<AdditionalFiles Include=\"$(LiteSpecProjectDirectory)/generated/litespec-model.json\" />",
            props);
    }

    /// <summary>The transitive globalconfig sets every descriptor rule to error severity.</summary>
    [Fact(DisplayName = "Globalconfig sets every descriptor rule to error")]
    public void GlobalconfigSetsEveryDescriptorRuleToError()
    {
        var globalconfig = File.ReadAllText(PackagingFile("LiteSpec.Analyzers.globalconfig"));

        Assert.Contains("is_global = true", globalconfig);
        Assert.Contains("global_level = -100", globalconfig);
        foreach (var id in DescriptorIds())
        {
            Assert.Contains($"dotnet_diagnostic.{id}.severity = error", globalconfig);
        }
    }

    /// <summary>The transitive targets run the bridge freshness and severity override checks before CoreCompile.</summary>
    [Fact(DisplayName = "Targets run bridge freshness and severity override checks before CoreCompile")]
    public void TargetsRunChecksBeforeCoreCompile()
    {
        var targets = File.ReadAllText(PackagingFile("LiteSpec.Analyzers.targets"));

        Assert.Contains("<GlobalAnalyzerConfigFiles Include=\"$(MSBuildThisFileDirectory)LiteSpec.Analyzers.globalconfig\" />", targets);
        Assert.Contains("Name=\"LiteSpecCheckBridgeFreshness\"", targets);
        Assert.Contains("Name=\"LiteSpecCheckSeverityOverrides\"", targets);
        Assert.Contains("Code=\"LS5020\"", targets);
        Assert.Contains("Code=\"LS5019\"", targets);
        Assert.Equal(2, Regex.Count(targets, "BeforeTargets=\"CoreCompile\""));
    }

    /// <summary>Reads the every active descriptor identifier from the analyzer sources.</summary>
    /// <returns>The distinct descriptor identifiers found in the descriptor sources.</returns>
    private static IEnumerable<string> DescriptorIds()
    {
        var root = RepositoryRoot();
        var sources = new[]
        {
            Path.Combine(root, "apps", "analyzers", "src", "LiteSpec.Analyzers", "Rules", "Descriptors.cs"),
            Path.Combine(root, "apps", "analyzers", "src", "LiteSpec.Analyzers", "Generation", "GeneratorDiagnostics.cs"),
        };
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(source), "\"(LS[0-9]{4})\""))
            {
                ids.Add(match.Groups[1].Value);
            }
        }

        return ids;
    }

    /// <summary>Resolves one file from the analyzer transitive packaging folder.</summary>
    /// <param name="fileName">The packaging file name.</param>
    /// <returns>The full path of the packaging file.</returns>
    private static string PackagingFile(string fileName) =>
        Path.Combine(
            RepositoryRoot(),
            "apps",
            "analyzers",
            "src",
            "LiteSpec.Analyzers",
            "buildTransitive",
            fileName);

    /// <summary>Finds the repository root by walking up from this test file to the solution.</summary>
    /// <param name="sourceFile">The path of this test file, supplied by the compiler.</param>
    /// <returns>The repository root directory.</returns>
    private static string RepositoryRoot([CallerFilePath] string sourceFile = "")
    {
        var directory = Path.GetDirectoryName(sourceFile) ?? string.Empty;
        while (!File.Exists(Path.Combine(directory, "LiteSpec.slnx")))
        {
            directory = Path.GetDirectoryName(directory) ?? string.Empty;
            Assert.NotEmpty(directory);
        }

        return directory;
    }
}

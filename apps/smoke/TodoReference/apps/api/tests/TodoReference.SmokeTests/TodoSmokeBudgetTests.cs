using Xunit;

namespace TodoReference.SmokeTests;

/// <summary>
///     Enforces the permanent hard size budget of the Slim Todo Reference App so the
///     end-to-end smoke suite never bloats beyond 2 modules, 3 aggregates, 8 use cases,
///     and 25 hand-written C# source files under <c>apps/api/src/</c>.
/// </summary>
public sealed class TodoSmokeBudgetTests
{
    /// <summary>Maximum allowed modules under <c>apps/api/src/Modules/</c> and <c>.litespec/behavior/modules/</c>.</summary>
    public const int MaxModules = 2;

    /// <summary>Maximum allowed aggregates across all modules.</summary>
    public const int MaxAggregates = 3;

    /// <summary>Maximum allowed use cases across all modules.</summary>
    public const int MaxUseCases = 8;

    /// <summary>Maximum allowed hand-written C# source files under <c>apps/api/src/</c>.</summary>
    public const int MaxHandWrittenSourceFiles = 25;

    /// <summary>Enforces the 2-module ceiling.</summary>
    [Fact]
    public void ModuleCountStaysWithinHardBudget()
    {
        var root = SmokeRoot();
        var srcModules = Directory.GetDirectories(Path.Combine(root, "apps", "api", "src", "Modules"))
            .Where(dir => Directory.GetFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly).Length > 0)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        var specModules = Directory.GetFiles(
            Path.Combine(root, ".litespec", "behavior", "modules"),
            "module.yaml",
            SearchOption.AllDirectories);

        Assert.True(
            srcModules.Count <= MaxModules,
            $"TodoReference exceeded max modules ({srcModules.Count} > {MaxModules}): {string.Join(", ", srcModules)}");
        Assert.True(
            specModules.Length <= MaxModules,
            $"TodoReference exceeded max spec modules ({specModules.Length} > {MaxModules}).");
    }

    /// <summary>Enforces the 3-aggregate ceiling.</summary>
    [Fact]
    public void AggregateCountStaysWithinHardBudget()
    {
        var root = SmokeRoot();
        var aggregates = Directory.GetFiles(
            Path.Combine(root, ".litespec", "behavior", "modules"),
            "aggregate.yaml",
            SearchOption.AllDirectories);

        Assert.True(
            aggregates.Length <= MaxAggregates,
            $"TodoReference exceeded max aggregates ({aggregates.Length} > {MaxAggregates}).");
    }

    /// <summary>Enforces the 8-use-case ceiling.</summary>
    [Fact]
    public void UseCaseCountStaysWithinHardBudget()
    {
        var root = SmokeRoot();
        var useCases = Directory.GetFiles(
                Path.Combine(root, ".litespec", "behavior", "modules"),
                "*.yaml",
                SearchOption.AllDirectories)
            .Where(path => path.Contains($"{Path.DirectorySeparatorChar}use-cases{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        Assert.True(
            useCases.Count <= MaxUseCases,
            $"TodoReference exceeded max use cases ({useCases.Count} > {MaxUseCases}).");
    }

    /// <summary>Enforces the 25 hand-written C# source file ceiling under <c>apps/api/src/</c>.</summary>
    [Fact]
    public void HandWrittenSourceFileCountStaysWithinHardBudget()
    {
        var root = SmokeRoot();
        var srcRoot = Path.Combine(root, "apps", "api", "src");
        var handWritten = Directory.GetFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .Where(path => !IsBuildArtifactPath(path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            handWritten.Count <= MaxHandWrittenSourceFiles,
            $"TodoReference exceeded max hand-written C# source files ({handWritten.Count} > {MaxHandWrittenSourceFiles}):\n"
            + string.Join('\n', handWritten.Select(p => Path.GetRelativePath(root, p))));
    }

    private static bool IsBuildArtifactPath(string path)
    {
        var segments = path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(segment =>
            string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase));
    }

    private static string SmokeRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, ".litespec", "project.yaml")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException($"Could not locate TodoReference root from '{AppContext.BaseDirectory}'.");
    }
}

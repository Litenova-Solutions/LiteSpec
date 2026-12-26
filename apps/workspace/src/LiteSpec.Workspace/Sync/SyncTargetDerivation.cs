using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>Derives convention-driven sync targets and product namespaces from consumer configuration.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncTargetDerivation
{
    /// <summary>Derives all applicable convention-driven sync targets from the consumer configuration.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The derived sync targets in canonical order.</returns>
    public static IReadOnlyList<SyncTarget> DeriveTargets(ConsumerConfig config)
    {
        if (string.Equals(config.Shape, "records-only", StringComparison.Ordinal))
        {
            return [];
        }

        var targets = new List<SyncTarget>();
        var product = DeriveProductNamespace(config);
        var persistence = PersistenceResolution.Resolve(config);
        var dialect = persistence.Dialect;

        if (config.Stacks.Contains("dotnet", StringComparer.OrdinalIgnoreCase))
        {
            var modulePath = $"apps/api/src/Modules/{product}.{{Module}}";
            var moduleNamespace = $"{product}.{{Module}}";

            void AddModule(string kind) => targets.Add(new SyncTarget(kind, "dotnet", modulePath, moduleNamespace, dialect));

            AddModule("refusal-codes");
            AddModule("permissions");
            AddModule("event-decisions");
            AddModule("closed-sets");
            AddModule("module-wiring");
            AddModule("outbox-wiring");
            AddModule("telemetry-wiring");
            AddModule("persistence-registry");
            AddModule("aggregate-transitions");
            AddModule("typed-ids");
            AddModule("aggregate-states");
            AddModule("aggregate-transition-guards");
            AddModule("domain-events");
            AddModule("domain-exceptions");
            AddModule("contract-events");
            AddModule("rule-tables");
            AddModule("use-case-messages");
            AddModule("validators");
            AddModule("pipeline-definitions");
            AddModule("parsers");
            AddModule("context-loaders");
            AddModule("command-handlers");
            AddModule("sweep-persistence");
            AddModule("query-handlers");
            AddModule("reaction-dispatch");
            AddModule("process-dispatch");
            AddModule("recurring-jobs");
            AddModule("notifications");
            AddModule("settings-accessors");
            AddModule("efcore-repositories");
            AddModule("efcore-configurations");
            AddModule("read-models");
            AddModule("read-model-projectors");
            AddModule("cross-module-readers");
            AddModule("scope-owners-and-erasers");

            if (StoredContractsTarget(config, product, dialect) is { } storedContracts)
            {
                targets.Add(storedContracts);
            }

            AddModule("webapi-transport");
            AddModule("external-systems");

            if (config.Extensions.Contains("ai-mcp", StringComparer.OrdinalIgnoreCase))
            {
                AddModule("mcp-tools");
            }

            targets.Add(new SyncTarget("cast", "dotnet", $"apps/api/src/{product}.Platform/Http", $"{product}.Platform.Http", dialect));
            targets.Add(new SyncTarget("calculation-examples", "dotnet", $"apps/api/tests/{product}.{{Module}}.Verification/Calculations", $"{product}.{{Module}}.Verification.Calculations", dialect));
        }

        if (config.Stacks.Contains("svelte", StringComparer.OrdinalIgnoreCase))
        {
            var svelteFrontends = config.Frontends.Where(frontend => frontend.Platform == "svelte").ToList();
            if (svelteFrontends.Count == 0)
            {
                targets.Add(new SyncTarget("svelte-use-case-hooks", "svelte", "apps/web/src/lib/hooks", "", ""));
                targets.Add(new SyncTarget("screen-data-slices", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("screen-forms", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("screen-shells", "svelte", "apps/web/src/lib/screens/{screen}", "", ""));
                targets.Add(new SyncTarget("cast", "svelte", "apps/web/src/lib/app/dev", "", ""));
            }
            else
            {
                var sharedHooks = config.DeclaredApiClientRoot is not null;
                var hooksEmitted = false;
                foreach (var frontend in svelteFrontends)
                {
                    var rel = PathText.Relative(config.Root, frontend.Path).Replace('\\', '/').TrimEnd('/');
                    if (!sharedHooks || !hooksEmitted)
                    {
                        targets.Add(new SyncTarget("svelte-use-case-hooks", "svelte", $"{rel}/src/lib/hooks", "", ""));
                        hooksEmitted = true;
                    }

                    targets.Add(new SyncTarget("screen-data-slices", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("screen-forms", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("screen-shells", "svelte", $"{rel}/src/lib/screens/{{screen}}", "", ""));
                    targets.Add(new SyncTarget("cast", "svelte", $"{rel}/src/lib/app/dev", "", ""));
                }
            }
        }

        return targets;
    }

    /// <summary>Derives the PascalCase product root namespace from <c>project.name</c>, kernel root, or module folders.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <returns>The PascalCase product namespace stem.</returns>
    public static string DeriveProductNamespace(ConsumerConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.KernelRoot))
        {
            var leaf = Path.GetFileName(config.KernelRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (leaf.EndsWith(".Kernel", StringComparison.Ordinal) && leaf.Length > ".Kernel".Length && !leaf.Contains('*', StringComparison.Ordinal))
            {
                return leaf[..^".Kernel".Length];
            }
        }

        foreach (var moduleRoot in config.ModulesRoots)
        {
            var leaf = Path.GetFileName(moduleRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var dot = leaf.IndexOf('.');
            if (dot > 0 && !leaf[..dot].Contains('*', StringComparison.Ordinal))
            {
                return leaf[..dot];
            }
        }

        if (!string.IsNullOrWhiteSpace(config.ProjectName))
        {
            var sanitized = string.Concat(
                config.ProjectName
                    .Split([' ', '\t', '-', '_', '.', '/'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => new string(part.Where(char.IsLetterOrDigit).ToArray()))
                    .Where(part => part.Length > 0)
                    .Select(SyncNaming.Pascal));
            if (sanitized.Length > 0)
            {
                return sanitized;
            }
        }

        return "App";
    }

    /// <summary>The derived stored-contracts target when a Platform or single modules project anchors it on disk.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="product">The PascalCase product namespace stem.</param>
    /// <param name="dialect">The persistence dialect of the derived dotnet targets.</param>
    /// <returns>The stored-contracts target, or null when neither project stands on disk.</returns>
    private static SyncTarget? StoredContractsTarget(ConsumerConfig config, string product, string dialect)
    {
        if (config.ModulesRoots.Count == 1
            && SourceRoots.IsSingleModulesProject(config.ModulesRoots[0])
            && Directory.Exists(config.ModulesRoots[0]))
        {
            return PersistenceTargetOf(config, config.ModulesRoots[0], dialect);
        }

        foreach (var platformFolder in PlatformFolderCandidatesOf(config, product))
        {
            if (IsPlatformFolder(platformFolder)
                && !ModulesReferencePlatform(config, platformFolder)
                && PersistenceTargetOf(config, platformFolder, dialect) is { } platformTarget)
            {
                return platformTarget;
            }
        }

        if (string.Equals(product, "__NAMESPACE__", StringComparison.Ordinal))
        {
            return new SyncTarget(
                "stored-contracts",
                "dotnet",
                $"apps/api/src/{product}.Platform/Persistence",
                $"{product}.Platform.Persistence",
                dialect);
        }

        return null;
    }

    /// <summary>Whether separate module projects under <c>Modules/</c> reference the Platform project.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="platformFolder">The candidate Platform project folder.</param>
    /// <returns>True when at least one module project file references the Platform project.</returns>
    private static bool ModulesReferencePlatform(ConsumerConfig config, string platformFolder)
    {
        var platformCsproj = Directory.EnumerateFiles(platformFolder, "*.csproj").FirstOrDefault();
        if (platformCsproj is null)
        {
            return false;
        }

        var platformFileName = Path.GetFileName(platformCsproj);
        var modulesContainer = Path.Combine(config.Root, "apps", "api", "src", "Modules");
        if (!Directory.Exists(modulesContainer))
        {
            return false;
        }

        try
        {
            foreach (var csproj in Directory.EnumerateFiles(modulesContainer, "*.csproj", SearchOption.AllDirectories))
            {
                if (File.ReadAllText(csproj).Contains(platformFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Whether a candidate Platform folder exists and is not a cast-only Http output folder.</summary>
    /// <param name="folder">The absolute candidate project folder.</param>
    /// <returns>True when the folder exists as a Platform project root.</returns>
    private static bool IsPlatformFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            var files = Directory.GetFiles(folder);
            var dirs = Directory.GetDirectories(folder);
            if (files.Length == 0
                && dirs.Length == 1
                && string.Equals(Path.GetFileName(dirs[0]), "Http", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The stored-contracts target at one project folder.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="folder">The absolute project folder holding the target.</param>
    /// <param name="dialect">The persistence dialect of the derived dotnet targets.</param>
    /// <returns>The stored-contracts target at the folder, or null when the folder names no usable relative path.</returns>
    private static SyncTarget? PersistenceTargetOf(ConsumerConfig config, string folder, string dialect)
    {
        var leaf = FolderLeafOf(folder);
        var relative = PathText.Relative(config.Root, folder).Replace('\\', '/').TrimEnd('/');

        if (leaf.Length == 0
            || relative.Length == 0
            || relative.StartsWith("../", StringComparison.Ordinal)
            || string.Equals(relative, "..", StringComparison.Ordinal))
        {
            return null;
        }

        return new SyncTarget(
            "stored-contracts",
            "dotnet",
            $"{relative}/Persistence",
            $"{leaf}.Persistence",
            dialect);
    }

    /// <summary>The candidate Platform project folders in preference order.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="product">The PascalCase product namespace stem.</param>
    /// <returns>The candidate Platform folder paths, most preferred first.</returns>
    private static List<string> PlatformFolderCandidatesOf(ConsumerConfig config, string product)
    {
        var candidates = new List<string>();

        void Add(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder)
                && !candidates.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                candidates.Add(folder);
            }
        }

        var configured = config.PlatformRoot;

        if (!string.IsNullOrWhiteSpace(configured)
            && !configured.Contains('*', StringComparison.Ordinal))
        {
            Add(string.IsNullOrWhiteSpace(config.Root)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(configured, config.Root));
        }
        else if (!string.IsNullOrWhiteSpace(configured))
        {
            var fullPattern = string.IsNullOrWhiteSpace(config.Root)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(configured, config.Root);
            var leafPattern = FolderLeafOf(fullPattern);
            var star = leafPattern.IndexOf('*');
            var parent = Path.GetDirectoryName(fullPattern);

            if (star >= 0
                && parent is { Length: > 0 }
                && !parent.Contains('*', StringComparison.Ordinal)
                && Directory.Exists(parent))
            {
                var prefix = leafPattern[..star];
                var suffix = leafPattern[(star + 1)..];
                var preferredLeaf = $"{product}.Platform";

                foreach (var folder in Directory.GetDirectories(parent)
                    .Where(folder =>
                    {
                        var leaf = FolderLeafOf(folder);
                        return leaf.StartsWith(prefix, StringComparison.Ordinal)
                            && leaf.EndsWith(suffix, StringComparison.Ordinal);
                    })
                    .OrderBy(folder => string.Equals(FolderLeafOf(folder), preferredLeaf, StringComparison.Ordinal) ? 0 : 1)
                    .ThenBy(folder => FolderLeafOf(folder), StringComparer.Ordinal))
                {
                    Add(folder);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(config.Root))
        {
            Add(Path.GetFullPath(Path.Combine(config.Root, "apps", "api", "src", $"{product}.Platform")));
        }

        return candidates;
    }

    /// <summary>The leaf folder name of one absolute folder path, without a trailing separator.</summary>
    /// <param name="folder">The absolute folder path.</param>
    /// <returns>The leaf folder name, or empty when the path names none.</returns>
    private static string FolderLeafOf(string folder) =>
        Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? string.Empty;
}

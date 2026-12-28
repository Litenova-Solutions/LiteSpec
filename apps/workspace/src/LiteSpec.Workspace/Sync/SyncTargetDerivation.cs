using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>Derives deterministic convention-driven sync targets and product namespaces from consumer configuration.</summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncTargetDerivation
{
    /// <summary>Derives the lean deterministic sync targets from the consumer configuration.</summary>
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
            var modulePath = DeriveModulePath(config, product);
            var moduleNamespace = $"{product}.{{Module}}";

            targets.Add(new SyncTarget("refusal-codes", "dotnet", modulePath, moduleNamespace, dialect));
            targets.Add(new SyncTarget("permissions", "dotnet", modulePath, moduleNamespace, dialect));
            targets.Add(new SyncTarget("typed-ids", "dotnet", modulePath, moduleNamespace, dialect));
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

    /// <summary>
    ///     Derives the consumer-relative .NET module folder pattern: uses <c>apps/api/Modules/{Module}/{Product}.{Module}</c>
    ///     when the workspace places per-module folders directly under <c>apps/api/Modules/</c>, otherwise
    ///     <c>apps/api/src/Modules/{Product}.{Module}</c>.
    /// </summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="product">The PascalCase product namespace stem.</param>
    /// <returns>The module folder pattern containing <c>{Module}</c>.</returns>
    private static string DeriveModulePath(ConsumerConfig config, string product)
    {
        if (!string.IsNullOrWhiteSpace(config.Root))
        {
            var directModules = Path.Combine(config.Root, "apps", "api", "Modules");
            if (Directory.Exists(directModules))
            {
                return $"apps/api/Modules/{{Module}}/{product}.{{Module}}";
            }

            foreach (var root in config.ModulesRoots)
            {
                var relative = PathText.Relative(config.Root, root).Replace('\\', '/');
                if (relative.StartsWith("apps/api/Modules/", StringComparison.OrdinalIgnoreCase))
                {
                    return $"apps/api/Modules/{{Module}}/{product}.{{Module}}";
                }
            }
        }

        return $"apps/api/src/Modules/{product}.{{Module}}";
    }
}

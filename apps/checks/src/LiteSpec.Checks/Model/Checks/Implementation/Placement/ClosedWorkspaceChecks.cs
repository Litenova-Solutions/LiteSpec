using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed workspace check: the repository root, the <c>.litespec/</c> root, and the <c>packages/</c> folder hold only their built-in entries, the roots the project file declares, and the entries <c>workspace.entries</c> declares; a structure extension that matches no folder on disk is unused.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
internal static class ClosedWorkspaceChecks
{
    /// <summary>Built-in entries at the repository root that every closed workspace admits without a declaration.</summary>
    private static readonly HashSet<string> BuiltInRootNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".gitignore", ".gitattributes", ".editorconfig", ".globalconfig", ".litespec", ".agents",
        ".github", ".dockerignore", ".nvmrc", ".node-version", ".npmrc", ".prettierignore", ".eslintignore",
        "AGENTS.md", "CLAUDE.md", "README.md", "LICENSE", "LICENSE.md", "LICENSE.txt", "apps", "deploy", "packages",
        "global.json", "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
        "nuget.config", "NuGet.Config", "package.json", "node_modules", "pnpm-workspace.yaml", "pnpm-lock.yaml",
        "package-lock.json", "yarn.lock", "bun.lock", "bun.lockb", "tsconfig.json", "tsconfig.base.json",
        "eslint.config.js", "eslint.config.mjs", "eslint.config.ts", ".idea", ".vs", ".DS_Store",
        "Thumbs.db", "desktop.ini",
        ".claude", ".config", ".githooks", ".vscode", ".litespec-baseline.json", "baseline.json",
        "Dockerfile", "compose.yaml", "compose.yml", "docker-compose.yaml", "docker-compose.yml", "Makefile",
    };

    /// <summary>Built-in entries directly under <c>.litespec/</c>: the project files, the record layer folders, and the generated folders.</summary>
    private static readonly HashSet<string> BuiltInLiteSpecNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "project.yaml", "glossary.yaml", "product.yaml", "cast.yaml", "ui-registry.lock.yaml", ".gitignore",
        "product.md", "cast.md", "glossary.md", "baseline.json",
        "intent", "behavior", "implementation", "proof", "governance",
        "model", "book", "verify", "audit", "explore", "generated", ".cache",
    };

    /// <summary>
    ///     Reports every direct child of the repository root, of <c>.litespec/</c>, and of <c>packages/</c>
    ///     that no built-in set, declared root, or <c>workspace.entries</c> declaration admits, and every
    ///     structure extension that matches no folder on disk.
    /// </summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    public static void Run(ProjectModel model, List<Finding> findings)
    {
        var config = model.Config;
        var root = config.Root;

        if (!Directory.Exists(root))
        {
            return;
        }

        CheckRootChildren(config, findings);
        CheckLiteSpecChildren(config, findings);
        CheckPackages(config, findings);
        CheckUnusedExtensions(config, findings);
    }

    /// <summary>Reports every direct child of the repository root outside the built-in root set, the declared roots, the declared solution file, and <c>workspace.entries</c>.</summary>
    /// <param name="config">The consumer configuration that holds the root and every declared root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRootChildren(ConsumerConfig config, List<Finding> findings)
    {
        var declaredFirst = DeclaredRelativePaths(config)
            .Select(FirstSegment)
            .Where(segment => segment.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var solutionName = DeclaredSolutionName(config);

        foreach (var child in EnumerateChildren(config.Root, config.Root, findings))
        {
            var name = Path.GetFileName(child);

            if (BuiltInRootNames.Contains(name)
                || name.StartsWith(".prettierrc", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("-baseline.json", StringComparison.OrdinalIgnoreCase)
                || declaredFirst.Contains(name)
                || (solutionName is not null && string.Equals(name, solutionName, StringComparison.OrdinalIgnoreCase))
                || IsDeclaredWorkspaceEntry(config, name))
            {
                continue;
            }

            findings.Add(new Finding(
                "workspace-entry-undeclared",
                $"Workspace entry '{name}' at the repository root is not in the built-in root set, is not named by a declared root in the project file, and is not declared in workspace.entries.",
                child,
                1,
                null));
        }
    }

    /// <summary>Reports every direct child of <c>.litespec/</c> outside the built-in <c>.litespec/</c> set, the declared roots, and <c>workspace.entries</c>.</summary>
    /// <param name="config">The consumer configuration that holds the root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLiteSpecChildren(ConsumerConfig config, List<Finding> findings)
    {
        var folder = Path.Combine(config.Root, ".litespec");

        if (!Directory.Exists(folder))
        {
            return;
        }

        var declared = DeclaredRelativePaths(config);

        foreach (var child in EnumerateChildren(folder, config.Root, findings))
        {
            var name = Path.GetFileName(child);
            var relative = ".litespec/" + name;

            if (BuiltInLiteSpecNames.Contains(name)
                || declared.Any(path => IsAtOrUnder(path, relative))
                || IsDeclaredWorkspaceEntry(config, relative)
                || IsDeclaredWorkspaceEntry(config, name))
            {
                continue;
            }

            findings.Add(new Finding(
                "workspace-entry-undeclared",
                $"Workspace entry '{relative}' is outside the closed .litespec/ root set and is not declared in workspace.entries.",
                child,
                1,
                null));
        }
    }

    /// <summary>Reports every folder under <c>packages/</c> that holds a <c>package.json</c> no declared root or <c>workspace.entries</c> declaration names.</summary>
    /// <param name="config">The consumer configuration that holds the root and every declared root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPackages(ConsumerConfig config, List<Finding> findings)
    {
        var folder = Path.Combine(config.Root, "packages");

        if (!Directory.Exists(folder))
        {
            return;
        }

        var declared = DeclaredRelativePaths(config);

        foreach (var child in EnumerateChildren(folder, config.Root, findings))
        {
            if (!Directory.Exists(child) || !File.Exists(Path.Combine(child, "package.json")))
            {
                continue;
            }

            var name = Path.GetFileName(child);
            var relative = "packages/" + name;

            if (declared.Any(path => IsAtOrUnder(path, relative))
                || IsDeclaredWorkspaceEntry(config, relative))
            {
                continue;
            }

            findings.Add(new Finding(
                "workspace-entry-undeclared",
                $"Workspace entry '{relative}' holds a package.json that no declared root names and workspace.entries does not declare.",
                child,
                1,
                null));
        }
    }

    /// <summary>Reports every structure extension that matches no folder on disk, when the project holds an <c>apps/</c> directory.</summary>
    /// <param name="config">The consumer configuration that holds the root and the declared extensions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUnusedExtensions(ConsumerConfig config, List<Finding> findings)
    {
        if (!Directory.Exists(Path.Combine(config.Root, "apps")))
        {
            return;
        }

        var projectFile = ConsumerRoot.ProjectFile(config.Root);

        foreach (var extension in config.StructureExtensions)
        {
            if (FolderMatchesPattern(config.Root, extension.Path))
            {
                continue;
            }

            findings.Add(new Finding(
                "extension-unused",
                $"Structure extension '{extension.Path}' matches no folder on disk, so the extension admits nothing.",
                projectFile,
                1,
                null));
        }
    }

    /// <summary>The direct children of one folder in ordinal name order, or none when the folder cannot be read.</summary>
    /// <param name="folder">The folder to enumerate.</param>
    /// <param name="root">The consumer root, for the relative folder name in a finding.</param>
    /// <param name="findings">The list that receives a folder-unreachable finding when enumeration fails.</param>
    /// <returns>The child file and folder paths in ordinal name order.</returns>
    private static List<string> EnumerateChildren(string folder, string root, List<Finding> findings)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(folder)
                .OrderBy(child => Path.GetFileName(child), StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            findings.Add(new Finding(
                "folder-unreachable",
                $"Folder '{RelativeText(folder, root)}' cannot be read, so its children were not checked by the closed workspace walk.",
                folder,
                1,
                null));

            return [];
        }
    }

    /// <summary>Every declared root of the project file as a repository-relative forward-slash path.</summary>
    /// <param name="config">The consumer configuration that holds every declared root.</param>
    /// <returns>The relative declared paths, with wildcards emptied by resolution.</returns>
    private static List<string> DeclaredRelativePaths(ConsumerConfig config)
    {
        var paths = new List<string>();

        void Add(string? absolute)
        {
            if (string.IsNullOrEmpty(absolute))
            {
                return;
            }

            var relative = RelativeText(absolute, config.Root);

            if (relative.Length > 0 && !relative.StartsWith("../", StringComparison.Ordinal) && relative != "..")
            {
                paths.Add(relative);
            }
        }

        void AddDeclared(string? declared)
        {
            if (string.IsNullOrEmpty(declared))
            {
                return;
            }

            Add(Path.IsPathRooted(declared) ? declared : Path.Combine(config.Root, declared));
        }

        foreach (var path in config.ModulesRoots) { Add(path); }
        foreach (var path in config.WebApiRoots) { Add(path); }
        foreach (var path in config.WorkerRoots) { Add(path); }
        Add(config.KernelRoot);
        Add(config.PlatformRoot);
        foreach (var path in config.TestRoots) { Add(path); }
        foreach (var path in config.SeedRoots) { Add(path); }
        foreach (var path in config.RecordRoots) { Add(path); }
        Add(config.GlossaryPath);
        Add(config.BehaviorDocs);
        foreach (var path in config.ScreenshotGalleries) { Add(path); }
        Add(config.SharedUiPackageRoot);
        Add(config.DeclaredApiClientRoot);
        Add(config.ApiClientSrc);
        Add(config.ContractPath);
        foreach (var path in config.Sboms) { Add(path); }
        foreach (var path in config.Alerts) { Add(path); }
        foreach (var path in config.Operations) { Add(path); }
        Add(config.CheckResultsDir);
        Add(config.TestResultsDir);
        Add(config.TemplateStore);

        foreach (var target in config.Sync)
        {
            AddDeclared(target.Path);
        }

        if (config.Verify.Ui is { } verifyUi)
        {
            AddDeclared(verifyUi.StorageState);
            AddDeclared(verifyUi.Routes);
        }

        if (config.Verify.Production is { } production)
        {
            AddDeclared(production.Compose);
            AddDeclared(production.EnvFile);
        }

        foreach (var frontend in config.Frontends)
        {
            Add(frontend.Path);
            Add(frontend.RouteSuite);
            Add(frontend.VisualGoldens);

            if (frontend.Client is { } client)
            {
                Add(client.Contract);
                Add(client.Generated);
            }
        }

        if (config.UiPackage is { } package)
        {
            Add(package.Path);
        }

        return paths;
    }

    /// <summary>The file name of the declared solution when it sits at the repository root, or null when none is declared there.</summary>
    /// <param name="config">The consumer configuration that holds the declared solution path.</param>
    /// <returns>The solution file name, or null.</returns>
    private static string? DeclaredSolutionName(ConsumerConfig config)
    {
        if (config.DotnetSolution.Length == 0)
        {
            return null;
        }

        var relative = RelativeText(config.DotnetSolution, config.Root);

        return relative.Contains('/')
            ? null
            : Path.GetFileName(config.DotnetSolution);
    }

    /// <summary>Whether a <c>workspace.entries</c> declaration admits a repository-relative candidate path.</summary>
    /// <param name="config">The consumer configuration that holds the declared entries.</param>
    /// <param name="relativePath">The repository-relative candidate path with forward slashes.</param>
    /// <returns>True when an entry equals the candidate or names a path under it.</returns>
    private static bool IsDeclaredWorkspaceEntry(ConsumerConfig config, string relativePath)
    {
        var candidate = StructureExtensionConfig.Normalize(relativePath);

        return config.WorkspaceEntries.Any(entry =>
        {
            var declared = StructureExtensionConfig.Normalize(entry.Path);
            return string.Equals(declared, candidate, StringComparison.OrdinalIgnoreCase)
                || declared.StartsWith(candidate + "/", StringComparison.OrdinalIgnoreCase);
        });
    }

    /// <summary>Whether one relative path equals another or sits under it.</summary>
    /// <param name="path">The relative path to test.</param>
    /// <param name="ancestor">The relative ancestor path.</param>
    /// <returns>True when the path equals the ancestor or sits under it.</returns>
    private static bool IsAtOrUnder(string path, string ancestor) =>
        string.Equals(path, ancestor, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(ancestor + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>The first segment of a relative forward-slash path.</summary>
    /// <param name="path">The relative path.</param>
    /// <returns>The first segment, or empty when the path holds none.</returns>
    private static string FirstSegment(string path)
    {
        var slash = path.IndexOf('/');
        return slash < 0 ? path : path[..slash];
    }

    /// <summary>Whether a declared folder pattern with optional single-segment wildcards matches a folder on disk.</summary>
    /// <param name="root">The consumer root the pattern resolves against.</param>
    /// <param name="pattern">The relative folder pattern with forward slashes.</param>
    /// <returns>True when at least one folder matches the whole pattern.</returns>
    private static bool FolderMatchesPattern(string root, string pattern)
    {
        var segments = StructureExtensionConfig.Normalize(pattern)
            .Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = new List<string> { root };

        foreach (var segment in segments)
        {
            var next = new List<string>();

            foreach (var folder in current)
            {
                if (!segment.Contains('*') && !segment.Contains('?'))
                {
                    next.Add(Path.Combine(folder, segment));
                    continue;
                }

                if (!Directory.Exists(folder))
                {
                    continue;
                }

                foreach (var child in Directory.EnumerateDirectories(folder))
                {
                    if (StructureExtensionConfig.MatchesGlob(segment, Path.GetFileName(child)))
                    {
                        next.Add(child);
                    }
                }
            }

            current = next;

            if (current.Count == 0)
            {
                return false;
            }
        }

        return current.Any(Directory.Exists);
    }

    /// <summary>The path from the consumer root with forward slashes.</summary>
    /// <param name="path">The absolute path to read.</param>
    /// <param name="root">The consumer root.</param>
    /// <returns>The relative forward-slash path, or the path itself when it shares no root.</returns>
    private static string RelativeText(string path, string root) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');
}

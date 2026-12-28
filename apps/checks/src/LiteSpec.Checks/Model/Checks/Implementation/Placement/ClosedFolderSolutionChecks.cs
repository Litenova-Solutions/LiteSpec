using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the solution projects: every project under <c>apps/api/</c> sits in its closed folder, each host under <c>src/Hosts/</c> uses an executable SDK, a DevelopmentShortcuts reference compiles only in a Debug build, every project in the consumer root sits in a closed folder or a declared entry, the solution file lists every closed-folder project under its folder and every listed project stands on disk, and no project compiles files from outside its folder or removes its own C# files from the compile.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>The project file patterns the whole-root walk reads.</summary>
    static readonly string[] ProjectFilePatterns = ["*.csproj", "*.fsproj", "*.vbproj"];

    /// <summary>The project file endings the whole-root walk keeps.</summary>
    static readonly string[] ProjectFileEndings = [".csproj", ".fsproj", ".vbproj"];
    /// <summary>
    ///     Reports every project under <c>apps/api/</c> outside the closed solution folders: the Kernel and
    ///     Platform projects under <c>src/</c>, the WebApi and Worker hosts under <c>src/Hosts/</c>, one project
    ///     per declared module and its optional Contracts sibling under <c>src/Modules/</c>, the rulebook model
    ///     and set projects under <c>Rulebooks/</c> and <c>src/Rulebooks/</c>, the Aspire AppHost and
    ///     ServiceDefaults projects under <c>deploy/</c>, the optional DevelopmentShortcuts project under
    ///     <c>dev/</c>, and the closed test projects under <c>tests/</c>. It then reports each host that does not use
    ///     an executable SDK, each host that references DevelopmentShortcuts outside a Debug-only condition, and
    ///     each such host whose Program file does not guard the registration with <c>#if DEBUG</c>. It also
    ///     reports each project anywhere in the consumer root outside every closed folder and declared entry,
    ///     each closed-folder project the solution file does not list and each solution entry with no project
    ///     on disk when a solution file stands or one is declared, and each closed-folder project that compiles
    ///     a file from outside its folder or removes a C# file of its folder from the compile.
    /// </summary>
    /// <param name="model">The loaded project model that holds every declared module and the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckSolutionProjects(ProjectModel model, List<Finding> findings)
    {
        var config = model.Config;
        var product = SourceRoots.ProductName(config);
        var apiRoot = Path.Combine(config.Root, "apps", "api");
        var workspacePaths = DeclaredWorkspaceEntryPaths(config);

        if (!Directory.Exists(apiRoot))
        {
            var earlyDeploymentProjects = CheckDeploymentProjects(config, product, findings, workspacePaths);
            CheckWithheldProjects(config, findings);
            CheckProjectCompileItems(config, earlyDeploymentProjects, findings);
            return;
        }

        if (!TryEnumerateProjects(apiRoot, out var projects))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, apiRoot)}' holds projects that cannot be read; every project under 'apps/api/' must sit in its closed folder.", apiRoot, 1, null));
            return;
        }

        var modules = DeclaredModules(model);
        var rulebookModels = RulebookModelFolders(apiRoot);
        var shortcutFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hosts = new List<(string Folder, string Project, string Kind)>();
        var closedProjects = new List<string>();

        foreach (var project in projects)
        {
            var allowed = IsAllowedSolutionProject(apiRoot, project, product, modules, rulebookModels, out var hostKind, out var isShortcut);

            if (!allowed && IsCoveredProject(config, workspacePaths, project))
            {
                closedProjects.Add(project);
                continue;
            }

            if (!allowed)
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits outside the closed solution folders; 'apps/api/' holds only the Kernel and Platform projects under 'src/', the WebApi and Worker hosts under 'src/Hosts/', one project per declared module under 'src/Modules/', rulebook projects under 'src/Rulebooks/', the optional DevelopmentShortcuts project under 'dev/' and test projects under 'tests/'.", project, 1, null));
                continue;
            }

            closedProjects.Add(project);

            if (hostKind is not null)
            {
                hosts.Add((Path.GetDirectoryName(project) ?? project, project, hostKind));
            }
            else if (isShortcut)
            {
                shortcutFolders.Add(Path.GetDirectoryName(project) ?? project);
            }
        }

        foreach (var host in hosts)
        {
            CheckHostProject(config, host.Project, host.Kind, findings);
        }

        CheckDevelopmentShortcutReferences(config, shortcutFolders, hosts, findings);
        var deploymentProjects = CheckDeploymentProjects(config, product, findings, workspacePaths);
        CheckProjectsOutsideClosedFolders(model, apiRoot, product, modules, rulebookModels, workspacePaths, findings);

        var closedFolderProjects = new List<string>(closedProjects);
        closedFolderProjects.AddRange(deploymentProjects);
        CheckSolutionFileParity(model, apiRoot, closedFolderProjects, findings);
        CheckProjectCompileItems(config, closedFolderProjects, findings);
        CheckWithheldProjects(config, findings);
    }

    /// <summary>Reports every project under the withheld proof folder outside its closed project folders: one withheld test project folder per project file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckWithheldProjects(ConsumerConfig config, List<Finding> findings)
    {
        var withheld = Path.Combine(config.Root, ".litespec", "proof", "withheld");

        if (!Directory.Exists(withheld))
        {
            return;
        }

        if (!TryEnumerateProjects(withheld, out var projects))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, withheld)}' holds projects that cannot be read; every withheld project must sit in its closed folder.", withheld, 1, null));
            return;
        }

        foreach (var project in projects)
        {
            var segments = PathText.Relative(withheld, project).Split('/');
            var valid = segments.Length == 2
                && string.Equals(segments[0], Path.GetFileNameWithoutExtension(segments[1]), StringComparison.OrdinalIgnoreCase);

            if (!valid && !IsCoveredByStructureExtension(config, Path.GetDirectoryName(project) ?? project))
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits in the withheld proof folder outside its closed project folder; '.litespec/proof/withheld/' holds only one withheld test project folder per project file.", project, 1, null));
            }
        }
    }

    /// <summary>Reports every project under the workspace <c>deploy/</c> folder that is neither the AppHost project nor the ServiceDefaults project of the product and that no declared entry covers: <c>deploy/</c> holds the local orchestrator host as <c>{Product}.AppHost/</c> and, when present, <c>{Product}.ServiceDefaults/</c>. It returns the deployment and covered projects, which the solution and compile checks read as closed-folder projects.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="workspacePaths">The normalized relative paths the workspace entries declare.</param>
    /// <returns>The closed-folder projects under <c>deploy/</c>, in read order.</returns>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static List<string> CheckDeploymentProjects(ConsumerConfig config, string product, List<Finding> findings, IReadOnlyList<string> workspacePaths)
    {
        var deployRoot = Path.Combine(config.Root, "deploy");
        var valid = new List<string>();

        if (!Directory.Exists(deployRoot))
        {
            return valid;
        }

        if (!TryEnumerateProjects(deployRoot, out var projects))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, deployRoot)}' holds projects that cannot be read; every project under 'deploy/' must sit in its closed folder.", deployRoot, 1, null));
            return valid;
        }

        foreach (var project in projects)
        {
            var segments = PathText.Relative(deployRoot, project).Split('/');
            var shapeOk = segments.Length == 2
                && string.Equals(segments[0], Path.GetFileNameWithoutExtension(segments[1]), StringComparison.OrdinalIgnoreCase);

            if (shapeOk && DeploymentKindOf(segments[0], product) is not null)
            {
                valid.Add(project);
                continue;
            }

            if (IsCoveredProject(config, workspacePaths, project))
            {
                valid.Add(project);
                continue;
            }

            if (product.Length > 0 && shapeOk
                && (HasFolderSuffix(segments[0], ".AppHost") || HasFolderSuffix(segments[0], ".ServiceDefaults")))
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits in 'deploy/' but names no deployment project of '{product}'; 'deploy/' holds the Aspire application host as '{product}.AppHost/' and, when present, '{product}.ServiceDefaults/'.", project, 1, null));
            }
            else if (product.Length > 0)
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits in 'deploy/', which holds only the Aspire application host as '{product}.AppHost/' and, when present, '{product}.ServiceDefaults/'.", project, 1, null));
            }
            else
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits in 'deploy/', which holds only an application host project ending in '.AppHost' and, when present, a service defaults project ending in '.ServiceDefaults'.", project, 1, null));
            }
        }

        return valid;
    }

    /// <summary>Every project file under one folder in ordinal order, without build output and tool folders.</summary>
    /// <param name="root">The folder to enumerate.</param>
    /// <param name="projects">The project files under the folder when enumeration succeeds.</param>
    /// <returns>True when the folder was enumerated; otherwise false.</returns>
    private static bool TryEnumerateProjects(string root, out List<string> projects)
    {
        try
        {
            projects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(file => !PathText.Relative(root, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Order(StringComparer.Ordinal)
                .ToList();

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            projects = [];

            return false;
        }
    }

    /// <summary>The rulebook model folder names under either Rulebooks root (<c>Rulebooks/</c> and <c>src/Rulebooks/</c>): each two-segment folder name the variant check pairs a set project with.</summary>
    /// <param name="apiRoot">The absolute <c>apps/api/</c> folder.</param>
    /// <returns>The rulebook model folder names in read order.</returns>
    private static HashSet<string> RulebookModelFolders(string apiRoot)
    {
        var models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rulebooks in new[] { Path.Combine(apiRoot, "Rulebooks"), Path.Combine(apiRoot, "src", "Rulebooks") })
        {
            foreach (var child in ChildFolders(rulebooks))
            {
                var name = Path.GetFileName(child);

                if (SourceRoots.IsRulebookModelName(name))
                {
                    models.Add(name);
                }
            }
        }

        return models;
    }

    /// <summary>Whether one project file sits in a closed solution folder: the shared projects under <c>src/</c>, a host under <c>src/Hosts/</c>, a module project under <c>src/Modules/</c>, a rulebook project under <c>Rulebooks/</c> or <c>src/Rulebooks/</c>, an Aspire deployment project under <c>deploy/</c>, the DevelopmentShortcuts project under <c>dev/</c>, or a test project under <c>tests/</c>.</summary>
    /// <param name="apiRoot">The absolute <c>apps/api/</c> folder.</param>
    /// <param name="file">The absolute project file.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="modules">The declared module names; empty when no module is declared.</param>
    /// <param name="rulebookModels">The rulebook model folder names on disk.</param>
    /// <param name="hostKind">The host kind, <c>WebApi</c> or <c>Worker</c>, when the project is a host; otherwise null.</param>
    /// <param name="isShortcut">True when the project is the DevelopmentShortcuts project; otherwise false.</param>
    /// <returns>True when the project sits in a closed solution folder; otherwise false.</returns>
    private static bool IsAllowedSolutionProject(
        string apiRoot,
        string file,
        string product,
        List<string> modules,
        HashSet<string> rulebookModels,
        out string? hostKind,
        out bool isShortcut)
    {
        hostKind = null;
        isShortcut = false;

        var segments = PathText.Relative(apiRoot, file).Split('/');

        if (segments.Length < 2)
        {
            return false;
        }

        var folder = segments[^2];

        if (!string.Equals(folder, Path.GetFileNameWithoutExtension(segments[^1]), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (segments.Length == 3 && string.Equals(segments[0], "src", StringComparison.OrdinalIgnoreCase))
        {
            return IsSharedRootProjectFolder(folder, product);
        }

        if (segments.Length == 3 && string.Equals(segments[0], "Rulebooks", StringComparison.OrdinalIgnoreCase))
        {
            return IsRulebookProjectFolder(folder, product, rulebookModels);
        }

        if (segments.Length == 3 && string.Equals(segments[0], "deploy", StringComparison.OrdinalIgnoreCase))
        {
            return IsDeploymentProjectFolder(folder, product);
        }

        if (segments.Length == 3 && string.Equals(segments[0], "tests", StringComparison.OrdinalIgnoreCase))
        {
            return IsClosedTestProjectFolder(folder, product, modules, rulebookModels);
        }

        if (segments.Length == 3 && string.Equals(segments[0], "dev", StringComparison.OrdinalIgnoreCase))
        {
            isShortcut = IsDevelopmentShortcutsFolder(folder, product);

            return isShortcut;
        }

        if (segments.Length == 4 && string.Equals(segments[0], "Modules", StringComparison.OrdinalIgnoreCase))
        {
            return IsNestedModuleProjectFolder(segments[1], folder, product, modules);
        }

        if (segments.Length != 4
            || !string.Equals(segments[0], "src", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(segments[1], "Hosts", StringComparison.OrdinalIgnoreCase))
        {
            hostKind = HostKindOf(folder, product);

            return hostKind is not null;
        }

        if (string.Equals(segments[1], "Modules", StringComparison.OrdinalIgnoreCase))
        {
            return IsModuleProjectFolder(folder, product, modules);
        }

        if (string.Equals(segments[1], "Rulebooks", StringComparison.OrdinalIgnoreCase))
        {
            return IsRulebookProjectFolder(folder, product, rulebookModels);
        }

        return false;
    }

    /// <summary>Whether the folder names a shared project beside the layer folders: a Kernel, Platform, single modules or ServiceDefaults project of the product.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>True when the folder names a shared project of the product; otherwise false.</returns>
    private static bool IsSharedRootProjectFolder(string folder, string product) =>
        (HasFolderSuffix(folder, ".Kernel") || HasFolderSuffix(folder, ".Platform") || HasFolderSuffix(folder, ".Modules") || HasFolderSuffix(folder, ".ServiceDefaults"))
        && HasProductPrefix(folder, product);

    /// <summary>Whether the folder names the Aspire application host project or the ServiceDefaults project of the product under a <c>deploy/</c> folder.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>True when the folder names a deployment project of the product; otherwise false.</returns>
    private static bool IsDeploymentProjectFolder(string folder, string product) =>
        DeploymentKindOf(folder, product) is not null;

    /// <summary>The deployment kind a folder under <c>deploy/</c> names: <c>AppHost</c>, <c>ServiceDefaults</c>, or null for any other folder.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>The deployment kind, or null when the folder names no deployment project.</returns>
    private static string? DeploymentKindOf(string folder, string product)
    {
        if (product.Length > 0)
        {
            if (string.Equals(folder, product + ".AppHost", StringComparison.OrdinalIgnoreCase))
            {
                return "AppHost";
            }

            return string.Equals(folder, product + ".ServiceDefaults", StringComparison.OrdinalIgnoreCase) ? "ServiceDefaults" : null;
        }

        if (HasFolderSuffix(folder, ".AppHost"))
        {
            return "AppHost";
        }

        return HasFolderSuffix(folder, ".ServiceDefaults") ? "ServiceDefaults" : null;
    }

    /// <summary>Whether the folder names the DevelopmentShortcuts project of the product.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>True when the folder names the DevelopmentShortcuts project; otherwise false.</returns>
    private static bool IsDevelopmentShortcutsFolder(string folder, string product) =>
        HasFolderSuffix(folder, ".DevelopmentShortcuts") && HasProductPrefix(folder, product);

    /// <summary>Whether the folder ends with one suffix on a name of its own.</summary>
    /// <param name="folder">The folder name.</param>
    /// <param name="suffix">The dotted suffix, such as <c>.Kernel</c>.</param>
    /// <returns>True when the folder ends with the suffix and keeps a name before it; otherwise false.</returns>
    private static bool HasFolderSuffix(string folder, string suffix) =>
        folder.Length > suffix.Length && folder.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the folder name starts with the product name.</summary>
    /// <param name="folder">The folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>True when the product is empty or the folder starts with the product and a dot; otherwise false.</returns>
    private static bool HasProductPrefix(string folder, string product) =>
        product.Length == 0 || folder.StartsWith(product + ".", StringComparison.OrdinalIgnoreCase);

    /// <summary>The host kind a folder under <c>src/Hosts/</c> names: <c>WebApi</c>, <c>Worker</c>, or null for any other folder.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>The host kind, or null when the folder names no host.</returns>
    private static string? HostKindOf(string folder, string product)
    {
        if (product.Length > 0)
        {
            if (string.Equals(folder, product + ".WebApi", StringComparison.OrdinalIgnoreCase))
            {
                return "WebApi";
            }

            return string.Equals(folder, product + ".Worker", StringComparison.OrdinalIgnoreCase) ? "Worker" : null;
        }

        if (HasFolderSuffix(folder, ".WebApi"))
        {
            return "WebApi";
        }

        return HasFolderSuffix(folder, ".Worker") ? "Worker" : null;
    }

    /// <summary>Whether the folder names a declared module project, its Contracts sibling, or the single modules project. The Contracts sibling is optional: a module that exposes no cross-module public command, query or integration event keeps only its module project, and this check never requires the sibling to stand.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="modules">The declared module names; empty when no module is declared.</param>
    /// <returns>True when the folder names a module project; otherwise false.</returns>
    private static bool IsModuleProjectFolder(string folder, string product, List<string> modules)
    {
        if (HasFolderSuffix(folder, ".Modules"))
        {
            return HasProductPrefix(folder, product);
        }

        var basis = IsContractsProjectFolder(folder) ? folder[..^".Contracts".Length] : folder;
        var parts = basis.Split('.');

        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0 || !HasProductPrefix(basis, product))
        {
            return false;
        }

        return modules.Count == 0 || modules.Any(declared => SameName(parts[1], declared));
    }

    /// <summary>Whether the folder under <c>apps/api/Modules/{Module}/</c> names a module project, its Contracts sibling, or its co-located Verification suite.</summary>
    /// <param name="container">The module container folder name, such as <c>Billing</c>.</param>
    /// <param name="folder">The project folder name, such as <c>Claimwick.Billing</c>, <c>Claimwick.Billing.Contracts</c>, or <c>Claimwick.Billing.Verification</c>.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="modules">The declared module names; empty when no module is declared.</param>
    /// <returns>True when the project sits cleanly inside its nested module container; otherwise false.</returns>
    private static bool IsNestedModuleProjectFolder(string container, string folder, string product, List<string> modules)
    {
        var basis = folder;
        if (HasFolderSuffix(basis, ".Contracts"))
        {
            basis = basis[..^".Contracts".Length];
        }
        else if (HasFolderSuffix(basis, ".Verification"))
        {
            basis = basis[..^".Verification".Length];
        }

        var parts = basis.Split('.');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0 || !HasProductPrefix(basis, product))
        {
            return false;
        }

        if (!SameName(parts[1], container))
        {
            return false;
        }

        return modules.Count == 0 || modules.Any(declared => SameName(parts[1], declared));
    }

    /// <summary>Whether the folder names the optional Contracts sibling of a module project: it ends with <c>.Contracts</c> on a name of its own. A module with no such folder stands without one.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <returns>True when the folder ends with the Contracts suffix; otherwise false.</returns>
    private static bool IsContractsProjectFolder(string folder) => HasFolderSuffix(folder, ".Contracts");

    /// <summary>Whether the folder names a rulebook model project or a set project of a model on disk.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="rulebookModels">The rulebook model folder names on disk.</param>
    /// <returns>True when the folder names a rulebook project; otherwise false.</returns>
    private static bool IsRulebookProjectFolder(string folder, string product, HashSet<string> rulebookModels)
    {
        var parts = folder.Split('.');

        if (parts.Length < 2 || parts.Any(part => part.Length == 0) || !HasProductPrefix(folder, product))
        {
            return false;
        }

        return parts.Length == 2 || rulebookModels.Contains(parts[0] + "." + parts[1]);
    }

    /// <summary>Whether the folder names a closed test project of the product: a per-module, kernel or rulebook UnitTests project, an IntegrationTests project or its TestKit, per-module or cross-module integration split, an AcceptanceTests or ArchitectureTests project, the withheld tests project, or a SmokeTests project.</summary>
    /// <param name="folder">The project folder name.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="modules">The declared module names; empty when no module is declared.</param>
    /// <param name="rulebookModels">The rulebook model folder names on disk.</param>
    /// <returns>True when the folder names a closed test project; otherwise false.</returns>
    private static bool IsClosedTestProjectFolder(string folder, string product, List<string> modules, HashSet<string> rulebookModels)
    {
        var parts = folder.Split('.');

        if (parts.Length < 2 || parts.Any(part => part.Length == 0))
        {
            return false;
        }

        if (product.Length > 0 && !SameName(parts[0], product))
        {
            return false;
        }

        bool Segment(int at, string wanted) => string.Equals(parts[at], wanted, StringComparison.OrdinalIgnoreCase);

        if (parts.Length == 2)
        {
            return Segment(1, "Verification")
                || Segment(1, "WithheldTests")
                || Segment(1, "IntegrationTests")
                || Segment(1, "AcceptanceTests")
                || Segment(1, "ArchitectureTests")
                || Segment(1, "SmokeTests");
        }

        if (parts.Length != 3)
        {
            return false;
        }

        if (Segment(2, "Verification"))
        {
            return Segment(1, "Kernel")
                || Segment(1, "CrossModule")
                || Segment(1, "Flows")
                || modules.Count == 0
                || modules.Any(declared => SameName(parts[1], declared))
                || IsRulebookSegmentName(parts[1], rulebookModels);
        }

        if (Segment(1, "Kernel") && Segment(2, "UnitTests"))
        {
            return true;
        }

        if (Segment(1, "IntegrationTests") && Segment(2, "TestKit"))
        {
            return true;
        }

        if (Segment(1, "AcceptanceTests") && Segment(2, "TestKit"))
        {
            return true;
        }

        if (Segment(2, "UnitTests"))
        {
            return modules.Count == 0
                || modules.Any(declared => SameName(parts[1], declared))
                || IsRulebookSegmentName(parts[1], rulebookModels);
        }

        if (Segment(2, "IntegrationTests"))
        {
            return Segment(1, "CrossModule")
                || modules.Count == 0
                || modules.Any(declared => SameName(parts[1], declared));
        }

        if (Segment(2, "AcceptanceTests"))
        {
            return Segment(1, "Flows")
                || modules.Count == 0
                || modules.Any(declared => SameName(parts[1], declared));
        }

        return false;
    }

    /// <summary>Whether the segment names a rulebook: the second segment of one rulebook model folder name on disk.</summary>
    /// <param name="segment">The candidate rulebook segment.</param>
    /// <param name="rulebookModels">The rulebook model folder names on disk.</param>
    /// <returns>True when a model folder carries the segment; otherwise false.</returns>
    private static bool IsRulebookSegmentName(string segment, HashSet<string> rulebookModels) =>
        rulebookModels.Any(model =>
        {
            var parts = model.Split('.');

            return parts.Length >= 2 && SameName(parts[1], segment);
        });

    /// <summary>Reports a host project that does not use an executable SDK: the WebApi host uses the Web SDK, the Worker host uses the Worker SDK, the Web SDK, or the plain SDK as an executable, and neither compiles as a class library.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="project">The absolute host project file.</param>
    /// <param name="hostKind">The host kind, <c>WebApi</c> or <c>Worker</c>.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckHostProject(ConsumerConfig config, string project, string hostKind, List<Finding> findings)
    {
        var document = LoadProjectOrNull(project);

        if (document is null)
        {
            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' is the '{hostKind}' host but its project file cannot be read; a host under 'src/Hosts/' uses an executable SDK.", project, 1, null));
            return;
        }

        var sdk = document.Root?.Attribute("Sdk")?.Value.Trim() ?? "";
        var outputType = document.Descendants()
            .FirstOrDefault(element => string.Equals(element.Name.LocalName, "OutputType", StringComparison.Ordinal))
            ?.Value.Trim() ?? "";
        var isLibrary = string.Equals(outputType, "Library", StringComparison.OrdinalIgnoreCase);
        var valid = hostKind switch
        {
            "WebApi" => string.Equals(sdk, "Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase) && !isLibrary,
            "Worker" => !isLibrary
                && (string.Equals(sdk, "Microsoft.NET.Sdk.Worker", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(sdk, "Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(sdk, "Microsoft.NET.Sdk", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(outputType, "Exe", StringComparison.OrdinalIgnoreCase))),
            _ => false,
        };

        if (!valid)
        {
            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' is the '{hostKind}' host but does not use an executable SDK; a host under 'src/Hosts/' uses the Web SDK or the Worker SDK and never a class library.", project, 1, null));
        }
    }

    /// <summary>Reports each host reference to the DevelopmentShortcuts project outside a Debug-only condition, and each referencing host whose Program file does not guard the registration with <c>#if DEBUG</c>.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="shortcutFolders">The absolute DevelopmentShortcuts project folders.</param>
    /// <param name="hosts">The host folders, project files and kinds that passed the closed folder check.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckDevelopmentShortcutReferences(
        ConsumerConfig config,
        HashSet<string> shortcutFolders,
        List<(string Folder, string Project, string Kind)> hosts,
        List<Finding> findings)
    {
        if (shortcutFolders.Count == 0)
        {
            return;
        }

        foreach (var host in hosts)
        {
            var document = LoadProjectOrNull(host.Project);

            if (document is null)
            {
                continue;
            }

            var references = false;

            foreach (var element in document.Descendants().Where(item => string.Equals(item.Name.LocalName, "ProjectReference", StringComparison.Ordinal)))
            {
                var include = element.Attribute("Include")?.Value;

                if (include is not { Length: > 0 })
                {
                    continue;
                }

                string? targetFolder;

                try
                {
                    targetFolder = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(host.Folder, include.Replace('\\', Path.DirectorySeparatorChar))));
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    continue;
                }

                if (targetFolder is null || !shortcutFolders.Contains(targetFolder))
                {
                    continue;
                }

                references = true;

                if (!IsDebugOnlyCondition(element.Attribute("Condition")?.Value ?? ""))
                {
                    findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, host.Project)}' references the DevelopmentShortcuts project '{SourceRoots.FolderName(targetFolder)}' without a Debug-only condition; the reference carries Condition='$(Configuration)' == 'Debug' so no development shortcut compiles into a release build.", host.Project, 1, null));
                }
            }

            if (references)
            {
                CheckHostProgramGuard(config, host.Folder, host.Project, findings);
            }
        }
    }

    /// <summary>Whether a project reference condition admits the reference in a Debug build only.</summary>
    /// <param name="condition">The <c>Condition</c> attribute value, or empty when the reference carries none.</param>
    /// <returns>True when the condition names a Debug configuration; otherwise false.</returns>
    private static bool IsDebugOnlyCondition(string condition)
    {
        var normalized = new string(condition.Where(character => !char.IsWhiteSpace(character)).ToArray()).Replace('"', '\'');

        return normalized.Contains("$(Configuration)=='Debug'", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reports a host that references DevelopmentShortcuts but holds no Program file, or a Program file whose registration of DevelopmentShortcuts no preceding <c>#if DEBUG</c> guards.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="hostFolder">The absolute host folder.</param>
    /// <param name="hostProject">The absolute host project file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckHostProgramGuard(ConsumerConfig config, string hostFolder, string hostProject, List<Finding> findings)
    {
        var program = Path.Combine(hostFolder, "Program.cs");

        if (!File.Exists(program))
        {
            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, hostProject)}' references the DevelopmentShortcuts project but holds no 'Program.cs' guarding its registration with '#if DEBUG'.", hostProject, 1, null));
            return;
        }

        string[] lines;

        try
        {
            lines = File.ReadAllLines(program);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            findings.Add(new Finding("code-placement-drift", $"Program '{PathText.Relative(config.Root, program)}' cannot be read; a host that references DevelopmentShortcuts guards its registration with '#if DEBUG'.", program, 1, null));
            return;
        }

        var guardLine = -1;
        var mentionLine = -1;

        for (var index = 0; index < lines.Length; index++)
        {
            var trimmed = lines[index].Trim();

            if (guardLine < 0 && trimmed.StartsWith("#if DEBUG", StringComparison.Ordinal))
            {
                guardLine = index;
            }

            if (mentionLine < 0
                && !trimmed.StartsWith("using ", StringComparison.Ordinal)
                && lines[index].Contains("DevelopmentShortcuts", StringComparison.Ordinal))
            {
                mentionLine = index;
            }
        }

        if (guardLine < 0 || (mentionLine >= 0 && mentionLine < guardLine))
        {
            var line = mentionLine >= 0 ? mentionLine + 1 : 1;

            findings.Add(new Finding("code-placement-drift", $"Program '{PathText.Relative(config.Root, program)}' registers DevelopmentShortcuts without a preceding '#if DEBUG' guard; development shortcuts compile only in a Debug build.", program, line, null));
        }
    }

    /// <summary>Whether a project file is covered by a declared <c>structure.extensions</c> entry or a declared <c>workspace.entries</c> entry.</summary>
    /// <param name="config">The project configuration that holds the consumer root and the declared structure extensions.</param>
    /// <param name="workspacePaths">The normalized relative paths the workspace entries declare.</param>
    /// <param name="project">The absolute project file.</param>
    /// <returns>True when a declaration covers the project; otherwise false.</returns>
    private static bool IsCoveredProject(ConsumerConfig config, IReadOnlyList<string> workspacePaths, string project)
    {
        var folder = Path.GetDirectoryName(project) ?? project;

        if (IsCoveredByStructureExtension(config, folder))
        {
            return true;
        }

        if (workspacePaths.Count == 0)
        {
            return false;
        }

        var relativeFolder = PathText.Relative(config.Root, folder);
        var relativeFile = PathText.Relative(config.Root, project);

        return workspacePaths.Any(entry =>
            CoversWorkspacePath(entry, relativeFolder) || CoversWorkspacePath(entry, relativeFile));
    }

    /// <summary>Whether one consumer-relative path is a declared workspace entry path or sits inside one.</summary>
    /// <param name="entry">The normalized workspace entry path.</param>
    /// <param name="relativePath">The consumer-relative path with forward slashes.</param>
    /// <returns>True when the entry covers the path; otherwise false.</returns>
    private static bool CoversWorkspacePath(string entry, string relativePath) =>
        string.Equals(entry, relativePath, StringComparison.OrdinalIgnoreCase)
        || relativePath.StartsWith(entry + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>The normalized relative paths the <c>workspace.entries</c> declaration in the project file names, in declaration order.</summary>
    /// <param name="config">The project configuration that holds the consumer root.</param>
    /// <returns>The workspace entry paths, or an empty list when the declaration names none or cannot be read.</returns>
    private static List<string> DeclaredWorkspaceEntryPaths(ConsumerConfig config)
    {
        var paths = new List<string>();

        if (ReadProjectDeclaration(config) is not { } document
            || document["workspace"] is not JsonObject workspace
            || workspace["entries"] is not JsonArray entries)
        {
            return paths;
        }

        foreach (var entry in entries)
        {
            string? raw = entry switch
            {
                JsonValue value when value.TryGetValue<string>(out var text) => text,
                JsonObject item when item["path"] is JsonValue value && value.TryGetValue<string>(out var text) => text,
                _ => null,
            };

            if (raw is not { Length: > 0 })
            {
                continue;
            }

            var path = StructureExtensionConfig.Normalize(raw);

            if (path.Length > 0 && !paths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    /// <summary>The absolute solution file path <c>stackConfig.dotnet.solution</c> declares, or empty when the declaration names none.</summary>
    /// <param name="config">The project configuration that holds the consumer root.</param>
    /// <returns>The declared solution file path, or empty.</returns>
    private static string DeclaredSolutionPath(ConsumerConfig config)
    {
        if (ReadProjectDeclaration(config) is not { } document
            || document["stackConfig"] is not JsonObject stackConfig
            || stackConfig["dotnet"] is not JsonObject dotnet
            || dotnet["solution"] is not JsonValue value
            || !value.TryGetValue<string>(out var declared)
            || string.IsNullOrWhiteSpace(declared))
        {
            return "";
        }

        return NormalizeSolutionEntry(config.Root, declared.Trim());
    }

    /// <summary>The parsed project declaration, or null when the project file does not exist or cannot be read.</summary>
    /// <param name="config">The project configuration that holds the consumer root.</param>
    /// <returns>The declaration as a JSON object, or null.</returns>
    private static JsonObject? ReadProjectDeclaration(ConsumerConfig config)
    {
        var file = ConsumerRoot.ProjectFile(config.Root);

        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            return RecordText.Parse(File.ReadAllText(file), RecordText.IsYaml(file)) as JsonObject;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return null;
        }
    }

    /// <summary>Reports every project file in the consumer root outside its closed folders: a project under <c>apps/api/</c>, <c>deploy/</c> or the withheld proof folder stands or falls by its owning check, and every other project stands only when a declared entry covers it.</summary>
    /// <param name="model">The loaded project model that holds the consumer configuration and declared modules.</param>
    /// <param name="apiRoot">The absolute <c>apps/api/</c> folder.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="modules">The declared module names; empty when no module is declared.</param>
    /// <param name="rulebookModels">The rulebook model folder names on disk.</param>
    /// <param name="workspacePaths">The normalized relative paths the workspace entries declare.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckProjectsOutsideClosedFolders(
        ProjectModel model,
        string apiRoot,
        string product,
        List<string> modules,
        HashSet<string> rulebookModels,
        IReadOnlyList<string> workspacePaths,
        List<Finding> findings)
    {
        var config = model.Config;

        if (!TryEnumerateAllProjects(config.Root, out var projects))
        {
            findings.Add(new Finding("code-placement-drift", "The consumer root holds projects that cannot be read; every project must sit in its closed folder.", config.Root, 1, null));
            return;
        }

        var deployRoot = Path.Combine(config.Root, "deploy");
        var withheldRoot = Path.Combine(config.Root, ".litespec", "proof", "withheld");

        foreach (var project in projects)
        {
            if (IsCoveredProject(config, workspacePaths, project))
            {
                continue;
            }

            var extension = Path.GetExtension(project);

            if (IsUnderFolder(apiRoot, project))
            {
                if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase)
                    || IsAllowedSolutionProject(apiRoot, project, product, modules, rulebookModels, out _, out _))
                {
                    continue;
                }
            }
            else if (IsUnderFolder(deployRoot, project))
            {
                if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase)
                    || IsValidDeploymentProjectFile(deployRoot, project, product))
                {
                    continue;
                }
            }
            else if (IsUnderFolder(withheldRoot, project))
            {
                if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase)
                    || IsValidWithheldProjectFile(withheldRoot, project))
                {
                    continue;
                }
            }

            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits outside the closed solution folders; projects sit only under 'apps/api/' in their closed folders, under 'deploy/' as the Aspire application host or service defaults project, or in the withheld tests project under '.litespec/proof/withheld/', unless a declared entry covers them.", project, 1, null));
        }
    }

    /// <summary>Every C#, F# and Visual Basic project file under one folder in ordinal order, without build output and tool folders.</summary>
    /// <param name="root">The folder to enumerate.</param>
    /// <param name="projects">The project files under the folder when enumeration succeeds.</param>
    /// <returns>True when the folder was enumerated; otherwise false.</returns>
    private static bool TryEnumerateAllProjects(string root, out List<string> projects)
    {
        try
        {
            projects = ProjectFilePatterns
                .SelectMany(pattern => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
                .Where(file => !PathText.Relative(root, file).Split('/').Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                .Where(file => ProjectFileEndings.Any(extension => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal)
                .ToList();

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            projects = [];

            return false;
        }
    }

    /// <summary>Whether a project file is a valid deployment project directly under <c>deploy/</c>: one folder named for its project file, naming the AppHost or ServiceDefaults project of the product.</summary>
    /// <param name="deployRoot">The absolute <c>deploy/</c> folder.</param>
    /// <param name="project">The absolute project file.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <returns>True when the project is a deployment project; otherwise false.</returns>
    private static bool IsValidDeploymentProjectFile(string deployRoot, string project, string product)
    {
        var segments = PathText.Relative(deployRoot, project).Split('/');

        return segments.Length == 2
            && string.Equals(segments[0], Path.GetFileNameWithoutExtension(segments[1]), StringComparison.OrdinalIgnoreCase)
            && DeploymentKindOf(segments[0], product) is not null;
    }

    /// <summary>Whether a project file sits in its withheld project folder: one folder directly under the withheld proof folder, named for its project file.</summary>
    /// <param name="withheldRoot">The absolute withheld proof folder.</param>
    /// <param name="project">The absolute project file.</param>
    /// <returns>True when the project sits in its folder; otherwise false.</returns>
    private static bool IsValidWithheldProjectFile(string withheldRoot, string project)
    {
        var segments = PathText.Relative(withheldRoot, project).Split('/');

        return segments.Length == 2
            && string.Equals(segments[0], Path.GetFileNameWithoutExtension(segments[1]), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reports the solution file against the closed-folder projects on disk, in both directions: a missing or multiple solution file, a closed-folder project the solution file does not list, and a listed project that does not stand on disk. Only a closed-folder project that sits under a solution file folder must be listed in a solution file; a project outside every solution file folder, such as a deployment project at the consumer root when the solution stands in <c>apps/api/</c>, reports no <c>solution-project-unrecorded</c> finding and stands or falls by its closed-folder placement checks. The parity runs only when a solution file stands in <c>apps/api/</c> or at the root, or when <c>stackConfig.dotnet.solution</c> declares one.</summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="apiRoot">The absolute <c>apps/api/</c> folder.</param>
    /// <param name="closedProjects">The closed-folder project files on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckSolutionFileParity(ProjectModel model, string apiRoot, List<string> closedProjects, List<Finding> findings)
    {
        var config = model.Config;
        var declared = DeclaredSolutionPath(config);
        var files = SolutionFilesOnDisk(config, apiRoot);

        if (declared.Length > 0 && !files.Contains(declared, StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(declared))
            {
                files.Add(declared);
            }
            else
            {
                findings.Add(new Finding("solution-file-undeclared", $"Solution file '{PathText.Relative(config.Root, declared)}' is declared in 'stackConfig.dotnet.solution' but does not exist; declare a solution file that stands in 'apps/api/' or at the root, or remove the declaration.", declared, 1, null));
            }
        }

        if (files.Count == 0)
        {
            return;
        }

        if (files.Count > 1)
        {
            findings.Add(new Finding("solution-file-undeclared", $"More than one solution file stands ('{string.Join("', '", files.Select(file => PathText.Relative(config.Root, file)))}'); a consumer holds at most one solution file in 'apps/api/' or at its root.", apiRoot, 1, null));
        }

        var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entryFiles = new List<(string Solution, string Full)>();

        foreach (var file in files)
        {
            if (!TryReadSolutionEntries(file, out var listed))
            {
                findings.Add(new Finding("solution-file-undeclared", $"Solution file '{PathText.Relative(config.Root, file)}' cannot be read; the solution file is an XML '.slnx' file or a text '.sln' file listing every closed-folder project.", file, 1, null));
                continue;
            }

            var folder = Path.GetDirectoryName(file) ?? config.Root;

            foreach (var entry in listed)
            {
                if (!entry.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var full = NormalizeSolutionEntry(folder, entry);

                if (entries.Add(full))
                {
                    entryFiles.Add((file, full));
                }
            }
        }

        var solutionFolders = files
            .Select(file => Path.GetDirectoryName(Path.GetFullPath(file)) ?? config.Root)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var disk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var project in closedProjects.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var full = Path.GetFullPath(project);
            disk.Add(full);

            if (!entries.Contains(full) && solutionFolders.Any(folder => IsPathInFolder(folder, full)))
            {
                findings.Add(new Finding("solution-project-unrecorded", $"Project '{PathText.Relative(config.Root, project)}' is a closed-folder project but the solution file does not list it; list every closed-folder project in the solution file.", project, 1, null));
            }
        }

        foreach (var (solution, full) in entryFiles)
        {
            if (!disk.Contains(full) && !File.Exists(full))
            {
                findings.Add(new Finding("solution-entry-missing", $"Solution file '{PathText.Relative(config.Root, solution)}' lists '{PathText.Relative(config.Root, full)}', which does not exist on disk; list only projects that stand in their closed folders.", solution, 1, null));
            }
        }
    }

    /// <summary>The solution files standing directly in <c>apps/api/</c> or at the consumer root, in read order.</summary>
    /// <param name="config">The project configuration that holds the consumer root.</param>
    /// <param name="apiRoot">The absolute <c>apps/api/</c> folder.</param>
    /// <returns>The solution files on disk.</returns>
    private static List<string> SolutionFilesOnDisk(ConsumerConfig config, string apiRoot)
    {
        var files = new List<string>();

        foreach (var folder in new[] { apiRoot, config.Root })
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*.slnx", SearchOption.TopDirectoryOnly)
                             .Concat(Directory.EnumerateFiles(folder, "*.sln", SearchOption.TopDirectoryOnly)))
                {
                    if ((file.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
                        && !files.Contains(file, StringComparer.OrdinalIgnoreCase))
                    {
                        files.Add(file);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // An unreadable folder holds no readable solution file; the parity reads none from it.
            }
        }

        files.Sort(StringComparer.Ordinal);

        return files;
    }

    /// <summary>The project paths one solution file lists, as written in the file.</summary>
    /// <param name="solutionFile">The absolute solution file.</param>
    /// <param name="entries">The listed project paths when the file is read.</param>
    /// <returns>True when the solution file was read; otherwise false.</returns>
    private static bool TryReadSolutionEntries(string solutionFile, out List<string> entries)
    {
        entries = [];

        try
        {
            if (solutionFile.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            {
                var document = XDocument.Load(solutionFile);

                foreach (var element in document.Descendants().Where(item => string.Equals(item.Name.LocalName, "Project", StringComparison.Ordinal)))
                {
                    var path = element.Attribute("Path")?.Value;

                    if (path is { Length: > 0 })
                    {
                        entries.Add(path);
                    }
                }

                return true;
            }

            if (solutionFile.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
            {
                var text = File.ReadAllText(solutionFile);

                foreach (Match match in Regex.Matches(text, "^Project\\(\"[^\"]*\"\\)\\s*=\\s*\"[^\"]*\",\\s*\"([^\"]+)\"", RegexOptions.Multiline))
                {
                    entries.Add(match.Groups[1].Value);
                }

                return true;
            }

            return false;
        }
        catch (Exception exception) when (exception is System.Xml.XmlException or IOException or UnauthorizedAccessException)
        {
            entries = [];

            return false;
        }
    }

    /// <summary>The absolute path one solution entry names, resolved from the solution file folder.</summary>
    /// <param name="folder">The absolute folder of the solution file.</param>
    /// <param name="entry">The listed project path, with either slash.</param>
    /// <returns>The full path the entry names.</returns>
    private static string NormalizeSolutionEntry(string folder, string entry)
    {
        var path = entry.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

        try
        {
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(folder, path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Path.Combine(folder, path);
        }
    }

    /// <summary>Reports each closed-folder project that compiles a file from outside its project folder, and each such project that removes a C# file of its folder from the compile.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="projects">The closed-folder project files to audit.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckProjectCompileItems(ConsumerConfig config, List<string> projects, List<Finding> findings)
    {
        foreach (var project in projects.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var document = LoadProjectOrNull(project);

            if (document is null)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(project) ?? config.Root;
            var csFiles = CsProjectFiles(folder);

            foreach (var element in document.Descendants().Where(item => string.Equals(item.Name.LocalName, "Compile", StringComparison.Ordinal)))
            {
                if (element.Attribute("Include") is { } include)
                {
                    foreach (var part in include.Value.Split(';').Select(item => item.Trim()).Where(item => item.Length > 0))
                    {
                        var resolved = ResolveCompilePath(folder, part);

                        if (resolved is not null && !IsPathInFolder(folder, resolved))
                        {
                            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' compiles item '{part}' from outside its project folder; compile items sit inside the project folder.", project, 1, null));
                        }
                    }
                }

                if (element.Attribute("Remove") is { } remove)
                {
                    foreach (var part in remove.Value.Split(';').Select(item => item.Trim()).Where(item => item.Length > 0))
                    {
                        if (part.Contains("$(", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var pattern = part.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries)
                            .Where(segment => !string.Equals(segment, ".", StringComparison.Ordinal))
                            .ToArray();

                        if (pattern.Length > 0 && csFiles.Any(file => MatchesCompilePattern(pattern, file)))
                        {
                            findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' removes compile item '{part}', hiding C# files that sit in its closed folders; remove the exclusion so every C# file in the project folder compiles.", project, 1, null));
                        }
                    }
                }
            }
        }
    }

    /// <summary>The absolute path one compile item names, resolved from the project folder, or null when the item reads a build variable this check does not resolve.</summary>
    /// <param name="folder">The absolute project folder.</param>
    /// <param name="item">The compile item path as written in the project file.</param>
    /// <returns>The full path the item names, or null.</returns>
    private static string? ResolveCompilePath(string folder, string item)
    {
        var thisFile = folder.EndsWith(Path.DirectorySeparatorChar) ? folder : folder + Path.DirectorySeparatorChar;
        var path = item.Trim()
            .Replace("$(MSBuildProjectDirectory)", folder, StringComparison.OrdinalIgnoreCase)
            .Replace("$(MSBuildThisFileDirectory)", thisFile, StringComparison.OrdinalIgnoreCase);

        if (path.Contains("$(", StringComparison.Ordinal))
        {
            return null;
        }

        path = path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

        try
        {
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(folder, path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>Whether a full path is a folder itself or sits inside it.</summary>
    /// <param name="folder">The absolute folder.</param>
    /// <param name="fullPath">The absolute path to judge.</param>
    /// <returns>True when the path is the folder or inside it; otherwise false.</returns>
    private static bool IsPathInFolder(string folder, string fullPath)
    {
        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase)
            || fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || fullPath.StartsWith(root + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The C# files under one project folder as path segment lists, without build output and tool folders.</summary>
    /// <param name="folder">The absolute project folder.</param>
    /// <returns>The relative segment lists of the C# files.</returns>
    private static List<string[]> CsProjectFiles(string folder)
    {
        var files = new List<string[]>();

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                var segments = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                if (segments.Any(segment => SourceTree.SkippedFolders.Contains(segment)))
                {
                    continue;
                }

                files.Add(segments);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return files;
        }

        return files;
    }

    /// <summary>Whether one compile remove pattern matches one C# file path, segment by segment, with a double-star segment matching any depth.</summary>
    /// <param name="pattern">The pattern path segments.</param>
    /// <param name="actual">The file path segments.</param>
    /// <returns>True when the pattern hides the file; otherwise false.</returns>
    private static bool MatchesCompilePattern(string[] pattern, string[] actual) =>
        MatchesCompilePattern(pattern, actual, 0, 0);

    /// <summary>Whether the pattern segments from one position match the file segments from one position.</summary>
    /// <param name="pattern">The pattern path segments.</param>
    /// <param name="actual">The file path segments.</param>
    /// <param name="atPattern">The pattern position.</param>
    /// <param name="atActual">The file position.</param>
    /// <returns>True when the pattern hides the file; otherwise false.</returns>
    private static bool MatchesCompilePattern(string[] pattern, string[] actual, int atPattern, int atActual)
    {
        if (atPattern == pattern.Length)
        {
            return atActual == actual.Length;
        }

        if (string.Equals(pattern[atPattern], "**", StringComparison.Ordinal))
        {
            for (var skip = atActual; skip <= actual.Length; skip++)
            {
                if (MatchesCompilePattern(pattern, actual, atPattern + 1, skip))
                {
                    return true;
                }
            }

            return false;
        }

        return atActual < actual.Length
            && StructureExtensionConfig.MatchesGlob(pattern[atPattern], actual[atActual])
            && MatchesCompilePattern(pattern, actual, atPattern + 1, atActual + 1);
    }

    /// <summary>The parsed project document, or null when the project file cannot be read as XML.</summary>
    /// <param name="project">The absolute project file.</param>
    /// <returns>The parsed document, or null when the file cannot be read.</returns>
    private static XDocument? LoadProjectOrNull(string project)
    {
        try
        {
            return XDocument.Load(project);
        }
        catch (Exception exception) when (exception is System.Xml.XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

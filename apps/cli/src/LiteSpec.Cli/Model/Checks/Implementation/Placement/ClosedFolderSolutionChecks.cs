using System.Xml.Linq;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the solution projects: every project under <c>apps/api/</c> sits in its closed folder, each host under <c>src/Hosts/</c> uses an executable SDK, and a DevelopmentShortcuts reference compiles only in a Debug build.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>
    ///     Reports every project under <c>apps/api/</c> outside the closed solution folders: the Kernel and
    ///     Platform projects under <c>src/</c>, the WebApi and Worker hosts under <c>src/Hosts/</c>, one project
    ///     per declared module and its optional Contracts sibling under <c>src/Modules/</c>, the rulebook model
    ///     and set projects under <c>Rulebooks/</c> and <c>src/Rulebooks/</c>, the Aspire AppHost and
    ///     ServiceDefaults projects under <c>deploy/</c>, the optional DevelopmentShortcuts project under
    ///     <c>dev/</c>, and the test projects under <c>tests/</c>. It then reports each host that does not use
    ///     an executable SDK, each host that references DevelopmentShortcuts outside a Debug-only condition, and
    ///     each such host whose Program file does not guard the registration with <c>#if DEBUG</c>.
    /// </summary>
    /// <param name="model">The loaded project model that holds every declared module and the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckSolutionProjects(ProjectModel model, List<Finding> findings)
    {
        var config = model.Config;
        var product = SourceRoots.ProductName(config);
        var apiRoot = Path.Combine(config.Root, "apps", "api");

        if (!Directory.Exists(apiRoot))
        {
            CheckDeploymentProjects(config, product, findings);
            CheckWithheldProjects(config, findings);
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

        foreach (var project in projects)
        {
            var allowed = IsAllowedSolutionProject(apiRoot, project, product, modules, rulebookModels, out var hostKind, out var isShortcut);

            if (!allowed && IsCoveredByStructureExtension(config, Path.GetDirectoryName(project) ?? project))
            {
                continue;
            }

            if (!allowed)
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits outside the closed solution folders; 'apps/api/' holds only the Kernel and Platform projects under 'src/', the WebApi and Worker hosts under 'src/Hosts/', one project per declared module under 'src/Modules/', rulebook projects under 'src/Rulebooks/', the optional DevelopmentShortcuts project under 'dev/' and test projects under 'tests/'.", project, 1, null));
                continue;
            }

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
        CheckDeploymentProjects(config, product, findings);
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

    /// <summary>Reports every Aspire deployment project under the workspace <c>deploy/</c> folder that names neither the AppHost project nor the ServiceDefaults project of the product: <c>deploy/</c> holds the local orchestrator host as <c>{Product}.AppHost/</c> and, when present, <c>{Product}.ServiceDefaults/</c>. Projects that are neither deployment host projects sit outside this check.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="product">The product name, or empty when no root names one.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckDeploymentProjects(ConsumerConfig config, string product, List<Finding> findings)
    {
        var deployRoot = Path.Combine(config.Root, "deploy");

        if (!Directory.Exists(deployRoot) || !TryEnumerateProjects(deployRoot, out var projects))
        {
            return;
        }

        foreach (var project in projects)
        {
            var segments = PathText.Relative(deployRoot, project).Split('/');

            if (segments.Length != 2 || !string.Equals(segments[0], Path.GetFileNameWithoutExtension(segments[1]), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (DeploymentKindOf(segments[0], product) is not null)
            {
                continue;
            }

            if (product.Length > 0
                && (HasFolderSuffix(segments[0], ".AppHost") || HasFolderSuffix(segments[0], ".ServiceDefaults")))
            {
                findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' sits in 'deploy/' but names no deployment project of '{product}'; 'deploy/' holds the Aspire application host as '{product}.AppHost/' and, when present, '{product}.ServiceDefaults/'.", project, 1, null));
            }
        }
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
            return true;
        }

        if (segments.Length == 3 && string.Equals(segments[0], "dev", StringComparison.OrdinalIgnoreCase))
        {
            isShortcut = IsDevelopmentShortcutsFolder(folder, product);

            return isShortcut;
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

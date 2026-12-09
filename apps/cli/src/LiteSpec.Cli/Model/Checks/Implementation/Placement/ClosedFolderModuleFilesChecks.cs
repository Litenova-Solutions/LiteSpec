using System.Xml.Linq;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the module project files: the files a module project root holds beside its layer folders, and the project references its Contracts project declares.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>The file name suffixes of the files the sync command writes at the module root: the refusal codes, permissions, event decisions, module wiring and closed sets beside the module entry class.</summary>
    static readonly string[] GeneratedSyncSuffixes = ["RefusalCodes.cs", "Permissions.cs", "EventDecisions.cs", "ModuleWiring.cs", "ClosedSets.cs"];

    /// <summary>
    ///     Reports every file directly in a module project root outside its allowed closed set: the module entry
    ///     class, the project file and the files the sync command writes. A module root keeps its wiring in the
    ///     module entry class and the generated sync files, so a helper beside them is drift.
    /// </summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="module">The absolute module folder.</param>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</follows>
    private static void CheckModuleRootFiles(ConsumerConfig config, string module, string moduleName, List<Finding> findings)
    {
        var entry = moduleName + "Module.cs";

        foreach (var file in ChildFiles(module))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, entry, StringComparison.OrdinalIgnoreCase)
                || IsGeneratedSyncFile(moduleName, fileName))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the module root, which holds only layer folders, '{entry}' and generated sync files.", file, 1, null));
        }
    }

    /// <summary>Whether the file is one the sync command writes at the module root: a legacy generated file, or a module refusal codes, permissions, event decisions, module wiring or closed sets file of the module.</summary>
    /// <param name="moduleName">The module folder name as written on disk.</param>
    /// <param name="fileName">The file name as written on disk.</param>
    /// <returns>True when the sync command writes the file; otherwise false.</returns>
    private static bool IsGeneratedSyncFile(string moduleName, string fileName) =>
        fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
        || (fileName.StartsWith(moduleName, StringComparison.OrdinalIgnoreCase)
            && GeneratedSyncSuffixes.Any(suffix => fileName.EndsWith(suffix, StringComparison.Ordinal)));

    /// <summary>
    ///     Reports every project reference of a Contracts project that reaches the Platform project. A Contracts
    ///     project publishes data only, so it depends on the Kernel, sibling Contracts and lightweight
    ///     LiteBus abstraction packages, never on the Platform.
    /// </summary>
    /// <param name="config">The project configuration that holds the platform root for relative paths.</param>
    /// <param name="contracts">The absolute Contracts project of one module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</follows>
    private static void CheckContractsPlatformReferences(ConsumerConfig config, string contracts, List<Finding> findings)
    {
        List<string> projects;

        try
        {
            if (!Directory.Exists(contracts))
            {
                return;
            }

            projects = Directory.EnumerateFiles(contracts, "*.csproj", SearchOption.TopDirectoryOnly)
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var project in projects)
        {
            XDocument document;

            try
            {
                document = XDocument.Load(project);
            }
            catch (Exception exception) when (exception is System.Xml.XmlException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(project) ?? project;

            foreach (var element in document.Descendants())
            {
                if (!string.Equals(element.Name.LocalName, "ProjectReference", StringComparison.Ordinal))
                {
                    continue;
                }

                var include = element.Attribute("Include")?.Value;

                if (include is not { Length: > 0 })
                {
                    continue;
                }

                string? target;

                try
                {
                    target = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar))));
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    continue;
                }

                if (target is { Length: > 0 } && IsPlatformProject(config, target))
                {
                    findings.Add(new Finding("code-placement-drift", $"Project '{PathText.Relative(config.Root, project)}' references the Platform project '{SourceRoots.FolderName(target)}'; a Contracts project depends only on the Kernel, sibling Contracts and LiteBus abstractions.", project, 1, null));
                }
            }
        }
    }

    /// <summary>Whether the referenced project folder is the Platform: the configured Platform root, or a project folder with the Platform suffix.</summary>
    /// <param name="config">The project configuration that holds the platform root.</param>
    /// <param name="target">The referenced project folder.</param>
    /// <returns>True when the reference reaches the Platform; otherwise false.</returns>
    private static bool IsPlatformProject(ConsumerConfig config, string target) =>
        SourceRoots.IsUnder(config.PlatformRoot, target)
        || SourceRoots.FolderName(target).EndsWith(".Platform", StringComparison.OrdinalIgnoreCase);
}

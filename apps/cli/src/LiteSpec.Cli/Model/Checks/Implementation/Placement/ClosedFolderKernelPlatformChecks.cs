using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the repository roots: the Kernel root, the Platform root with its capability folders, and the Rulebooks root.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Reports every folder under the Kernel root outside its grouping folders, and every file directly at the root, at any count: the root holds no files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckKernelRoot(ConsumerConfig config, List<Finding> findings)
    {
        foreach (var child in ChildFolders(config.KernelRoot, findings))
        {
            var name = Path.GetFileName(child);

            if (KernelFolders.Contains(name))
            {
                if (string.Equals(name, "Domain", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var domainChild in ChildFolders(child, findings))
                    {
                        if (string.Equals(Path.GetFileName(domainChild), "Exceptions", StringComparison.OrdinalIgnoreCase))
                        {
                            CheckUseCaseFilesOnly(config, domainChild, "grouping", findings);
                            CheckCodeFilesOnly(config, domainChild, findings);
                            continue;
                        }

                        findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, domainChild)}' sits in grouping '{name}', which holds files and Exceptions/ only.", domainChild, 1, null));
                    }
                }
                else
                {
                    CheckUseCaseFilesOnly(config, child, "grouping", findings);
                }

                CheckCodeFilesOnly(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no Kernel folder; the Kernel holds Domain/, Values/ and Auditing/.", child, 1, null));
        }

        foreach (var file in ChildFiles(config.KernelRoot, findings))
        {
            if (IsProjectBuildFile(Path.GetFileName(file)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the Kernel root, which holds no files; move it into Domain/, Values/ or Auditing/.", file, 1, null));
        }
    }

    /// <summary>Reports every folder under the Platform root that breaks its closed set of capability folders, every file directly at the root, at any count, and each capability past 12 files beside its sub-areas.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPlatformRoot(ConsumerConfig config, List<Finding> findings)
    {
        foreach (var child in ChildFolders(config.PlatformRoot, findings))
        {
            var name = Path.GetFileName(child);

            if (PlatformFolders.Contains(name))
            {
                CheckCapabilityLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no Platform folder.", child, 1, null));
        }

        foreach (var file in ChildFiles(config.PlatformRoot, findings))
        {
            if (IsProjectBuildFile(Path.GetFileName(file)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the Platform root, which holds no files; move it into its capability folder.", file, 1, null));
        }
    }

    /// <summary>Reports the Platform capability past 12 files beside its sub-area folders. Every capability groups into one folder per sub-area of its own naming, while Persistence also holds Migrations with optional provider subfolders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="capability">The absolute capability folder under the Platform root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCapabilityLevel(ConsumerConfig config, string capability, List<Finding> findings)
    {
        var isPersistence = string.Equals(Path.GetFileName(capability), "Persistence", StringComparison.OrdinalIgnoreCase);
        var children = ChildFolders(capability, findings);

        CheckCodeFilesOnly(config, capability, findings);

        foreach (var child in children)
        {
            CheckCodeFilesOnly(config, child, findings);

            if (isPersistence && string.Equals(Path.GetFileName(child), "Migrations", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var nested in ChildFolders(child, findings))
                {
                    CheckUseCaseFilesOnly(config, nested, "migrations", findings);
                    CheckCodeFilesOnly(config, nested, findings);
                }

                continue;
            }

            CheckUseCaseFilesOnly(config, child, "grouping", findings);
        }

        CheckUngrouped(
            config,
            capability,
            children,
            "group them into one folder per sub-area",
            findings,
            [".cs"]);
    }

    /// <summary>Reports every folder under the Rulebooks root that is neither a rulebook model nor a set of a model the folder holds, and every file directly at the root: the root holds one model project per area and one set project per variant. Each model project holds one folder per subject beside its own files, and reports loose files past 12 at the project root or in a subject folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="rulebooks">The absolute Rulebooks folder beside Modules.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/dotnet/architecture#compile-each-rulebook-as-a-model-project-with-its-set-projects</follows>
    private static void CheckRulebookRoot(ConsumerConfig config, string rulebooks, List<Finding> findings)
    {
        var models = ChildFolders(rulebooks, findings)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(SourceRoots.IsRulebookModelName)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var child in ChildFolders(rulebooks, findings))
        {
            var name = Path.GetFileName(child);

            if (SourceRoots.IsRulebookModelName(name))
            {
                CheckRulebookProjectLevel(config, child, findings);
                continue;
            }

            if (SourceRoots.RulebookModelName(child) is { } own && models.Contains(own))
            {
                CheckRulebookProjectLevel(config, child, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no rulebook model or set of a known model; Rulebooks holds one '<Product>.<Area>/' model project per area and one '<Product>.<Area>.<Variant>/' set project per variant.", child, 1, null));
        }

        foreach (var file in ChildFiles(rulebooks, findings))
        {
            if (IsProjectBuildFile(Path.GetFileName(file)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the Rulebooks root, which holds only model and set projects.", file, 1, null));
        }
    }

    /// <summary>Reports the loose files of one rulebook model or set project: past 12 files at the project root beside its subject folders, and past 12 files in a subject folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="project">The absolute rulebook model or set project under the Rulebooks root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRulebookProjectLevel(ConsumerConfig config, string project, List<Finding> findings)
    {
        var children = ChildFolders(project, findings);
        CheckCodeFilesOnly(config, project, findings, allowProjectBuildFiles: true);

        foreach (var child in children)
        {
            CheckUseCaseFilesOnly(config, child, "subject", findings);
            CheckCodeFilesOnly(config, child, findings);
            CheckUngrouped(config, child, ChildFolders(child, findings), "a rulebook subject stays flat and small", findings, [".cs"]);
        }

        CheckUngrouped(config, project, children, "group them into one folder per subject", findings, [".cs"]);
    }
}

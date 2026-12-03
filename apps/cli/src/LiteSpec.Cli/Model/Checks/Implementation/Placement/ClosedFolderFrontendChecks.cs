using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.Implementation.Placement.PlacementPath;

namespace LiteSpec.Cli.Model.Checks.Implementation.Placement;

/// <summary>The closed-folder check for the frontends: each web frontend modules root with kebab-case folders, the shared app folder with its area groupings, and the shared UI package components folder.</summary>
internal static partial class ClosedFolderChecks
{
    /// <summary>Folder names no folder under an application's source tree carries: each accepts anything, so each file belongs in the folder that owns it instead.</summary>
    static readonly HashSet<string> RefusedFrontendFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "shared", "common", "utils", "util", "helpers", "misc", "components", "hooks", "types", "services",
    };

    /// <summary>Reports every module folder under one frontend modules root that names no declared module, every folder under it carrying a refused name, every folder segment outside kebab case, and every shared app folder outside its area groupings. An Android frontend keeps no module mirror, so only its module folders are checked.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose modules root is checked.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendRoot(ConsumerConfig config, FrontendConfig frontend, List<string> modules, List<Finding> findings)
    {
        if (!frontend.Platform.Equals("android", StringComparison.OrdinalIgnoreCase))
        {
            CheckAppShared(config, frontend, findings);
        }

        if (modules.Count == 0 || !Directory.Exists(frontend.ModulesRoot))
        {
            return;
        }

        foreach (var module in ChildFolders(frontend.ModulesRoot))
        {
            var name = Path.GetFileName(module);

            if (!modules.Any(declared => SameName(name, declared)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, module)}' names no declared module.", module, 1, null));
            }
        }

        if (frontend.Platform.Equals("android", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var folder in WalkFolders(frontend.ModulesRoot))
        {
            var name = Path.GetFileName(folder);

            if (RefusedFrontendFolders.Contains(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' carries the refused name '{name}'; move its files into the folder that owns them.", folder, 1, null));
            }
            else if (!IsKebabCase(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' sits outside kebab case; spell it '{Naming.Kebab(name)}'.", folder, 1, null));
            }
        }
    }

    /// <summary>Reports every folder under a web frontend shared app folder outside its area groupings, and every file directly at its root outside the generated records file, at any count. The top keeps only the generated records file; shared session, messages, calls and layout sit in their areas.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose shared app folder is checked.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAppShared(ConsumerConfig config, FrontendConfig frontend, List<Finding> findings)
    {
        var app = frontend.FrameRoot;

        if (!Directory.Exists(app))
        {
            return;
        }

        foreach (var child in ChildFolders(app))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "i18n", StringComparison.OrdinalIgnoreCase))
            {
                CheckLocaleFolders(config, child, findings);
                continue;
            }

            if (AppGroups.Contains(name))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no shared app area; the shared app folder holds session/, i18n/, api/ and ui/.", child, 1, null));
        }

        foreach (var file in ChildFiles(app))
        {
            if (GeneratedFrameFiles.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the shared app folder, which holds only the generated 'litespec-records.ts', 'navigation.generated.ts' and 'tokens.generated.css' beside its area folders; move it into session/, i18n/, api/ or ui/.", file, 1, null));
        }
    }

    /// <summary>Whether a folder name is kebab case: lowercase letters and digits in hyphen-separated words.</summary>
    /// <param name="name">The folder name as written on disk.</param>
    /// <returns>True when the name holds lowercase words joined by single hyphens; otherwise false.</returns>
    private static bool IsKebabCase(string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        var word = false;

        foreach (var character in name)
        {
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                word = true;
            }
            else if (character == '-' && word)
            {
                word = false;
            }
            else
            {
                return false;
            }
        }

        return word;
    }

    /// <summary>Every folder under one root in ordinal order, without build output and tool folders.</summary>
    /// <param name="root">The absolute root to walk.</param>
    /// <returns>The folders under the root in ordinal order.</returns>
    private static List<string> WalkFolders(string root)
    {
        var found = new List<string>();
        var stack = new Stack<string>(ChildFolders(root).Reverse<string>());

        while (stack.Count > 0)
        {
            var folder = stack.Pop();
            found.Add(folder);

            foreach (var child in ChildFolders(folder).Reverse<string>())
            {
                stack.Push(child);
            }
        }

        found.Sort(StringComparer.Ordinal);

        return found;
    }

    /// <summary>Reports every folder under the shared UI package components folder outside its role groupings, and the folder past 12 files with none of them. The top keeps the package index.</summary>
    /// <param name="config">The project configuration that holds the consumer root and the shared package root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSharedComponents(ConsumerConfig config, List<Finding> findings)
    {
        if (config.SharedUiPackageRoot.Length == 0)
        {
            return;
        }

        var components = Path.Combine(config.SharedUiPackageRoot, "src", "components");

        if (!Directory.Exists(components))
        {
            return;
        }

        var children = ChildFolders(components);

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);

            if (UiComponentGroups.Contains(name))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no shared component role; components/ holds fields/, overlays/, layout/, data/, values/ and feedback/.", child, 1, null));
        }

        CheckUngrouped(config, components, children, "group them into fields/, overlays/, layout/, data/, values/ or feedback/", findings);
    }

    /// <summary>
    ///     Reports every folder under the frame <c>i18n/</c> folder that names no locale, every subfolder of a locale
    ///     folder other than <c>screens/</c>, and every subfolder of a locale's <c>screens/</c> folder: the dictionaries
    ///     sit in one folder per locale, with one file per module or frame area and one file per screen under
    ///     <c>screens/</c>.
    /// </summary>
    /// <param name="config">The consumer configuration the check reads.</param>
    /// <param name="i18n">The absolute <c>i18n/</c> folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale</follows>
    private static void CheckLocaleFolders(ConsumerConfig config, string i18n, List<Finding> findings)
    {
        foreach (var child in ChildFolders(i18n))
        {
            if (!IsLocaleName(Path.GetFileName(child)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no locale; the i18n folder holds one folder per locale, such as en/ or nl/.", child, 1, null));
                continue;
            }

            foreach (var folder in ChildFolders(child))
            {
                if (Path.GetFileName(folder) == ScreenDictionaryFolder)
                {
                    CheckUseCaseFilesOnly(config, folder, "screen dictionary folder", findings);
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' sits in locale '{Path.GetFileName(child)}', which holds files and one {ScreenDictionaryFolder}/ folder only.", folder, 1, null));
            }
        }
    }

    /// <summary>The one folder a locale folder may hold: one dictionary file per screen record.</summary>
    private const string ScreenDictionaryFolder = "screens";

    /// <summary>Returns true when the folder name is a language tag: two or three lowercase letters, optionally a hyphen and a two-letter uppercase region.</summary>
    /// <param name="name">The folder name.</param>
    /// <returns>True when the name is a locale; otherwise false.</returns>
    private static bool IsLocaleName(string name)
    {
        var parts = name.Split('-');
        if (parts.Length > 2 || parts[0].Length is < 2 or > 3 || !parts[0].All(char.IsAsciiLetterLower))
        {
            return false;
        }

        return parts.Length == 1 || (parts[1].Length == 2 && parts[1].All(char.IsAsciiLetterUpper));
    }
}

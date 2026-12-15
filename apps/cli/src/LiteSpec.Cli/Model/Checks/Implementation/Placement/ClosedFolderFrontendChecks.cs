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

    /// <summary>Reports every module folder under one frontend modules root that names no declared module, every folder under it carrying a refused name, every folder segment outside kebab case, every use case folder outside its command or query shape, every legacy screen folder, and every shared app folder outside its area groupings.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose modules root is checked.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendRoot(ConsumerConfig config, FrontendConfig frontend, List<string> modules, List<Finding> findings)
    {
        CheckLibFolders(config, frontend, findings);
        CheckAppShared(config, frontend, findings);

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

        foreach (var module in ChildFolders(frontend.ModulesRoot))
        {
            CheckFrontendModule(config, module, findings);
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

    /// <summary>Reports a retired lib/domain folder and checks the screen slices under lib/screens: product components sit in lib/components/product/, and screen slices sit in lib/screens/{screen}/ with unprefixed files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose lib folders are checked.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLibFolders(ConsumerConfig config, FrontendConfig frontend, List<Finding> findings)
    {
        var lib = Path.Combine(frontend.Path, "src", "lib");
        var domain = Path.Combine(lib, "domain");

        if (Directory.Exists(domain))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, domain)}' uses the retired 'domain/' home; product components sit in 'lib/components/product/'.", domain, 1, null));
        }

        var screens = Path.Combine(lib, "screens");

        if (Directory.Exists(screens))
        {
            CheckScreensLevel(config, screens, findings);
        }

        // lib/components/product/ is the recognized home of product components, and lib/app/ is checked as the shared frame, so neither reports here.
    }

    /// <summary>Reports every aggregate folder under one frontend module outside its use case shape and every screens folder outside its screen shape: aggregates hold one folder per use case, and screens holds one folder per screen.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="module">The absolute module folder under the frontend modules root.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendModule(ConsumerConfig config, string module, List<Finding> findings)
    {
        foreach (var child in ChildFolders(module))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "screens", StringComparison.OrdinalIgnoreCase))
            {
                CheckScreensLevel(config, child, findings);
                continue;
            }

            CheckFrontendAggregate(config, child, findings);
        }
    }

    /// <summary>Reports every legacy screen folder under one frontend aggregate folder and every use case folder outside its command or query shape: aggregates hold one folder per use case with no screen folders.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under a frontend module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendAggregate(ConsumerConfig config, string aggregate, List<Finding> findings)
    {
        var aggregateName = Path.GetFileName(aggregate);

        if (aggregateName.EndsWith("-screen", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, aggregate)}' uses the retired '*-screen/' shape; move its logic into 'screens/<screen>/' and remove the '*-screen/' folder.", aggregate, 1, null));
        }

        foreach (var child in ChildFolders(aggregate))
        {
            var name = Path.GetFileName(child);

            if (name.EndsWith("-screen", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses the retired '*-screen/' shape; move its logic into 'screens/{name[..^7]}/' and remove the '*-screen/' folder.", child, 1, null));
                continue;
            }

            CheckFrontendUseCase(config, child, findings);
        }
    }

    /// <summary>Reports every file under one frontend use case folder outside its command or query shape and every subfolder under it, which holds files only: a use case holds command or query with types and the generated file.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under a frontend aggregate.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendUseCase(ConsumerConfig config, string useCase, List<Finding> findings)
    {
        foreach (var child in ChildFolders(useCase))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in use case '{Path.GetFileName(useCase)}', which holds only 'command.ts' or 'query.ts' with 'types.ts' and 'litespec.ts'.", child, 1, null));
        }

        var names = new HashSet<string>(ChildFiles(useCase).Select(Path.GetFileName).OfType<string>(), StringComparer.Ordinal);

        if (names.Contains("action.ts"))
        {
            var file = Path.Combine(useCase, "action.ts");
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired 'action.ts' name; commands sit in 'command.ts'.", file, 1, null));
        }

        if (names.Contains("queries.ts"))
        {
            var file = Path.Combine(useCase, "queries.ts");
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired 'queries.ts' name; queries sit in 'query.ts'.", file, 1, null));
        }

        var hasCommand = names.Contains("command.ts");
        var hasQuery = names.Contains("query.ts");

        if (!hasCommand && !hasQuery && !names.Contains("action.ts") && !names.Contains("queries.ts"))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, useCase)}' holds neither 'command.ts' nor 'query.ts'; a use case holds 'command.ts' for a command or 'query.ts' for a query with 'types.ts' and 'litespec.ts'.", useCase, 1, null));
        }
        else if (hasCommand && hasQuery)
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, useCase)}' holds both 'command.ts' and 'query.ts'; a use case holds only one of them with 'types.ts' and 'litespec.ts'.", useCase, 1, null));
        }

        foreach (var file in ChildFiles(useCase))
        {
            var fileName = Path.GetFileName(file);

            if (string.Equals(fileName, "command.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "query.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "types.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "litespec.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "action.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "queries.ts", StringComparison.Ordinal)
                || fileName.EndsWith(".test.ts", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in use case '{Path.GetFileName(useCase)}', which holds only 'command.ts' or 'query.ts' with 'types.ts' and 'litespec.ts'.", file, 1, null));
        }
    }

    /// <summary>Reports every file directly under one frontend screens folder and every screen folder outside its commands, queries and view shape: screens holds one folder per screen.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="screens">The absolute screens folder under a frontend module.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreensLevel(ConsumerConfig config, string screens, List<Finding> findings)
    {
        foreach (var child in ChildFolders(screens))
        {
            CheckFrontendScreen(config, child, findings);
        }

        foreach (var file in ChildFiles(screens))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'screens/', which holds only one folder per screen.", file, 1, null));
        }
    }

    /// <summary>Reports every file under one frontend screen folder outside its commands, queries, view and cell shape and every subfolder under it, which holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="screen">The absolute screen folder under screens.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendScreen(ConsumerConfig config, string screen, List<Finding> findings)
    {
        var name = Path.GetFileName(screen);

        foreach (var child in ChildFolders(screen))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in screen '{name}', which holds only 'commands.ts', 'queries.ts', 'view.ts', 'state.svelte.ts', 'prefetch.ts' and '<part>-cell.svelte'.", child, 1, null));
        }

        foreach (var file in ChildFiles(screen))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith("-command.ts", StringComparison.Ordinal)
                || fileName.EndsWith("-command.svelte.ts", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired singular '*-command.ts' suffix; screen commands sit in 'commands.ts' or 'commands.svelte.ts'.", file, 1, null));
                continue;
            }

            if (fileName.EndsWith("-query.ts", StringComparison.Ordinal)
                || fileName.EndsWith("-query.svelte.ts", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired singular '*-query.ts' suffix; screen queries sit in 'queries.ts' or 'queries.svelte.ts'.", file, 1, null));
                continue;
            }

            if (string.Equals(fileName, name + "-commands.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-commands.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-queries.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-queries.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-state.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-prefetch.ts", StringComparison.Ordinal)
                || string.Equals(fileName, name + "-view.ts", StringComparison.Ordinal))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' uses the retired prefixed '{fileName}' name; screen slice files sit unprefixed as 'commands.ts', 'queries.ts', 'view.ts', 'state.svelte.ts' and 'prefetch.ts'.", file, 1, null));
                continue;
            }

            if (string.Equals(fileName, "commands.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "commands.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "queries.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "queries.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "view.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "state.svelte.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "prefetch.ts", StringComparison.Ordinal)
                || fileName.EndsWith("-cell.svelte", StringComparison.Ordinal)
                || fileName.EndsWith(".test.ts", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in screen '{name}', which holds only 'commands.ts', 'commands.svelte.ts', 'queries.ts', 'queries.svelte.ts', 'view.ts', 'state.svelte.ts', 'prefetch.ts' and '<part>-cell.svelte'.", file, 1, null));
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

        var castSyncFolders = config.Sync
            .Where(target => target.Kind == "cast" && target.Stack == "svelte")
            .Select(target => Path.GetFullPath(Path.Combine(config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var child in ChildFolders(app))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "i18n", StringComparison.OrdinalIgnoreCase))
            {
                CheckLocaleFolders(config, child, findings);
                continue;
            }

            if (AppGroups.Contains(name) || castSyncFolders.Contains(Path.GetFullPath(child)))
            {
                CheckUseCaseFilesOnly(config, child, "grouping", findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no shared app area; the shared app folder holds session/, i18n/, api/ and ui/.", child, 1, null));
        }

        foreach (var file in ChildFiles(app))
        {
            var fileName = Path.GetFileName(file);

            if (GeneratedFrameFiles.Contains(fileName)
                || (string.Equals(fileName, "cast.ts", StringComparison.OrdinalIgnoreCase) && castSyncFolders.Contains(Path.GetFullPath(app))))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in the shared app folder, which holds only the generated 'litespec-records.ts', 'navigation.generated.ts' and 'screen-contracts.generated.ts' beside its area folders; move it into session/, i18n/, api/ or ui/.", file, 1, null));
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
    ///     Reports every folder under the frame <c>i18n/</c> folder that names no locale, every file directly in
    ///     <c>i18n/</c> outside the flat dictionary shape, and every subfolder of a locale split folder other
    ///     than <c>screens/</c>: each locale dictionary sits in one flat <c>&lt;locale&gt;.ts</c> file beside
    ///     <c>reader-words.svelte.ts</c> and <c>index.ts</c>, with an optional <c>&lt;locale&gt;/</c> split folder
    ///     holding one <c>&lt;area&gt;.ts</c> file per area past 200 keys and one file per screen under <c>screens/</c>.
    /// </summary>
    /// <param name="config">The consumer configuration the check reads.</param>
    /// <param name="i18n">The absolute <c>i18n/</c> folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale</follows>
    private static void CheckLocaleFolders(ConsumerConfig config, string i18n, List<Finding> findings)
    {
        foreach (var file in ChildFiles(i18n))
        {
            var fileName = Path.GetFileName(file);
            var stem = fileName.EndsWith(".ts", StringComparison.Ordinal) ? fileName[..^3] : fileName;

            if (!string.Equals(fileName, "reader-words.svelte.ts", StringComparison.Ordinal)
                && !string.Equals(fileName, "index.ts", StringComparison.Ordinal)
                && !(fileName.EndsWith(".ts", StringComparison.Ordinal)
                    && !fileName.EndsWith(".svelte.ts", StringComparison.Ordinal)
                    && IsLocaleName(stem)))
            {
                findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'i18n/', which holds one flat '<locale>.ts' file per locale, 'reader-words.svelte.ts' and 'index.ts', with an optional '<locale>/<area>.ts' split past 200 keys.", file, 1, null));
            }
        }

        foreach (var child in ChildFolders(i18n))
        {
            if (!IsLocaleName(Path.GetFileName(child)))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no locale; the i18n folder holds one flat '<locale>.ts' file per locale, such as 'en.ts', beside 'reader-words.svelte.ts', with an optional '<locale>/' split folder past 200 keys holding one '<area>.ts' file per area.", child, 1, null));
                continue;
            }

            foreach (var folder in ChildFolders(child))
            {
                if (Path.GetFileName(folder) == ScreenDictionaryFolder)
                {
                    CheckUseCaseFilesOnly(config, folder, "screen dictionary folder", findings);
                    continue;
                }

                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, folder)}' sits in locale '{Path.GetFileName(child)}', which holds '<area>.ts' files and one {ScreenDictionaryFolder}/ folder only.", folder, 1, null));
            }
        }
    }

    /// <summary>The one folder a locale split folder may hold: one dictionary file per screen record.</summary>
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

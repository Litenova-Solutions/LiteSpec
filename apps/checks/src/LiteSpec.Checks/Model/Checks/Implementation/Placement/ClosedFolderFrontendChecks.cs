using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Rules;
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

    /// <summary>Direct folders a web frontend <c>src/lib/</c> folder holds: the shared app frame, the product components, the use-case modules, the screen slices and the hooks. The configured generated client folder is admitted beside these.</summary>
    private static readonly HashSet<string> LibFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "app", "components", "hooks", "modules", "screens",
    };

    /// <summary>Loose files a web frontend <c>src/lib/</c> folder holds beside its area folders: the class-name join helper the generated screen shells look for at its recognized home.</summary>
    private static readonly HashSet<string> LibLooseFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "utils.ts", "utils.js",
    };

    /// <summary>One module entry point re-export of a file directly in the module folder: a <c>from "./..."</c> specifier in the module <c>index.ts</c>.</summary>
    private static readonly Regex ModuleIndexExport = new(@"from\s*[\x22']\./([^""']+)[\x22']", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>An import of an <c>@scope/api</c> hook package: a specifier under an at-sign scope whose path carries an <c>api</c> segment.</summary>
    private static readonly Regex ApiHookImport = new(@"(?:from|import)\s*\(?\s*[\x22']@[A-Za-z0-9_.\-/]*?/api(?:/[A-Za-z0-9_.\-/]*)?[\x22']", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>One ESLint flat-config <c>files</c> array literal in a config file: the text between its square brackets.</summary>
    private static readonly Regex EslintFilesArray = new(@"\bfiles\s*:\s*\[([^\]]*)\]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>One quoted string literal inside a <c>files</c> array.</summary>
    private static readonly Regex QuotedString = new(@"[\x22']([^\x22']+)[\x22']", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The slice file names that carry a use case verb or facet: each command, query, mutation, form and refusal-handler part, in plain and Svelte spellings.</summary>
    private static readonly string[] SliceFileNames =
    [
        "command.ts", "query.ts", "mutation.ts", "form.ts", "refusal-handler.ts",
        "command.svelte.ts", "query.svelte.ts", "mutation.svelte.ts", "form.svelte.ts", "refusal-handler.svelte.ts",
    ];

    /// <summary>Reports every module folder under one frontend modules root that names no declared module, every folder under it carrying a refused name, every folder segment outside kebab case, every use case folder outside its command or query shape, every legacy screen folder, every shared app folder outside its area groupings, every folder and loose file directly in <c>src/lib/</c> outside its closed set, every loose file directly in the modules root, a module folder or an aggregate folder, every screen folder naming no declared screen, and every route folder whose route no declared screen carries.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose modules root is checked.</param>
    /// <param name="modules">The declared module names.</param>
    /// <param name="model">The loaded project model that holds every declared screen record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendRoot(ConsumerConfig config, FrontendConfig frontend, List<string> modules, ProjectModel model, List<Finding> findings)
    {
        var routesImportApiHooks = RoutesImportApiHooks(frontend);
        var devGalleryScreens = DevGalleryScreens(frontend);
        var declaredScreens = DeclaredScreens(model);
        CheckLibFolders(config, frontend, devGalleryScreens, declaredScreens, findings);
        CheckAppShared(config, frontend, findings);
        CheckRoutesLevel(config, frontend, declaredScreens, findings);
        CheckFrontendFilesOutsideLintCoverage(config, frontend, findings);

        if (!Directory.Exists(frontend.ModulesRoot))
        {
            return;
        }

        foreach (var file in ChildFiles(frontend.ModulesRoot))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'src/lib/modules/', which holds only one folder per declared module.", file, 1, null));
        }

        if (modules.Count == 0)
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
            CheckFrontendModule(config, frontend, module, routesImportApiHooks, devGalleryScreens, declaredScreens, findings);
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

    /// <summary>Reports a retired lib/domain folder, every folder directly in <c>src/lib/</c> outside its closed set and every loose file directly in <c>src/lib/</c> outside its recognized helper, and checks the screen slices under lib/screens: product components sit in lib/components/product/, and screen slices sit in lib/screens/{screen}/ with unprefixed files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose lib folders are checked.</param>
    /// <param name="devGalleryScreens">The folder names that back a dev-only gallery route.</param>
    /// <param name="declaredScreens">The declared screen records the screen folders are matched against.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLibFolders(ConsumerConfig config, FrontendConfig frontend, HashSet<string> devGalleryScreens, List<Record> declaredScreens, List<Finding> findings)
    {
        var lib = Path.Combine(frontend.Path, "src", "lib");

        if (!Directory.Exists(lib))
        {
            return;
        }

        var domain = Path.Combine(lib, "domain");

        if (Directory.Exists(domain))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, domain)}' uses the retired 'domain/' home; product components sit in 'lib/components/product/'.", domain, 1, null));
        }

        var admitted = new HashSet<string>(LibFolders, StringComparer.OrdinalIgnoreCase);

        if (frontend.Client is { } client)
        {
            var first = PathText.Relative(Path.GetFullPath(lib), Path.GetFullPath(client.Generated))
                .Split('/', '\\', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault();

            if (first is { Length: > 0 } and not "." and not "..")
            {
                admitted.Add(first);
            }
        }

        foreach (var child in ChildFolders(lib))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "domain", StringComparison.OrdinalIgnoreCase)
                || admitted.Contains(name)
                || IsCoveredByStructureExtension(config, child))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits directly in 'src/lib/', which holds only 'app/', 'components/', 'hooks/', 'modules/', 'screens/' and the configured generated client folder; move it into the folder that owns it.", child, 1, null));
        }

        foreach (var file in ChildFiles(lib))
        {
            if (LibLooseFiles.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'src/lib/', which holds only its area folders and the 'utils.ts' class-name helper; move it into the folder that owns it.", file, 1, null));
        }

        var screens = Path.Combine(lib, "screens");

        if (Directory.Exists(screens))
        {
            CheckScreensLevel(config, screens, devGalleryScreens, declaredScreens, findings);
        }

        var product = Path.Combine(lib, "components", "product");

        if (Directory.Exists(product))
        {
            CheckProductComponents(config, product, findings);
        }
    }

    /// <summary>Reports every feature folder directly in <c>lib/components/product/</c> outside kebab case and every subfolder inside one: product holds loose files beside one level of kebab-case feature folders, and each feature folder holds files only.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="product">The absolute product components folder under <c>src/lib/components/</c>.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProductComponents(ConsumerConfig config, string product, List<Finding> findings)
    {
        foreach (var child in ChildFolders(product))
        {
            if (IsCoveredByStructureExtension(config, child))
            {
                continue;
            }

            var name = Path.GetFileName(child);

            if (!IsKebabCase(name))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'lib/components/product/', which holds only kebab-case feature folders; spell it '{Naming.Kebab(name)}'.", child, 1, null));
            }

            CheckUseCaseFilesOnly(config, child, "feature folder", findings);
        }
    }

    /// <summary>The declared screen records that are not derived, in model order.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <returns>The declared screen records.</returns>
    private static List<Record> DeclaredScreens(ProjectModel model) =>
        model.RecordsOfType(RecordTypes.Screen).Where(record => !record.Derived).ToList();

    /// <summary>The folder name a declared screen takes under a screens folder: the kebab-case name after its entry point, such as loan-list.</summary>
    /// <param name="screen">The declared screen record.</param>
    /// <returns>The screen folder name candidates, in scaffold order.</returns>
    private static List<string> ScreenFolderNames(Record screen)
    {
        var name = Identifiers.TrySplit(screen.Id, out _, out _, out var tail) && tail.Length > 0 ? tail : screen.Id;
        var dot = name.LastIndexOf('.');
        var folded = Naming.Kebab(dot >= 0 ? name[(dot + 1)..] : name);
        var names = new List<string> { folded };
        var full = Naming.Kebab(name);

        if (!string.Equals(full, folded, StringComparison.Ordinal))
        {
            names.Add(full);
        }

        return names;
    }

    /// <summary>Reports every route folder holding a <c>+page.svelte</c> whose route path no declared screen record carries, exempting the dev gallery routes and folders a structure extension covers.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose routes are checked.</param>
    /// <param name="declaredScreens">The declared screen records the route folders are matched against.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRoutesLevel(ConsumerConfig config, FrontendConfig frontend, List<Record> declaredScreens, List<Finding> findings)
    {
        if (declaredScreens.Count == 0 || !Directory.Exists(frontend.RoutesRoot))
        {
            return;
        }

        var admitted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var screen in declaredScreens)
        {
            if (screen.Field(RecordFields.Route) is { Length: > 0 } route)
            {
                admitted.Add(NormalizeRoute(route));
            }
        }

        if (admitted.Count == 0)
        {
            return;
        }

        var stack = new Stack<string>([Path.GetFullPath(frontend.RoutesRoot)]);

        while (stack.Count > 0)
        {
            var folder = stack.Pop();

            foreach (var child in ChildFolders(folder))
            {
                stack.Push(child);
            }

            if (!ChildFiles(folder).Any(file => string.Equals(Path.GetFileName(file), "+page.svelte", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var relative = PathText.Relative(Path.GetFullPath(frontend.RoutesRoot), folder);
            var segments = relative.Split('/', '\\', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length > 0 && segments[0] == ".")
            {
                segments = [];
            }

            if (segments.Length > 0 && string.Equals(segments[0], "dev", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsCoveredByStructureExtension(config, folder))
            {
                continue;
            }

            var route = RoutePathOf(segments);

            if (!admitted.Contains(route))
            {
                findings.Add(new Finding("route-undeclared", $"Route folder '{PathText.Relative(config.Root, folder)}' holds '+page.svelte' for route '{route}', which no declared screen record carries; declare a screen record for it or remove the folder.", folder, 1, null));
            }
        }
    }

    /// <summary>A declared screen route with a leading slash and no trailing slash past root.</summary>
    /// <param name="route">The route the screen record declares.</param>
    /// <returns>The normalized route path.</returns>
    private static string NormalizeRoute(string route)
    {
        var trimmed = route.Trim();

        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        return trimmed.Length > 1 ? trimmed.TrimEnd('/') : trimmed;
    }

    /// <summary>The route path a SvelteKit route folder serves: group segments dropped and each parameter segment in brace spelling.</summary>
    /// <param name="segments">The folder segments under the routes root.</param>
    /// <returns>The route path, or a single slash for the root page.</returns>
    private static string RoutePathOf(string[] segments)
    {
        var parts = new List<string>();

        foreach (var segment in segments)
        {
            if (segment.Length >= 2 && segment[0] == '(' && segment[^1] == ')')
            {
                continue;
            }

            if (segment.Length >= 2 && segment[0] == '[' && segment[^1] == ']')
            {
                var inner = segment[1..^1].Trim('[', ']');
                parts.Add("{" + inner + "}");
                continue;
            }

            parts.Add(segment);
        }

        return parts.Count == 0 ? "/" : "/" + string.Join('/', parts);
    }

    /// <summary>Reports every TypeScript or Svelte file of one frontend that no lint rule reads: a file under neither the <c>src/</c> folder nor a <c>files</c> glob of the frontend ESLint flat config at its root. The tests folder and tool config files directly at the frontend root hold their files by design.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose files are checked.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendFilesOutsideLintCoverage(ConsumerConfig config, FrontendConfig frontend, List<Finding> findings)
    {
        if (frontend.Path.Length == 0 || !Directory.Exists(frontend.Path))
        {
            return;
        }

        var root = Path.GetFullPath(frontend.Path);
        var src = Path.GetFullPath(Path.Combine(root, "src"));
        var tests = Path.GetFullPath(Path.Combine(root, "tests"));
        var lintGlobs = EslintFileGlobs(root);
        var outside = new List<string>();
        var pending = new Stack<string>([root]);

        while (pending.Count > 0)
        {
            var folder = pending.Pop();

            foreach (var child in ChildFolders(folder))
            {
                pending.Push(child);
            }

            foreach (var file in ChildFiles(folder))
            {
                var fileName = Path.GetFileName(file);

                if (!fileName.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                    && !fileName.EndsWith(".svelte", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (IsUnderFolder(src, file) || IsUnderFolder(tests, file))
                {
                    continue;
                }

                if (string.Equals(Path.GetDirectoryName(file), root, StringComparison.OrdinalIgnoreCase)
                    && fileName.EndsWith(".config.ts", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var relative = PathText.Relative(root, file).Replace('\\', '/');

                if (MatchesLintGlobs(lintGlobs, relative))
                {
                    continue;
                }

                outside.Add(file);
            }
        }

        outside.Sort(StringComparer.Ordinal);

        foreach (var file in outside)
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits outside 'src/' and outside every ESLint flat-config 'files' glob, so the lint rules never read it; move it under 'src/' or cover it in the ESLint config.", file, 1, null));
        }
    }

    /// <summary>Every <c>files</c> glob the ESLint flat config files at one frontend root declare, in written order without duplicates.</summary>
    /// <param name="root">The absolute frontend root, already resolved.</param>
    /// <returns>The declared lint globs.</returns>
    private static List<string> EslintFileGlobs(string root)
    {
        var globs = new List<string>();

        foreach (var file in ChildFiles(root))
        {
            if (!Path.GetFileName(file).StartsWith("eslint.config.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (Match array in EslintFilesArray.Matches(text))
            {
                foreach (Match literal in QuotedString.Matches(array.Groups[1].Value))
                {
                    var glob = literal.Groups[1].Value.Trim();

                    if (glob.Length > 0 && !globs.Contains(glob))
                    {
                        globs.Add(glob);
                    }
                }
            }
        }

        return globs;
    }

    /// <summary>Whether one frontend-relative path matches any lint glob, with brace alternates expanded first.</summary>
    /// <param name="globs">The declared lint globs.</param>
    /// <param name="relative">The path relative to the frontend root, with forward slashes.</param>
    /// <returns>True when a glob covers the path; otherwise false.</returns>
    private static bool MatchesLintGlobs(List<string> globs, string relative)
    {
        foreach (var glob in globs)
        {
            var pattern = glob.Trim().Replace('\\', '/');

            if (pattern.StartsWith("./", StringComparison.Ordinal))
            {
                pattern = pattern[2..];
            }

            foreach (var expanded in ExpandBraces(pattern))
            {
                if (Glob.Matches(expanded, relative))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Every pattern one glob expands to when its brace alternates are written out, including nested alternates.</summary>
    /// <param name="pattern">The glob pattern, with forward slashes.</param>
    /// <returns>The expanded patterns.</returns>
    private static List<string> ExpandBraces(string pattern)
    {
        var start = pattern.IndexOf('{');

        if (start < 0)
        {
            return [pattern];
        }

        var depth = 0;
        var end = -1;

        for (var index = start; index < pattern.Length; index++)
        {
            if (pattern[index] == '{')
            {
                depth++;
            }
            else if (pattern[index] == '}' && --depth == 0)
            {
                end = index;
                break;
            }
        }

        if (end < 0)
        {
            return [pattern];
        }

        var expanded = new List<string>();

        foreach (var option in SplitBraceOptions(pattern[(start + 1)..end]))
        {
            expanded.AddRange(ExpandBraces(pattern[..start] + option + pattern[(end + 1)..]));
        }

        return expanded;
    }

    /// <summary>The options inside one brace alternate, split on commas outside nested braces.</summary>
    /// <param name="inside">The text between the braces.</param>
    /// <returns>The options as written.</returns>
    private static List<string> SplitBraceOptions(string inside)
    {
        var options = new List<string>();
        var depth = 0;
        var start = 0;

        for (var index = 0; index <= inside.Length; index++)
        {
            if (index == inside.Length || (inside[index] == ',' && depth == 0))
            {
                options.Add(inside[start..index]);
                start = index + 1;
                continue;
            }

            if (inside[index] == '{')
            {
                depth++;
            }
            else if (inside[index] == '}')
            {
                depth--;
            }
        }

        return options;
    }

    /// <summary>Whether a file sits under one folder, with the folder separator kept as the boundary so a sibling folder with the same prefix never counts.</summary>
    /// <param name="folder">The absolute folder, already resolved.</param>
    /// <param name="file">The absolute file path as enumerated.</param>
    /// <returns>True when the file sits under the folder; otherwise false.</returns>
    private static bool IsUnderFolder(string folder, string file) =>
        Path.GetFullPath(file).StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reports every aggregate folder under one frontend module outside its use case shape, every screens folder outside its screen shape and every loose file directly in the module folder outside its entry point and the files the entry point re-exports: aggregates hold one folder per use case, and screens holds one folder per screen.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="frontend">The frontend whose module is checked.</param>
    /// <param name="module">The absolute module folder under the frontend modules root.</param>
    /// <param name="routesImportApiHooks">Whether the frontend routes import <c>@scope/api</c> hooks directly.</param>
    /// <param name="devGalleryScreens">The folder names that back a dev-only gallery route.</param>
    /// <param name="declaredScreens">The declared screen records the screen folders are matched against.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendModule(ConsumerConfig config, FrontendConfig frontend, string module, bool routesImportApiHooks, HashSet<string> devGalleryScreens, List<Record> declaredScreens, List<Finding> findings)
    {
        var admitted = ModuleLevelFiles(module);

        foreach (var file in ChildFiles(module))
        {
            var fileName = Path.GetFileName(file);

            if (admitted.Contains(fileName)
                || admitted.Contains(Path.GetFileNameWithoutExtension(fileName)))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in module '{Path.GetFileName(module)}', which holds its aggregate folders, its 'screens/' folder and its 'index.ts' entry point with the files the entry point re-exports.", file, 1, null));
        }

        foreach (var child in ChildFolders(module))
        {
            var name = Path.GetFileName(child);

            if (string.Equals(name, "screens", StringComparison.OrdinalIgnoreCase))
            {
                CheckScreensLevel(config, child, devGalleryScreens, declaredScreens, findings);
                continue;
            }

            CheckFrontendAggregate(config, child, routesImportApiHooks, findings);
        }
    }

    /// <summary>The loose file names a frontend module folder holds beside its aggregate folders: its <c>index.ts</c> public entry point and each file the entry point re-exports from the module folder.</summary>
    /// <param name="module">The absolute module folder under the frontend modules root.</param>
    /// <returns>The admitted loose file names.</returns>
    private static HashSet<string> ModuleLevelFiles(string module)
    {
        var admitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "index.ts" };
        var index = Path.Combine(module, "index.ts");

        if (!File.Exists(index))
        {
            return admitted;
        }

        string text;

        try
        {
            text = File.ReadAllText(index);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return admitted;
        }

        foreach (Match match in ModuleIndexExport.Matches(text))
        {
            var segment = match.Groups[1].Value.Replace('\\', '/').Split('/').Last();

            if (segment.Length > 0)
            {
                admitted.Add(segment);
            }
        }

        return admitted;
    }

    /// <summary>Reports every legacy screen folder under one frontend aggregate folder, every loose file directly in the aggregate folder and every use case folder outside its command or query shape: aggregates hold one folder per use case with no screen folders and no loose files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="aggregate">The absolute aggregate folder under a frontend module.</param>
    /// <param name="routesImportApiHooks">Whether the frontend routes import <c>@scope/api</c> hooks directly.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendAggregate(ConsumerConfig config, string aggregate, bool routesImportApiHooks, List<Finding> findings)
    {
        var aggregateName = Path.GetFileName(aggregate);

        if (aggregateName.EndsWith("-screen", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, aggregate)}' uses the retired '*-screen/' shape; move its logic into 'screens/<screen>/' and remove the '*-screen/' folder.", aggregate, 1, null));
        }

        foreach (var file in ChildFiles(aggregate))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in aggregate '{aggregateName}', which holds only one folder per use case.", file, 1, null));
        }

        foreach (var child in ChildFolders(aggregate))
        {
            var name = Path.GetFileName(child);

            if (name.EndsWith("-screen", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' uses the retired '*-screen/' shape; move its logic into 'screens/{name[..^7]}/' and remove the '*-screen/' folder.", child, 1, null));
                continue;
            }

            CheckFrontendUseCase(config, child, routesImportApiHooks, findings);
        }
    }

    /// <summary>Reports every file under one frontend use case folder outside its slice shape and every subfolder under it, which holds files only: a use case holds one slice file with types and the generated file, or no slice file when its routes import the api hooks directly.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="useCase">The absolute use case folder under a frontend aggregate.</param>
    /// <param name="routesImportApiHooks">Whether the frontend routes import <c>@scope/api</c> hooks directly, so no dummy slice file is required.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendUseCase(ConsumerConfig config, string useCase, bool routesImportApiHooks, List<Finding> findings)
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
        var hasSlice = SliceFileNames.Any(names.Contains);

        if (!hasSlice && !routesImportApiHooks && !names.Contains("action.ts") && !names.Contains("queries.ts"))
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

            if (SliceFileNames.Contains(fileName, StringComparer.Ordinal)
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

    /// <summary>Reports every file directly under one frontend screens folder, every screen folder outside its commands, queries and view shape and every screen folder naming no declared screen: screens holds one folder per screen.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="screens">The absolute screens folder under a frontend module.</param>
    /// <param name="devGalleryScreens">The folder names that back a dev-only gallery route.</param>
    /// <param name="declaredScreens">The declared screen records the screen folders are matched against.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreensLevel(ConsumerConfig config, string screens, HashSet<string> devGalleryScreens, List<Record> declaredScreens, List<Finding> findings)
    {
        foreach (var child in ChildFolders(screens))
        {
            var name = Path.GetFileName(child);

            if (declaredScreens.Count > 0
                && !devGalleryScreens.Contains(name)
                && !IsCoveredByStructureExtension(config, child)
                && !declaredScreens.Any(screen => ScreenFolderNames(screen).Any(candidate => SameName(name, candidate))))
            {
                findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' names no declared screen; screen folders hold one folder per declared screen record, named by its kebab-case screen name.", child, 1, null));
            }

            CheckFrontendScreen(config, child, devGalleryScreens, findings);
        }

        foreach (var file in ChildFiles(screens))
        {
            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits directly in 'screens/', which holds only one folder per screen.", file, 1, null));
        }
    }

    /// <summary>Reports every file under one frontend screen folder outside its hand-written commands, queries, view and cell files and its generated slice files, every subfolder under it outside its generated queries, commands and forms slice folders, and every file in a slice folder outside its generated files: a dev-only gallery screen instead presents its components as plain Svelte files.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="screen">The absolute screen folder under screens.</param>
    /// <param name="devGalleryScreens">The folder names that back a dev-only gallery route.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendScreen(ConsumerConfig config, string screen, HashSet<string> devGalleryScreens, List<Finding> findings)
    {
        var name = Path.GetFileName(screen);
        var isDevGallery = devGalleryScreens.Contains(name);

        foreach (var child in ChildFolders(screen))
        {
            var part = Path.GetFileName(child);

            if (string.Equals(part, "queries", StringComparison.OrdinalIgnoreCase)
                || string.Equals(part, "commands", StringComparison.OrdinalIgnoreCase)
                || string.Equals(part, "forms", StringComparison.OrdinalIgnoreCase))
            {
                CheckFrontendScreenSliceFolder(config, child, name, findings);
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in screen '{name}', which holds only 'commands.ts', 'queries.ts', 'view.ts', 'state.svelte.ts', 'prefetch.ts', '<part>-cell.svelte', 'queries.generated.ts', 'commands.generated.ts', 'prefetch.generated.ts' and 'forms.generated.svelte.ts'.", child, 1, null));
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
                || string.Equals(fileName, "queries.generated.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "commands.generated.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "permissions.generated.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "prefetch.generated.ts", StringComparison.Ordinal)
                || string.Equals(fileName, "forms.generated.svelte.ts", StringComparison.Ordinal)
                || fileName.EndsWith("-cell.svelte", StringComparison.Ordinal)
                || (isDevGallery && fileName.EndsWith(".svelte", StringComparison.Ordinal))
                || fileName.EndsWith(".test.ts", StringComparison.Ordinal))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in screen '{name}', which holds only 'commands.ts', 'commands.svelte.ts', 'queries.ts', 'queries.svelte.ts', 'view.ts', 'state.svelte.ts', 'prefetch.ts', '<part>-cell.svelte', 'queries.generated.ts', 'commands.generated.ts', 'prefetch.generated.ts' and 'forms.generated.svelte.ts'.", file, 1, null));
        }
    }

    /// <summary>Reports every subfolder under one frontend screen slice folder, which holds files only, and every file in it outside the generated slice files: each queries, commands or forms part of one screen sits in its own generated file in its slice folder.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute slice folder under one screen folder.</param>
    /// <param name="screen">The screen folder name as written on disk.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendScreenSliceFolder(ConsumerConfig config, string folder, string screen, List<Finding> findings)
    {
        var part = Path.GetFileName(folder);

        foreach (var child in ChildFolders(folder))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in '{part}/' of screen '{screen}', which holds only '*.generated.ts' and '*.generated.svelte.ts' files.", child, 1, null));
        }

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith(".generated.ts", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".generated.svelte.ts", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in '{part}/' of screen '{screen}', which holds only '*.generated.ts' and '*.generated.svelte.ts' files.", file, 1, null));
        }
    }

    /// <summary>Whether any route file of the frontend imports an <c>@scope/api</c> hook package directly, so its use case folders need no dummy slice file.</summary>
    /// <param name="frontend">The frontend whose routes are scanned.</param>
    /// <returns>True when a route imports an api hook package; otherwise false.</returns>
    private static bool RoutesImportApiHooks(FrontendConfig frontend)
    {
        var routes = Path.Combine(frontend.Path, "src", "routes");

        if (!Directory.Exists(routes))
        {
            return false;
        }

        foreach (var file in Directory.EnumerateFiles(routes, "*.*", SearchOption.AllDirectories))
        {
            var extension = Path.GetExtension(file);

            if (!string.Equals(extension, ".ts", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(extension, ".js", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(extension, ".svelte", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (ApiHookImport.IsMatch(text))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The folder names that back a dev-only gallery route: every segment of every route folder below <c>routes/dev/</c> holding a page.</summary>
    /// <param name="frontend">The frontend whose dev routes are scanned.</param>
    /// <returns>The dev gallery folder names.</returns>
    private static HashSet<string> DevGalleryScreens(FrontendConfig frontend)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var dev = Path.Combine(frontend.Path, "src", "routes", "dev");

        if (!Directory.Exists(dev))
        {
            return names;
        }

        foreach (var page in Directory.EnumerateFiles(dev, "+page.svelte", SearchOption.AllDirectories))
        {
            var folder = Path.GetDirectoryName(page) ?? dev;
            var relative = PathText.Relative(dev, folder);

            foreach (var segment in relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '/'],
                StringSplitOptions.RemoveEmptyEntries))
            {
                names.Add(segment);
            }
        }

        return names;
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

            if (string.Equals(name, "screen-contracts", StringComparison.OrdinalIgnoreCase))
            {
                CheckScreenContractsFolder(config, child, findings);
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

    /// <summary>Reports every subfolder under the shared app screen-contracts folder, which holds files only, and every file in it outside the generated screen contract files: each screen contract sits in its own generated file beside the shared contracts file, under the barrel file at the app root.</summary>
    /// <param name="config">The project configuration that holds the consumer root for relative paths.</param>
    /// <param name="folder">The absolute screen-contracts folder under the shared app folder.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreenContractsFolder(ConsumerConfig config, string folder, List<Finding> findings)
    {
        foreach (var child in ChildFolders(folder))
        {
            findings.Add(new Finding("code-placement-drift", $"Folder '{PathText.Relative(config.Root, child)}' sits in 'screen-contracts/', which holds only '*.generated.ts' files.", child, 1, null));
        }

        foreach (var file in ChildFiles(folder))
        {
            var fileName = Path.GetFileName(file);

            if (fileName.EndsWith(".generated.ts", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            findings.Add(new Finding("code-placement-drift", $"File '{PathText.Relative(config.Root, file)}' sits in 'screen-contracts/', which holds only '*.generated.ts' files.", file, 1, null));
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

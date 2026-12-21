using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders generated slot-composed Svelte 5 archetype shells (<c>ListScreenShell.generated.svelte</c>,
///     <c>DetailScreenShell.generated.svelte</c>, <c>FormScreenShell.generated.svelte</c>, and
///     <c>SettingsScreenShell.generated.svelte</c>) once per serving Svelte frontend. A shell is emitted
///     for every CRUD archetype (list, detail, form, and settings) that a page-placement screen of that
///     frontend needs with its required template facts complete; the <c>shell</c> setting on a screen
///     record no longer opts a screen in or out. Each shell accepts a <c>controllers</c> record, list
///     columns carry responsive priorities with <c>min-w-0</c> overflow guards, and a multi-route screen
///     contributes no shell instead of overwriting route files; non-CRUD archetypes (custom, home,
///     and every other layout with no generated shell), non-page placements, and missing template
///     facts emit no shell and no error, and targets outside <c>src/</c> record an explicit sync
///     error. A target path still carrying the <c>{screen}</c> placeholder emits the shared
///     archetype shells into the serving frontend's <c>src/lib/components/blocks</c> folder, once
///     per archetype, instead of one wrapper file per screen. When a UI package is configured, a
///     shell emits only when a floorplan matching its archetype is exported by that package or
///     present as a local block adapter, so no orphan shell referencing a missing floorplan lands
///     on disk.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenShellsRenderer
{
    /// <summary>The ordered CRUD archetypes eligible for generated screen shells.</summary>
    private static readonly string[] CrudArchetypes = ["list", "detail", "form", "settings"];

    /// <summary>The provision identifier every generated archetype shell implements.</summary>
    private const string ShellTraceId = "litespec/packs/svelte/ui-package#generate-shells-for-page-placed-crud-screens-only";

    /// <summary>The default money format pattern when a frontend entry point declares none.</summary>
    private const string DefaultMoneyPattern = "code-and-the-currency-s-own-decimals";

    /// <summary>The default moment format pattern when a frontend entry point declares none.</summary>
    private const string DefaultMomentPattern = "one-form-per-table-with-the-zone-stated-once";

    /// <summary>Collects generated screen shells for the Svelte frontend owning <paramref name="target" />.</summary>
    /// <param name="model">The built project model holding screens, use cases, and frontends.</param>
    /// <param name="target">The <c>screen-shells</c> sync target.</param>
    /// <param name="files">The output list to append generated Svelte shell files to.</param>
    /// <param name="errors">The output list to append eligibility and path errors to.</param>
    public static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        if (!TryResolveFrontend(model, target, out var targetDir, out var servingFrontend, out var pathError))
        {
            errors.Add(pathError!);
            return;
        }

        if (servingFrontend is null)
        {
            return;
        }

        // A derived target path still carries the {screen} placeholder; shared archetype shells
        // belong once per archetype in the serving frontend's blocks folder, not per screen.
        var emissionDir = target.Path.Contains("{screen}", StringComparison.Ordinal)
            ? Path.GetFullPath(Path.Combine(servingFrontend.Path, "src", "lib", "components", "blocks"))
            : targetDir;

        var entryPoints = new HashSet<string>(FrontendRecords.EntryPointsOf(model, servingFrontend), StringComparer.Ordinal);
        var contractsById = SyncPlan.ScreenContracts(model, servingFrontend, [])
            .ToDictionary(contract => contract.Id, StringComparer.Ordinal);
        var formats = SyncPlan.EntryPointFormatsOf(model, servingFrontend);
        var moneyPattern = formats?.Money ?? DefaultMoneyPattern;
        var momentPattern = formats?.Moment ?? DefaultMomentPattern;
        var neededArchetypes = new HashSet<string>(StringComparer.Ordinal);
        var columnPriorities = new Dictionary<string, string>(StringComparer.Ordinal);
        var multiRouteScreens = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in model.Records
            .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
            .Where(record => FrontendRecords.EntryPointOf(record) is { } point && entryPoints.Contains(point))
            .GroupBy(record => record.Id, StringComparer.Ordinal))
        {
            var routes = group
                .Select(record => record.Field(RecordFields.Route) ?? "")
                .Where(route => route.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(route => route, StringComparer.Ordinal)
                .ToList();

            if (routes.Count > 1)
            {
                multiRouteScreens.Add(group.Key);
            }
        }

        foreach (var screen in model.Records
            .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
            .OrderBy(record => record.Field(RecordFields.Route) ?? "", StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal))
        {
            if (FrontendRecords.EntryPointOf(screen) is not { } point || !entryPoints.Contains(point))
            {
                continue;
            }

            if (multiRouteScreens.Contains(screen.Id))
            {
                continue;
            }

            var placement = screen.Field("placement");
            var archetype = PageTemplates.ArchetypeOf(screen.Field("archetype")).Trim().ToLowerInvariant();

            if (placement is { Length: > 0 } && !string.Equals(placement, "page", StringComparison.Ordinal))
            {
                continue;
            }

            // Custom, home, and every other non-CRUD archetype is an explicit no-shell screen:
            // it contributes no shell file and no error.
            if (archetype is not ("list" or "detail" or "form" or "settings"))
            {
                continue;
            }

            contractsById.TryGetValue(screen.Id, out var contract);

            if (!HasRequiredTemplateFacts(archetype, contract))
            {
                continue;
            }

            neededArchetypes.Add(archetype);

            if (string.Equals(archetype, "list", StringComparison.Ordinal))
            {
                foreach (var (name, priority) in ColumnPrioritiesOf(screen))
                {
                    columnPriorities.TryAdd(name, priority);
                }
            }
        }

        foreach (var archetype in CrudArchetypes)
        {
            if (!neededArchetypes.Contains(archetype))
            {
                continue;
            }

            // A configured UI package must export a floorplan matching this archetype (or the
            // frontend must carry the matching local block adapter); otherwise the shell would
            // reference a floorplan nothing exports and sit unreferenced on disk.
            if (!HasMatchingFloorplanExport(archetype, model.Config.UiPackage, servingFrontend?.Path))
            {
                continue;
            }

            var fileName = ShellFileName(archetype);
            var content = RenderShell(
                archetype,
                moneyPattern,
                momentPattern,
                model.Config.UiPackage,
                servingFrontend?.Path,
                columnPriorities.Count > 0 ? columnPriorities : null);
            var shellPath = Path.Combine(emissionDir, fileName);

            if (!files.Any(file => string.Equals(file.AbsolutePath, shellPath, StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.Content, content, StringComparison.Ordinal)))
            {
                files.Add(new SyncPlan.SyncedFile(shellPath, content));
            }
        }
    }

    /// <summary>Renders the generated Svelte 5 shell component for one CRUD archetype.</summary>
    /// <param name="archetype">The CRUD archetype: <c>list</c>, <c>detail</c>, <c>form</c>, or <c>settings</c>.</param>
    /// <param name="moneyPattern">The entry point money formatting pattern.</param>
    /// <param name="momentPattern">The entry point moment formatting pattern.</param>
    /// <param name="uiPackage">Optional shared UI package declaration resolving external floorplan and primitive imports.</param>
    /// <param name="frontendPath">Optional absolute frontend directory used to detect local block adapters and lib alias.</param>
    /// <param name="columnPriorities">Optional responsive column priorities by column name, in table priority vocabulary, for the list shell default.</param>
    /// <returns>The rendered Svelte 5 component text with LF line endings.</returns>
    internal static string RenderShell(
        string archetype,
        string moneyPattern = DefaultMoneyPattern,
        string momentPattern = DefaultMomentPattern,
        UiPackageConfig? uiPackage = null,
        string? frontendPath = null,
        IReadOnlyDictionary<string, string>? columnPriorities = null)
    {
        var imports = ShellImports.Resolve(uiPackage, frontendPath);
        return archetype switch
        {
            "list" => RenderListShell(moneyPattern, momentPattern, imports, columnPriorities),
            "detail" => RenderDetailShell(moneyPattern, momentPattern, imports),
            "form" => RenderFormShell(moneyPattern, momentPattern, imports),
            "settings" => RenderSettingsShell(moneyPattern, momentPattern, imports),
            _ => throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Unsupported shell archetype."),
        };
    }

    /// <summary>Whether a floorplan matching one CRUD archetype is available to a generated shell: a local block adapter in the frontend, or a matching export of the configured UI package.</summary>
    /// <param name="archetype">The CRUD archetype: <c>list</c>, <c>detail</c>, <c>form</c>, or <c>settings</c>.</param>
    /// <param name="uiPackage">The configured <c>ui.package</c>, or null for local starter floorplans.</param>
    /// <param name="frontendPath">Optional absolute frontend directory used to detect a local block adapter.</param>
    /// <returns>True when a matching floorplan export or local adapter exists; otherwise false.</returns>
    internal static bool HasMatchingFloorplanExport(string archetype, UiPackageConfig? uiPackage, string? frontendPath = null) =>
        ShellImports.HasMatchingFloorplanExport(archetype, uiPackage, frontendPath);

    /// <summary>Resolved TypeScript module specifiers and export style for generated screen shells.</summary>
    private sealed record ShellImports(
        string Alert,
        string Button,
        string ListPage,
        string DetailPage,
        string FormPage,
        string SettingsPage,
        bool ListPageNamed,
        bool DetailPageNamed,
        bool FormPageNamed,
        bool SettingsPageNamed,
        bool DetailAsEntityPage,
        string TemplateHelpers,
        string TableHelpers,
        string Combobox,
        string FormFields,
        string CnUtils)
    {
        /// <summary>Creates default local starter imports under <paramref name="libAlias"/>.</summary>
        /// <param name="libAlias">The frontend library import alias, such as <c>#lib</c> or <c>$lib</c>.</param>
        /// <param name="frontendPath">Optional absolute frontend directory used to detect the local class-name helper module.</param>
        /// <returns>The local starter import specifiers.</returns>
        private static ShellImports LocalFor(string libAlias, string? frontendPath = null) => new(
            $"{libAlias}/components/ui/alert/index.js",
            $"{libAlias}/components/ui/button/index.js",
            $"{libAlias}/components/blocks/ListPage.svelte",
            $"{libAlias}/components/blocks/DetailPage.svelte",
            $"{libAlias}/components/blocks/FormPage.svelte",
            $"{libAlias}/components/blocks/SettingsPage.svelte",
            ListPageNamed: false,
            DetailPageNamed: false,
            FormPageNamed: false,
            SettingsPageNamed: false,
            DetailAsEntityPage: false,
            $"{libAlias}/components/blocks/template-helpers.js",
            $"{libAlias}/components/blocks/table-helpers.js",
            $"{libAlias}/components/blocks/Combobox.svelte",
            $"{libAlias}/components/blocks/FormFields.svelte",
            ResolveLocalCnUtils(libAlias, frontendPath));

        /// <summary>Resolves the local class-name utility module path, preferring closed-world <c>class-names</c> locations before falling back to <c>utils.js</c>.</summary>
        /// <param name="libAlias">The configured library import alias without trailing slash.</param>
        /// <param name="frontendPath">Optional absolute frontend directory to probe for local class-name helpers.</param>
        /// <returns>The resolved import specifier for <c>cn</c>.</returns>
        private static string ResolveLocalCnUtils(string libAlias, string? frontendPath)
        {
            if (LocalFileExists(frontendPath, "src/lib/app/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/app/class-names.js"))
            {
                return $"{libAlias}/app/class-names.js";
            }

            if (LocalFileExists(frontendPath, "src/lib/app/ui/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/app/ui/class-names.js"))
            {
                return $"{libAlias}/app/ui/class-names.js";
            }

            if (LocalFileExists(frontendPath, "src/lib/components/ui/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/components/ui/class-names.js"))
            {
                return $"{libAlias}/components/ui/class-names.js";
            }

            return $"{libAlias}/utils.js";
        }

        /// <summary>Resolves shell imports for an optional shared UI package declaration and frontend root.</summary>
        /// <param name="uiPackage">The configured <c>ui.package</c>, or null for local starter imports.</param>
        /// <param name="frontendPath">Optional absolute frontend directory used to detect local block adapters and lib alias.</param>
        /// <returns>The resolved import specifiers.</returns>
        public static ShellImports Resolve(UiPackageConfig? uiPackage, string? frontendPath = null)
        {
            var libAlias = ResolveLibAlias(frontendPath);
            var localDefaults = LocalFor(libAlias, frontendPath);
            if (uiPackage is null || string.IsNullOrWhiteSpace(uiPackage.Name))
            {
                return localDefaults;
            }

            var pkg = uiPackage?.Name?.Trim() ?? "";
            var normalized = NormalizeExports(pkg, uiPackage?.PublicExports ?? []);

            bool HasExport(string subpath)
            {
                if (normalized.Contains(subpath))
                {
                    return true;
                }

                foreach (var entry in normalized)
                {
                    if (entry.EndsWith("/*", StringComparison.Ordinal)
                        && subpath.StartsWith(entry[..^1], StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                return false;
            }

            var hasRoot = normalized.Contains("");
            var hasFloorplans = HasExport("/floorplans");
            var hasBlocksWildcard = HasExport("/blocks/ListPage.svelte");
            var packageNamedFloorplan = hasFloorplans || (!hasBlocksWildcard && hasRoot);

            var hasLocalListPage = LocalFileExists(frontendPath, "src/lib/components/blocks/ListPage.svelte");
            var hasLocalDetailPage = LocalFileExists(frontendPath, "src/lib/components/blocks/DetailPage.svelte");
            var hasLocalFormPage = LocalFileExists(frontendPath, "src/lib/components/blocks/FormPage.svelte");
            var hasLocalSettingsPage = LocalFileExists(frontendPath, "src/lib/components/blocks/SettingsPage.svelte");
            var hasLocalTemplateHelpers =
                LocalFileExists(frontendPath, "src/lib/components/blocks/template-helpers.ts")
                || LocalFileExists(frontendPath, "src/lib/components/blocks/template-helpers.js");
            var hasLocalTableHelpers =
                LocalFileExists(frontendPath, "src/lib/components/blocks/table-helpers.ts")
                || LocalFileExists(frontendPath, "src/lib/components/blocks/table-helpers.js");
            var hasLocalCombobox = LocalFileExists(frontendPath, "src/lib/components/blocks/Combobox.svelte");
            var hasLocalFormFields = LocalFileExists(frontendPath, "src/lib/components/blocks/FormFields.svelte");
            var hasLocalAlert = LocalDirOrFileExists(frontendPath, "src/lib/components/ui/alert");
            var hasLocalButton = LocalDirOrFileExists(frontendPath, "src/lib/components/ui/button");
            var hasLocalUtils =
                LocalFileExists(frontendPath, "src/lib/app/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/app/class-names.js")
                || LocalFileExists(frontendPath, "src/lib/app/ui/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/app/ui/class-names.js")
                || LocalFileExists(frontendPath, "src/lib/components/ui/class-names.ts")
                || LocalFileExists(frontendPath, "src/lib/components/ui/class-names.js")
                || LocalFileExists(frontendPath, "src/lib/utils.ts")
                || LocalFileExists(frontendPath, "src/lib/utils.js");

            string Floorplan(bool isLocal, string localPath, string namedBlock) =>
                isLocal ? localPath
                : hasFloorplans ? $"{pkg}/floorplans"
                : HasExport($"/blocks/{namedBlock}") ? $"{pkg}/blocks/{namedBlock}"
                : hasRoot ? pkg
                : localPath;

            var alert = hasLocalAlert
                ? localDefaults.Alert
                : HasExport("/primitives/alert") ? $"{pkg}/primitives/alert"
                : HasExport("/feedback") ? $"{pkg}/feedback"
                : HasExport("/feedback/alert") ? $"{pkg}/feedback/alert"
                : HasExport("/ui/alert") ? $"{pkg}/ui/alert"
                : localDefaults.Alert;

            var button = hasLocalButton
                ? localDefaults.Button
                : HasExport("/primitives/button") ? $"{pkg}/primitives/button"
                : HasExport("/ui/button") ? $"{pkg}/ui/button"
                : HasExport("/primitives") ? $"{pkg}/primitives"
                : hasRoot ? pkg
                : localDefaults.Button;

            var templateHelpers = hasLocalTemplateHelpers
                ? localDefaults.TemplateHelpers
                : HasExport("/template-helpers") ? $"{pkg}/template-helpers"
                : HasExport("/helpers") ? $"{pkg}/helpers"
                : HasExport("/blocks/template-helpers.js") ? $"{pkg}/blocks/template-helpers.js"
                : hasFloorplans ? $"{pkg}/floorplans"
                : hasRoot ? pkg
                : localDefaults.TemplateHelpers;

            var tableHelpers = hasLocalTableHelpers
                ? localDefaults.TableHelpers
                : HasExport("/table-helpers") ? $"{pkg}/table-helpers"
                : HasExport("/helpers") ? $"{pkg}/helpers"
                : HasExport("/data") ? $"{pkg}/data"
                : HasExport("/blocks/table-helpers.js") ? $"{pkg}/blocks/table-helpers.js"
                : hasFloorplans ? $"{pkg}/floorplans"
                : hasRoot ? pkg
                : localDefaults.TableHelpers;

            var combobox = hasLocalCombobox
                ? localDefaults.Combobox
                : HasExport("/fields") ? $"{pkg}/fields"
                : HasExport("/inputs") ? $"{pkg}/inputs"
                : HasExport("/blocks/Combobox.svelte") ? $"{pkg}/blocks/Combobox.svelte"
                : hasFloorplans ? $"{pkg}/floorplans"
                : hasRoot ? pkg
                : localDefaults.Combobox;

            var formFields = hasLocalFormFields
                ? localDefaults.FormFields
                : HasExport("/fields") ? $"{pkg}/fields"
                : HasExport("/inputs") ? $"{pkg}/inputs"
                : HasExport("/blocks/FormFields.svelte") ? $"{pkg}/blocks/FormFields.svelte"
                : hasFloorplans ? $"{pkg}/floorplans"
                : hasRoot ? pkg
                : localDefaults.FormFields;

            var cnUtils = hasLocalUtils
                ? localDefaults.CnUtils
                : HasExport("/utils") ? $"{pkg}/utils"
                : hasRoot ? pkg
                : localDefaults.CnUtils;

            return new ShellImports(
                alert,
                button,
                Floorplan(hasLocalListPage, localDefaults.ListPage, "ListPage.svelte"),
                Floorplan(hasLocalDetailPage, localDefaults.DetailPage, "DetailPage.svelte"),
                Floorplan(hasLocalFormPage, localDefaults.FormPage, "FormPage.svelte"),
                Floorplan(hasLocalSettingsPage, localDefaults.SettingsPage, "SettingsPage.svelte"),
                ListPageNamed: !hasLocalListPage && packageNamedFloorplan,
                DetailPageNamed: !hasLocalDetailPage && packageNamedFloorplan,
                FormPageNamed: !hasLocalFormPage && packageNamedFloorplan,
                SettingsPageNamed: !hasLocalSettingsPage && packageNamedFloorplan,
                DetailAsEntityPage: !hasLocalDetailPage && packageNamedFloorplan,
                templateHelpers,
                tableHelpers,
                combobox,
                formFields,
                cnUtils);
        }

        /// <summary>Whether a floorplan matching one CRUD archetype is available: the frontend carries the matching local block adapter, or the configured UI package exports a matching floorplan.</summary>
        /// <param name="archetype">The CRUD archetype: <c>list</c>, <c>detail</c>, <c>form</c>, or <c>settings</c>.</param>
        /// <param name="uiPackage">The configured <c>ui.package</c>, or null for local starter floorplans.</param>
        /// <param name="frontendPath">Optional absolute frontend directory used to detect a local block adapter.</param>
        /// <returns>True when no UI package is configured, the local adapter exists, or the package exports the root entry, <c>/floorplans</c>, or the archetype block and, when that package folder is readable on disk, its entry files export the template types the shell imports; otherwise false.</returns>
        public static bool HasMatchingFloorplanExport(string archetype, UiPackageConfig? uiPackage, string? frontendPath = null)
        {
            var block = archetype switch
            {
                "list" => "ListPage.svelte",
                "detail" => "DetailPage.svelte",
                "form" => "FormPage.svelte",
                "settings" => "SettingsPage.svelte",
                _ => throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Unsupported shell archetype."),
            };

            if (uiPackage is null || string.IsNullOrWhiteSpace(uiPackage.Name))
            {
                return true;
            }

            if (LocalFileExists(frontendPath, $"src/lib/components/blocks/{block}"))
            {
                return true;
            }

            var pkg = uiPackage.Name.Trim();
            var normalized = NormalizeExports(pkg, uiPackage.PublicExports ?? []);

            bool HasExport(string subpath)
            {
                if (normalized.Contains(subpath))
                {
                    return true;
                }

                foreach (var entry in normalized)
                {
                    if (entry.EndsWith("/*", StringComparison.Ordinal)
                        && subpath.StartsWith(entry[..^1], StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (!normalized.Contains("")
                && !HasExport("/floorplans")
                && !HasExport($"/blocks/{block}"))
            {
                return false;
            }

            return OnDiskPackageExportsTemplateTypes(archetype, uiPackage, frontendPath, normalized, HasExport);
        }

        /// <summary>Whether the on-disk UI package entry files actually export the template types a shell imports: a configured package whose readable entry source lacks <c>TemplateState</c> (and <c>FormValues</c> / <c>FormRefusal</c> where the archetype imports them) cannot satisfy a generated shell, while a package with no readable entry file keeps the declared-exports verdict.</summary>
        /// <param name="archetype">The CRUD archetype: <c>list</c>, <c>detail</c>, <c>form</c>, or <c>settings</c>.</param>
        /// <param name="uiPackage">The configured <c>ui.package</c> whose resolved folder is inspected.</param>
        /// <param name="frontendPath">Optional absolute frontend directory used to detect local template helpers and resolve a relative package path.</param>
        /// <param name="normalized">The normalized declared export subpaths.</param>
        /// <param name="hasExport">Checks whether a subpath is declared, directly or through a wildcard.</param>
        /// <returns>True when no readable package entry exists or every required template type is exported; otherwise false.</returns>
        private static bool OnDiskPackageExportsTemplateTypes(
            string archetype,
            UiPackageConfig uiPackage,
            string? frontendPath,
            HashSet<string> normalized,
            Func<string, bool> hasExport)
        {
            if (LocalFileExists(frontendPath, "src/lib/components/blocks/template-helpers.ts")
                || LocalFileExists(frontendPath, "src/lib/components/blocks/template-helpers.js"))
            {
                return true;
            }

            var packageDir = ResolveOnDiskPackageDir(uiPackage.Path, frontendPath);

            if (packageDir is null)
            {
                return true;
            }

            var subpaths = new List<string>();

            if (normalized.Contains(""))
            {
                subpaths.Add("");
            }

            foreach (var candidate in new[] { "/floorplans", "/template-helpers", "/helpers", "/blocks/template-helpers.js" })
            {
                if (hasExport(candidate))
                {
                    subpaths.Add(candidate);
                }
            }

            var files = new List<string>();

            foreach (var subpath in subpaths)
            {
                foreach (var file in ResolvePackageEntryFiles(packageDir, subpath))
                {
                    if (!files.Contains(file, StringComparer.OrdinalIgnoreCase))
                    {
                        files.Add(file);
                    }
                }
            }

            if (files.Count == 0)
            {
                return true;
            }

            var texts = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<(string File, int Depth)>();

            foreach (var file in files)
            {
                queue.Enqueue((file, 0));
            }

            while (queue.Count > 0)
            {
                var (file, depth) = queue.Dequeue();

                if (!visited.Add(file))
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

                texts.Add(text);

                if (depth >= 3)
                {
                    continue;
                }

                foreach (var specifier in RelativeReExportsOf(text))
                {
                    var resolved = ResolveRelativeSource(Path.GetDirectoryName(file) ?? packageDir, specifier);

                    if (resolved is not null)
                    {
                        queue.Enqueue((resolved, depth + 1));
                    }
                }
            }

            if (texts.Count == 0)
            {
                return true;
            }

            string[] required = archetype switch
            {
                "list" => ["TemplateState"],
                "detail" => ["TemplateState", "FormRefusal"],
                "form" => ["TemplateState", "FormValues", "FormRefusal"],
                "settings" => ["TemplateState", "FormValues"],
                _ => [],
            };

            return required.All(name => texts.Any(text => ExportsName(text, name)));
        }

        /// <summary>Resolves the configured UI package folder on disk, accepting an absolute path or a relative path resolved against the frontend folder ancestors.</summary>
        /// <param name="packagePath">The resolved <c>ui.package.path</c> value, or empty when omitted.</param>
        /// <param name="frontendPath">Optional absolute frontend directory whose ancestors anchor a relative package path.</param>
        /// <returns>The existing package directory, or null when no package folder exists on disk.</returns>
        private static string? ResolveOnDiskPackageDir(string? packagePath, string? frontendPath)
        {
            if (string.IsNullOrWhiteSpace(packagePath))
            {
                return null;
            }

            if (Path.IsPathRooted(packagePath))
            {
                var rooted = Path.GetFullPath(packagePath);
                return Directory.Exists(rooted) ? rooted : null;
            }

            if (!string.IsNullOrWhiteSpace(frontendPath))
            {
                var ancestor = Path.GetFullPath(frontendPath);

                while (true)
                {
                    var candidate = Path.GetFullPath(Path.Combine(ancestor, packagePath));

                    if (Directory.Exists(candidate))
                    {
                        return candidate;
                    }

                    var parent = Directory.GetParent(ancestor);

                    if (parent is null)
                    {
                        return null;
                    }

                    ancestor = parent.FullName;
                }
            }

            var local = Path.GetFullPath(packagePath);
            return Directory.Exists(local) ? local : null;
        }

        /// <summary>Resolves the readable entry source files for one package subpath from the package <c>exports</c> map and conventional folder layouts.</summary>
        /// <param name="packageDir">The absolute UI package directory.</param>
        /// <param name="subpath">The normalized export subpath, or empty string for the root entry.</param>
        /// <returns>The existing entry source files.</returns>
        private static List<string> ResolvePackageEntryFiles(string packageDir, string subpath)
        {
            var files = new List<string>();

            void Add(string candidate)
            {
                if (!files.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                {
                    files.Add(candidate);
                }
            }

            var declared = PackageJsonEntryTarget(packageDir, subpath);

            if (declared is not null)
            {
                foreach (var file in SourceFilesAt(declared))
                {
                    Add(file);
                }
            }

            foreach (var relative in ConventionalEntryPaths(subpath))
            {
                var rooted = relative.Length == 0
                    ? packageDir
                    : Path.Combine(packageDir, relative.Replace('/', Path.DirectorySeparatorChar));

                foreach (var file in SourceFilesAt(rooted))
                {
                    Add(file);
                }
            }

            return files;
        }

        /// <summary>Lists the conventional package-relative entry locations for one export subpath.</summary>
        /// <param name="subpath">The normalized export subpath, or empty string for the root entry.</param>
        /// <returns>The package-relative folder or module stem paths to probe.</returns>
        private static string[] ConventionalEntryPaths(string subpath) => subpath switch
        {
            "" => ["", "src", "src/svelte", "svelte"],
            "/floorplans" => ["floorplans", "src/floorplans", "src/svelte/floorplans", "svelte/floorplans"],
            "/template-helpers" => ["template-helpers", "src/template-helpers", "src/svelte/template-helpers", "blocks/template-helpers", "src/blocks/template-helpers", "src/svelte/blocks/template-helpers"],
            "/helpers" => ["helpers", "src/helpers", "src/svelte/helpers"],
            "/blocks/template-helpers.js" => ["blocks/template-helpers", "src/blocks/template-helpers", "src/svelte/blocks/template-helpers"],
            _ => [],
        };

        /// <summary>Enumerates the source file at a package path, probing known extensions and index files inside folders.</summary>
        /// <param name="path">The absolute file, module stem, or folder path to probe.</param>
        /// <returns>The existing source files at the path.</returns>
        private static IEnumerable<string> SourceFilesAt(string path)
        {
            if (File.Exists(path))
            {
                yield return path;
                yield break;
            }

            foreach (var extension in new[] { ".ts", ".js", ".mjs" })
            {
                if (File.Exists(path + extension))
                {
                    yield return path + extension;
                }
            }

            if (Directory.Exists(path))
            {
                foreach (var index in new[] { "index.ts", "index.js", "index.mjs" })
                {
                    var candidate = Path.Combine(path, index);

                    if (File.Exists(candidate))
                    {
                        yield return candidate;
                    }
                }
            }
        }

        /// <summary>Reads the entry target <c>package.json</c> declares for one export subpath through the <c>exports</c> map or root entry fields.</summary>
        /// <param name="packageDir">The absolute UI package directory.</param>
        /// <param name="subpath">The normalized export subpath, or empty string for the root entry.</param>
        /// <returns>The resolved absolute entry path, or null when the package manifest declares none.</returns>
        private static string? PackageJsonEntryTarget(string packageDir, string subpath)
        {
            var manifest = Path.Combine(packageDir, "package.json");

            if (!File.Exists(manifest))
            {
                return null;
            }

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(manifest));
                var root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                var key = subpath.Length == 0 ? "." : "." + subpath;

                if (root.TryGetProperty("exports", out var exports))
                {
                    string? target = null;

                    if (exports.ValueKind == JsonValueKind.String && key == ".")
                    {
                        target = exports.GetString();
                    }
                    else if (exports.ValueKind == JsonValueKind.Object
                        && exports.TryGetProperty(key, out var entry))
                    {
                        target = ExportTargetOf(entry);
                    }

                    if (target is { Length: > 0 })
                    {
                        return Path.GetFullPath(Path.Combine(packageDir, target.Replace('/', Path.DirectorySeparatorChar)));
                    }
                }

                if (key == ".")
                {
                    foreach (var field in new[] { "svelte", "types", "main" })
                    {
                        if (root.TryGetProperty(field, out var value)
                            && value.ValueKind == JsonValueKind.String
                            && value.GetString() is { Length: > 0 } fieldTarget)
                        {
                            return Path.GetFullPath(Path.Combine(packageDir, fieldTarget.Replace('/', Path.DirectorySeparatorChar)));
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }

            return null;
        }

        /// <summary>Picks the entry file target from one <c>exports</c> map value, preferring type and Svelte conditions.</summary>
        /// <param name="entry">The parsed <c>exports</c> entry element.</param>
        /// <returns>The declared target specifier, or null when the entry declares none.</returns>
        private static string? ExportTargetOf(JsonElement entry)
        {
            if (entry.ValueKind == JsonValueKind.String)
            {
                return entry.GetString();
            }

            if (entry.ValueKind == JsonValueKind.Object)
            {
                foreach (var condition in new[] { "types", "svelte", "import", "default", "require" })
                {
                    if (entry.TryGetProperty(condition, out var value)
                        && value.ValueKind == JsonValueKind.String
                        && value.GetString() is { Length: > 0 } target)
                    {
                        return target;
                    }
                }

                foreach (var property in entry.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.String
                        && property.Value.GetString() is { Length: > 0 } target)
                    {
                        return target;
                    }
                }
            }

            return null;
        }

        /// <summary>Lists the relative module specifiers a source file re-exports through <c>export ... from</c> statements.</summary>
        /// <param name="text">The entry source text.</param>
        /// <returns>The relative re-export specifiers in source order.</returns>
        private static IEnumerable<string> RelativeReExportsOf(string text)
        {
            foreach (Match match in Regex.Matches(text, @"\bexport\s+(?:\*|\{[^}]*\})\s+from\s+['""](\.[^'""]+)['""]", RegexOptions.Singleline))
            {
                yield return match.Groups[1].Value;
            }
        }

        /// <summary>Resolves a relative re-export specifier against its importing file folder, probing TypeScript extensions.</summary>
        /// <param name="directory">The absolute folder of the importing source file.</param>
        /// <param name="specifier">The relative module specifier.</param>
        /// <returns>The existing source file, or null when the specifier resolves to nothing readable.</returns>
        private static string? ResolveRelativeSource(string directory, string specifier)
        {
            var rooted = Path.GetFullPath(Path.Combine(directory, specifier.Replace('/', Path.DirectorySeparatorChar)));

            foreach (var file in SourceFilesAt(rooted))
            {
                return file;
            }

            if (rooted.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
            {
                var typed = rooted[..^3] + ".ts";

                if (File.Exists(typed))
                {
                    return typed;
                }
            }

            return null;
        }

        /// <summary>Checks whether a source text exports one template type name through a declaration or a braced export list.</summary>
        /// <param name="text">The entry source text.</param>
        /// <param name="name">The template type name to find.</param>
        /// <returns>True when the text exports the name; otherwise false.</returns>
        private static bool ExportsName(string text, string name)
        {
            var escaped = Regex.Escape(name);

            return Regex.IsMatch(text, $@"\bexport\s+(?:declare\s+)?(?:type|interface|const|let|var|class|function|enum)\s+{escaped}\b")
                || Regex.IsMatch(text, $@"\bexport\s+(?:type\s+)?\{{[^}}]*\b{escaped}\b", RegexOptions.Singleline);
        }

        /// <summary>Resolves the frontend library alias (<c>#lib</c> or <c>$lib</c>) from <c>package.json</c> and local block files.</summary>
        /// <param name="frontendPath">The absolute frontend directory path, or null.</param>
        /// <returns>The library import alias without trailing slash.</returns>
        private static string ResolveLibAlias(string? frontendPath)
        {
            if (string.IsNullOrWhiteSpace(frontendPath))
            {
                return "#lib";
            }

            var srcLib = Path.GetFullPath(Path.Combine(frontendPath, "src", "lib"));
            var manifest = Path.Combine(frontendPath, "package.json");

            if (File.Exists(manifest))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(manifest));
                    var root = document.RootElement;

                    if (root.ValueKind == JsonValueKind.Object
                        && root.TryGetProperty("imports", out var imports)
                        && imports.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var entry in imports.EnumerateObject())
                        {
                            if (entry.Name.EndsWith("/*", StringComparison.Ordinal)
                                && entry.Value.ValueKind == JsonValueKind.String
                                && entry.Value.GetString() is { } target
                                && target.EndsWith("/*", StringComparison.Ordinal))
                            {
                                var resolvedTarget = Path.GetFullPath(Path.Combine(frontendPath, target[..^2]));

                                if (string.Equals(resolvedTarget, srcLib, StringComparison.OrdinalIgnoreCase))
                                {
                                    return entry.Name[..^2];
                                }
                            }
                        }
                    }

                    if (HasDependency(root, "@sveltejs/kit"))
                    {
                        return "$lib";
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
                {
                    // Fall through to local file inspection and #lib default.
                }
            }

            var blocksDir = Path.Combine(srcLib, "components", "blocks");

            if (Directory.Exists(blocksDir))
            {
                try
                {
                    var files = Directory.GetFiles(blocksDir);
                    var sawDollarLib = false;
                    var sawHashLib = false;

                    foreach (var file in files)
                    {
                        if (!file.EndsWith(".svelte", StringComparison.OrdinalIgnoreCase)
                            && !file.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                            && !file.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var text = File.ReadAllText(file);

                        if (text.Contains("'$lib/", StringComparison.Ordinal)
                            || text.Contains("\"$lib/", StringComparison.Ordinal))
                        {
                            sawDollarLib = true;
                        }

                        if (text.Contains("'#lib/", StringComparison.Ordinal)
                            || text.Contains("\"#lib/", StringComparison.Ordinal))
                        {
                            sawHashLib = true;
                        }
                    }

                    if (sawDollarLib && !sawHashLib)
                    {
                        return "$lib";
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Default to #lib when block files cannot be read.
                }
            }

            return "#lib";
        }

        /// <summary>Checks whether <paramref name="root"/> declares <paramref name="packageName"/> in any dependency section.</summary>
        /// <param name="root">The parsed <c>package.json</c> root element.</param>
        /// <param name="packageName">The package name to look up.</param>
        /// <returns>True when the dependency is present; otherwise false.</returns>
        private static bool HasDependency(JsonElement root, string packageName)
        {
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var section in new[] { "dependencies", "devDependencies", "peerDependencies", "optionalDependencies" })
            {
                if (root.TryGetProperty(section, out var deps)
                    && deps.ValueKind == JsonValueKind.Object
                    && deps.TryGetProperty(packageName, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Checks whether a relative file path exists under <paramref name="frontendPath"/>.</summary>
        /// <param name="frontendPath">The absolute frontend directory path, or null.</param>
        /// <param name="relativePath">The forward-slash relative file path.</param>
        /// <returns>True when the file exists on disk; otherwise false.</returns>
        private static bool LocalFileExists(string? frontendPath, string relativePath) =>
            !string.IsNullOrWhiteSpace(frontendPath)
            && File.Exists(Path.Combine(frontendPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));

        /// <summary>Checks whether a relative directory or file prefix exists under <paramref name="frontendPath"/>.</summary>
        /// <param name="frontendPath">The absolute frontend directory path, or null.</param>
        /// <param name="relativePath">The forward-slash relative directory or file stem.</param>
        /// <returns>True when the directory or matching source file exists on disk; otherwise false.</returns>
        private static bool LocalDirOrFileExists(string? frontendPath, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(frontendPath))
            {
                return false;
            }

            var path = Path.Combine(frontendPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
            return Directory.Exists(path) || File.Exists(path + ".svelte") || File.Exists(path + ".ts") || File.Exists(path + ".js");
        }

        /// <summary>Normalizes declared package export entries into leading-slash subpaths (or empty string for the root export).</summary>
        /// <param name="pkg">The package name.</param>
        /// <param name="publicExports">The declared <c>publicExports</c> list.</param>
        /// <returns>The normalized export subpaths.</returns>
        private static HashSet<string> NormalizeExports(string pkg, IReadOnlyList<string> publicExports)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);

            foreach (var raw in publicExports)
            {
                var entry = raw.Trim();

                if (entry.Length == 0)
                {
                    continue;
                }

                if (string.Equals(entry, ".", StringComparison.Ordinal)
                    || string.Equals(entry, pkg, StringComparison.Ordinal))
                {
                    set.Add("");
                }
                else if (entry.StartsWith("./", StringComparison.Ordinal))
                {
                    set.Add(entry[1..]);
                }
                else if (entry.StartsWith(pkg + "/", StringComparison.Ordinal))
                {
                    set.Add(entry[pkg.Length..]);
                }
                else if (entry.StartsWith('/'))
                {
                    set.Add(entry);
                }
            }

            return set;
        }
    }

    /// <summary>Resolves the generated shell filename for a CRUD archetype.</summary>
    /// <param name="archetype">The CRUD archetype.</param>
    /// <returns>The <c>*ScreenShell.generated.svelte</c> filename.</returns>
    internal static string ShellFileName(string archetype) => archetype switch
    {
        "list" => "ListScreenShell.generated.svelte",
        "detail" => "DetailScreenShell.generated.svelte",
        "form" => "FormScreenShell.generated.svelte",
        "settings" => "SettingsScreenShell.generated.svelte",
        _ => throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Unsupported shell archetype."),
    };

    /// <summary>Resolves the target folder and matching Svelte frontend, verifying that the target stays inside <c>src/</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The <c>screen-shells</c> target.</param>
    /// <param name="targetDir">The resolved absolute target folder.</param>
    /// <param name="frontend">The Svelte frontend whose <c>src/</c> folder owns the target, or null when no Svelte frontend is configured.</param>
    /// <param name="error">The error message when the target resolves outside <c>src/</c>.</param>
    /// <returns>True when the target resolves inside a frontend <c>src/</c> tree; otherwise false.</returns>
    private static bool TryResolveFrontend(
        ProjectModel model,
        SyncTarget target,
        out string targetDir,
        out FrontendConfig? frontend,
        out string? error)
    {
        targetDir = Path.GetFullPath(Path.Combine(model.Config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));
        frontend = null;
        error = null;

        var svelteFrontends = model.Config.Frontends
            .Where(candidate => candidate.Platform == "svelte")
            .ToList();

        if (svelteFrontends.Count == 0)
        {
            var normalized = "/" + target.Path.Replace('\\', '/').Trim('/') + "/";

            if (!normalized.Contains("/src/", StringComparison.OrdinalIgnoreCase))
            {
                error = $"Sync target 'screen-shells' path '{target.Path}' must resolve inside a Svelte frontend's 'src/' directory.";
                return false;
            }

            return true;
        }

        foreach (var candidate in svelteFrontends)
        {
            var srcRoot = Path.GetFullPath(Path.Combine(candidate.Path, "src"));

            if (string.Equals(targetDir, srcRoot, StringComparison.OrdinalIgnoreCase)
                || targetDir.StartsWith(srcRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                frontend = candidate;
                return true;
            }
        }

        error = $"Sync target 'screen-shells' path '{target.Path}' must resolve inside a Svelte frontend's 'src/' directory.";
        return false;
    }

    /// <summary>Determines whether a CRUD screen supplies the required template facts for its generated shell.</summary>
    /// <param name="archetype">The CRUD archetype.</param>
    /// <param name="contract">The built screen contract, or null when no route contract exists.</param>
    /// <returns>True when every required fact is present; otherwise false.</returns>
    private static bool HasRequiredTemplateFacts(
        string archetype,
        ScreenContractsRenderer.ScreenContract? contract) =>
        archetype switch
        {
            "list" => contract is { Columns: { Count: > 0 }, List: not null },
            "detail" => contract is { Detail: { Read.Length: > 0, Identity.Length: > 0 } },
            "form" => contract is { Form.Command.Length: > 0 },
            "settings" => contract is { Settings.Sections.Count: > 0 },
            _ => false,
        };

    /// <summary>Reads the responsive column priorities a list screen record declares, mapping the record vocabulary to table column priorities.</summary>
    /// <param name="screen">The list screen record.</param>
    /// <returns>The column name and table priority pairs in record order; the record value <c>detail</c> maps to the table value <c>optional</c>.</returns>
    private static List<(string Name, string Priority)> ColumnPrioritiesOf(Record screen)
    {
        var pairs = new List<(string Name, string Priority)>();

        if (screen.Raw.ValueKind != JsonValueKind.Object
            || !screen.Raw.TryGetProperty("columns", out var columns)
            || columns.ValueKind != JsonValueKind.Array)
        {
            return pairs;
        }

        foreach (var entry in columns.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty("name", out var nameElement)
                || nameElement.ValueKind != JsonValueKind.String
                || nameElement.GetString() is not { Length: > 0 } name
                || !entry.TryGetProperty("priority", out var priorityElement)
                || priorityElement.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var priority = priorityElement.GetString() switch
            {
                "primary" => "primary",
                "secondary" => "secondary",
                "detail" => "optional",
                _ => null,
            };

            if (priority is not null)
            {
                pairs.Add((name, priority));
            }
        }

        return pairs;
    }

    /// <summary>Renders <c>ListScreenShell.generated.svelte</c> wrapping <c>ListPage</c> with all shared and list-specific props and snippets.</summary>
    /// <param name="moneyPattern">The entry point money pattern.</param>
    /// <param name="momentPattern">The entry point moment pattern.</param>
    /// <param name="imports">The resolved module import specifiers.</param>
    /// <param name="columnPriorities">Optional responsive column priorities by column name used as the shell default.</param>
    /// <returns>The Svelte 5 file text.</returns>
    private static string RenderListShell(
        string moneyPattern,
        string momentPattern,
        ShellImports imports,
        IReadOnlyDictionary<string, string>? columnPriorities = null)
    {
        var listImportOpen = imports.ListPageNamed
            ? "\timport {\n\t\tListPage,"
            : "\timport ListPage, {";
        var columnPrioritiesDefault = columnPriorities is { Count: > 0 }
            ? "{ "
                + string.Join(
                    ", ",
                    columnPriorities
                        .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                        .Select(pair => $"\"{SyncNaming.EscapeLiteral(pair.Key)}\": \"{SyncNaming.EscapeLiteral(pair.Value)}\""))
                + " }"
            : "undefined";
        var lines = new List<string>
        {
            $"<!-- {SyncNaming.HeaderText} -->",
            $"<!-- @implements {ShellTraceId} -->",
            "<script lang=\"ts\" module>",
            $"\timport type {{ TemplateState }} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            "",
            "\texport interface TrailCrumb {",
            "\t\tlabel: string;",
            "\t\thref?: string | undefined;",
            "\t}",
            "",
            "\texport interface ScreenShellContext {",
            "\t\tcanRender?: boolean | undefined;",
            "\t\tpageState?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tpermissions?: readonly string[] | undefined;",
            "\t}",
            "",
            "\texport interface ListPagingProps {",
            "\t\tpageIndex?: number | undefined;",
            "\t\tpageSize?: number | null | undefined;",
            "\t\thasMore?: boolean | undefined;",
            "\t\tloadingMore?: boolean | undefined;",
            "\t\tloadMoreLabel?: string | undefined;",
            "\t\tonPage?: ((pageIndex: number) => void) | undefined;",
            "\t\tonLoadMore?: (() => void) | undefined;",
            "\t}",
            "",
            "\texport interface ListSortingProps {",
            "\t\tcolumnId?: string | undefined;",
            "\t\tdesc?: boolean | undefined;",
            "\t\tonSortChange?: ((columnId: string, desc: boolean) => void) | undefined;",
            "\t}",
            "",
            "\texport interface ListFacetEntry {",
            "\t\tname: string;",
            "\t\tlabel?: string | undefined;",
            "\t\tchoices: readonly string[];",
            "\t}",
            "",
            "\texport interface ListExportOptions {",
            "\t\tlabel?: string | undefined;",
            "\t\tonExport?: (() => void) | undefined;",
            "\t}",
            "",
            "\texport type ScreenColumnPriority = 'primary' | 'secondary' | 'optional';",
            "",
            "\texport interface ScreenShellController {",
            "\t\tform?: unknown;",
            "\t\tfieldErrors?: Record<string, string> | undefined;",
            "\t\terrors?: Record<string, string> | undefined;",
            "\t\trefusal?: { field?: string; text: string } | undefined;",
            "\t\trefusalCode?: string | null | undefined;",
            "\t\trefusalCopy?: string | null | undefined;",
            "\t\tproblem?: unknown;",
            "\t\tisSubmitting?: boolean | undefined;",
            "\t\tsubmit?: (() => void | Promise<void>) | undefined;",
            "\t}",
            "</script>",
            "",
            "<script lang=\"ts\" generics=\"C extends ListContract = ListContract\">",
            $"\timport * as Alert from '{SyncNaming.EscapeLiteral(imports.Alert)}';",
            $"\timport {{ Button }} from '{SyncNaming.EscapeLiteral(imports.Button)}';",
            listImportOpen,
            "\t\ttype ListContract,",
            "\t\ttype ListEntryFormats,",
            "\t\ttype ListPageLabelsFor,",
            "\t\ttype RowFor",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.ListPage)}';",
            $"\timport type {{ DataTableColumn }} from '{SyncNaming.EscapeLiteral(imports.TableHelpers)}';",
            "\timport {",
            "\t\treadForcedState,",
            "\t\ttemplateStates,",
            "\t\ttype TemplateCommand",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            $"\timport {{ cn }} from '{SyncNaming.EscapeLiteral(imports.CnUtils)}';",
            "\timport { onMount, type Snippet } from 'svelte';",
            "",
            "\tconst defaultEntryFormats: ListEntryFormats = {",
            $"\t\tmoney: '{SyncNaming.EscapeLiteral(moneyPattern)}',",
            $"\t\tmoment: '{SyncNaming.EscapeLiteral(momentPattern)}'",
            "\t};",
            "",
            "\tlet {",
            "\t\tcontract,",
            "\t\tlabels,",
            "\t\tscreen = undefined,",
            "\t\tstate: stateProp = undefined,",
            "\t\terror = undefined,",
            "\t\tonRetry = undefined,",
            "\t\tcommands = [],",
            "\t\tbackHref = undefined,",
            "\t\ttrail = undefined,",
            "\t\tentryFormats = defaultEntryFormats,",
            "\t\trows,",
            "\t\ttotal,",
            "\t\trowKey = undefined,",
            "\t\trowHref = undefined,",
            "\t\tcolumns = undefined,",
            "\t\tcontrollers = undefined,",
            $"\t\tcolumnPriorities = {columnPrioritiesDefault},",
            "\t\tpaging = undefined,",
            "\t\tsorting = undefined,",
            "\t\tappliedFilters = {},",
            "\t\tonFilter = undefined,",
            "\t\tfacets = undefined,",
            "\t\tsearchValue = $bindable(''),",
            "\t\tonSearch = undefined,",
            "\t\tonClearFilters = undefined,",
            "\t\texportable = false,",
            "\t\tcompact = false,",
            "\t\thighlight = undefined,",
            "\t\tnotice = undefined,",
            "\t\theaderActions = undefined,",
            "\t\ttabs = undefined,",
            "\t\tdialogs = undefined,",
            "\t\tcells = undefined,",
            "\t\trowActions = undefined,",
            "\t\tbulkBar = undefined,",
            "\t\tsummary = undefined,",
            "\t\ttoolbarExtra = undefined,",
            "\t\tempty = undefined,",
            "\t\tdetailDrawer = undefined,",
            "\t\tclass: className = ''",
            "\t}: {",
            "\t\tcontract: C;",
            "\t\tlabels: ListPageLabelsFor<C>;",
            "\t\tscreen?: ScreenShellContext | undefined;",
            "\t\tstate?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tcommands?: readonly TemplateCommand[] | undefined;",
            "\t\tbackHref?: string | undefined;",
            "\t\ttrail?: readonly TrailCrumb[] | undefined;",
            "\t\tentryFormats?: ListEntryFormats | undefined;",
            "\t\trows: readonly RowFor<C>[];",
            "\t\ttotal: number;",
            "\t\trowKey?: ((row: RowFor<C>, index: number) => string) | undefined;",
            "\t\trowHref?: ((row: RowFor<C>) => string | null | undefined) | undefined;",
            "\t\tcolumns?: readonly DataTableColumn<RowFor<C>>[] | undefined;",
            "\t\tcontrollers?: Record<string, ScreenShellController> | undefined;",
            "\t\tcolumnPriorities?: Record<string, ScreenColumnPriority> | undefined;",
            "\t\tpaging?: ListPagingProps | undefined;",
            "\t\tsorting?: ListSortingProps | undefined;",
            "\t\tappliedFilters?: Record<string, string | null> | undefined;",
            "\t\tonFilter?: ((name: string, value: string | null) => void) | undefined;",
            "\t\tfacets?: Snippet | readonly ListFacetEntry[] | undefined;",
            "\t\tsearchValue?: string | undefined;",
            "\t\tonSearch?: ((value: string) => void) | undefined;",
            "\t\tonClearFilters?: (() => void) | undefined;",
            "\t\texportable?: boolean | ListExportOptions | undefined;",
            "\t\tcompact?: boolean | undefined;",
            "\t\thighlight?: ((row: RowFor<C>) => boolean) | string | undefined;",
            "\t\tnotice?: Snippet | undefined;",
            "\t\theaderActions?: Snippet | undefined;",
            "\t\ttabs?: Snippet | undefined;",
            "\t\tdialogs?: Snippet | undefined;",
            "\t\tcells?: Snippet<[RowFor<C>, string]> | undefined;",
            "\t\trowActions?: Snippet<[RowFor<C>]> | undefined;",
            "\t\tbulkBar?: Snippet | undefined;",
            "\t\tsummary?: Snippet | undefined;",
            "\t\ttoolbarExtra?: Snippet | undefined;",
            "\t\tempty?: Snippet | undefined;",
            "\t\tdetailDrawer?: Snippet | undefined;",
            "\t\tclass?: string | undefined;",
            "\t} = $props();",
            "",
        };

        AppendSharedProblemAndSweepHelpers(lines);

        lines.AddRange([
            "\tconst listPageState = $derived<TemplateState>(",
            "\t\teffectiveState === 'empty'",
            "\t\t\t? (Object.values(appliedFilters).some((value) => value !== null && value !== '') ? 'no-results' : 'first-use')",
            "\t\t\t: effectiveState",
            "\t);",
            "\tconst resolvedColumns = $derived(columns ?? contract.columns.map((column) => ({ id: column.name, header: labels.columns[column.name as C['columns'][number]['name']] ?? column.name, kind: column.kind, priority: columnPriorities?.[column.name] ?? 'primary' })));",
            "\tfunction columnPriorityClassOf(priority: DataTableColumn<RowFor<C>>['priority']): string {",
            "\t\tif (priority === 'secondary') return 'hidden @md:block';",
            "\t\tif (priority === 'optional') return 'hidden @3xl:block';",
            "\t\treturn '';",
            "\t}",
            "\tconst resolvedCommands = $derived<readonly TemplateCommand[]>([",
            "\t\t...commands,",
            "\t\t...(typeof exportable === 'object' && exportable !== null && exportable.onExport",
            "\t\t\t? [{ id: 'export', label: exportable.label ?? 'Export', onclick: exportable.onExport }]",
            "\t\t\t: []),",
            "\t\t...(controllers === undefined",
            "\t\t\t? []",
            "\t\t\t: Object.entries(controllers).flatMap(([commandId, ctrl]) =>",
            "\t\t\t\tctrl.submit !== undefined && !commands.some((command) => command.id === commandId)",
            "\t\t\t\t\t? [{ id: commandId, label: commandId, onclick: () => ctrl.submit?.() }]",
            "\t\t\t\t\t: [])),",
            "\t]);",
            "\tconst hasFilters = $derived(Object.values(appliedFilters).some((value) => value !== null && value !== ''));",
            "\tfunction resolveRowKey(row: RowFor<C>, index: number): string {",
            "\t\tif (rowKey !== undefined) return rowKey(row, index);",
            "\t\tconst value = (row as Record<string, unknown>)[contract.list.identity];",
            "\t\treturn typeof value === 'string' && value.length > 0 ? value : String(index);",
            "\t}",
            "\tconst isHighlighted = (row: RowFor<C>): boolean =>",
            "\t\ttypeof highlight === 'function' ? highlight(row) : typeof highlight === 'string' && highlight.length > 0 ? resolveRowKey(row, 0) === highlight : false;",
            "\tconst resolvedLabels = $derived<ListPageLabelsFor<C>>({",
            "\t\t...labels,",
            "\t\tstates: {",
            "\t\t\t...labels.states,",
            "\t\t\t...(problem !== null",
            "\t\t\t\t? { error: { title: labels.states.error?.title ?? problem.title, description: problem.detail ?? labels.states.error?.description } }",
            "\t\t\t\t: {})",
            "\t\t}",
            "\t});",
            "</script>",
            "",
            "<div",
            "\tdata-shell=\"ListScreenShell\"",
            "\tdata-state={effectiveState}",
            "\tdata-compact={compact ? 'true' : undefined}",
            "\tdata-sort-column={sorting?.columnId}",
            "\tdata-sort-desc={sorting?.desc ? 'true' : undefined}",
            "\tclass={cn('@container flex w-full min-w-0 flex-col gap-4', className)}",
            ">",
        ]);

        AppendSharedShellChrome(lines, includeBackButton: true);

        lines.AddRange([
            "\t{#if effectiveState !== 'forbidden'}",
            "\t\t{#if typeof facets === 'function'}",
            "\t\t\t<div data-region=\"facets\" class=\"flex flex-wrap items-center gap-2\">{@render facets()}</div>",
            "\t\t{:else if Array.isArray(facets) && facets.length > 0}",
            "\t\t\t<div data-region=\"facets\" class=\"flex flex-wrap items-center gap-2\">",
            "\t\t\t\t{#each facets as facet (facet.name)}",
            "\t\t\t\t\t<span class=\"text-xs text-muted-foreground\">{facet.label ?? labels.filters[facet.name] ?? facet.name}</span>",
            "\t\t\t\t{/each}",
            "\t\t\t</div>",
            "\t\t{/if}",
            "\t\t{#if toolbarExtra !== undefined || (onClearFilters !== undefined && hasFilters)}",
            "\t\t\t<div data-region=\"toolbar-extra\" class=\"flex flex-wrap items-center justify-between gap-2\">",
            "\t\t\t\t{#if toolbarExtra !== undefined}{@render toolbarExtra()}{/if}",
            "\t\t\t\t{#if onClearFilters !== undefined && hasFilters}",
            "\t\t\t\t\t<Button variant=\"ghost\" size=\"sm\" onclick={onClearFilters}>Clear filters</Button>",
            "\t\t\t\t{/if}",
            "\t\t\t</div>",
            "\t\t{/if}",
            "\t{/if}",
            "\t<ListPage",
            "\t\t{contract}",
            "\t\t{entryFormats}",
            "\t\tlabels={resolvedLabels}",
            "\t\t{rows}",
            "\t\t{total}",
            "\t\tpageIndex={paging?.pageIndex ?? 0}",
            "\t\tonPage={paging?.onPage}",
            "\t\tonLoadMore={paging?.onLoadMore}",
            "\t\thasMore={paging?.hasMore ?? false}",
            "\t\tloadingMore={paging?.loadingMore ?? false}",
            "\t\tloadMoreLabel={paging?.loadMoreLabel}",
            "\t\t{appliedFilters}",
            "\t\t{onFilter}",
            "\t\tbind:searchValue",
            "\t\t{onSearch}",
            "\t\tstate={listPageState}",
            "\t\tcommands={resolvedCommands}",
            "\t\tonRetry={effectiveOnRetry}",
            "\t\t{rowHref}",
            "\t\t{summary}",
            "\t\t{bulkBar}",
            "\t\t{detailDrawer}",
            "\t/>",
            "\t{#if empty !== undefined && (effectiveState === 'empty' || effectiveState === 'first-use' || effectiveState === 'no-results')}",
            "\t\t<div data-region=\"empty\">{@render empty()}</div>",
            "\t{/if}",
            "\t{#if effectiveState === 'ready' && rows.length > 0 && (cells !== undefined || rowActions !== undefined)}",
            "\t\t<div data-region=\"row-slots\" class=\"flex min-w-0 flex-col gap-2\">",
            "\t\t\t{#each rows as row, index (resolveRowKey(row, index))}",
            "\t\t\t\t<div data-highlighted={isHighlighted(row) ? 'true' : undefined} class=\"flex min-w-0 flex-wrap items-center justify-between gap-2\">",
            "\t\t\t\t\t{#if cells !== undefined}",
            "\t\t\t\t\t\t{#each resolvedColumns as col (col.id)}",
            "\t\t\t\t\t\t\t<div class={cn('min-w-0', columnPriorityClassOf(col.priority))}>{@render cells(row, col.id)}</div>",
            "\t\t\t\t\t\t{/each}",
            "\t\t\t\t\t{/if}",
            "\t\t\t\t\t{#if rowActions !== undefined}",
            "\t\t\t\t\t\t<div data-region=\"row-actions\">{@render rowActions(row)}</div>",
            "\t\t\t\t\t{/if}",
            "\t\t\t\t</div>",
            "\t\t\t{/each}",
            "\t\t</div>",
            "\t{/if}",
            "\t{#if dialogs !== undefined}",
            "\t\t<div data-region=\"dialogs\">{@render dialogs()}</div>",
            "\t{/if}",
            "</div>",
        ]);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders <c>DetailScreenShell.generated.svelte</c> wrapping <c>DetailPage</c> with all shared and detail-specific props and snippets.</summary>
    /// <param name="moneyPattern">The entry point money pattern.</param>
    /// <param name="momentPattern">The entry point moment pattern.</param>
    /// <param name="imports">The resolved module import specifiers.</param>
    /// <returns>The Svelte 5 file text.</returns>
    private static string RenderDetailShell(string moneyPattern, string momentPattern, ShellImports imports)
    {
        var detailComponent = imports.DetailAsEntityPage ? "EntityPage as DetailPage" : "DetailPage";
        var detailImportOpen = imports.DetailPageNamed
            ? $"\timport {{\n\t\t{detailComponent},"
            : $"\timport {detailComponent}, {{";
        var lines = new List<string>
        {
            $"<!-- {SyncNaming.HeaderText} -->",
            $"<!-- @implements {ShellTraceId} -->",
            "<script lang=\"ts\" module>",
            $"\timport type {{ TemplateState }} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            "",
            "\texport interface TrailCrumb {",
            "\t\tlabel: string;",
            "\t\thref?: string | undefined;",
            "\t}",
            "",
            "\texport interface ScreenShellContext {",
            "\t\tcanRender?: boolean | undefined;",
            "\t\tpageState?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tpermissions?: readonly string[] | undefined;",
            "\t}",
            "",
            "\texport interface ScreenShellController {",
            "\t\tform?: unknown;",
            "\t\tfieldErrors?: Record<string, string> | undefined;",
            "\t\terrors?: Record<string, string> | undefined;",
            "\t\trefusal?: { field?: string; text: string } | undefined;",
            "\t\trefusalCode?: string | null | undefined;",
            "\t\trefusalCopy?: string | null | undefined;",
            "\t\tproblem?: unknown;",
            "\t\tisSubmitting?: boolean | undefined;",
            "\t\tsubmit?: (() => void | Promise<void>) | undefined;",
            "\t}",
            "</script>",
            "",
            "<script lang=\"ts\">",
            $"\timport * as Alert from '{SyncNaming.EscapeLiteral(imports.Alert)}';",
            $"\timport {{ Button }} from '{SyncNaming.EscapeLiteral(imports.Button)}';",
            detailImportOpen,
            "\t\ttype DetailContract,",
            "\t\ttype DetailEntryFormats,",
            "\t\ttype DetailPageLabels,",
            "\t\ttype DetailRecord",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.DetailPage)}';",
            "\timport {",
            "\t\treadForcedState,",
            "\t\ttemplateStates,",
            "\t\ttype FormRefusal,",
            "\t\ttype TemplateCommand",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            $"\timport {{ cn }} from '{SyncNaming.EscapeLiteral(imports.CnUtils)}';",
            "\timport { onMount, type Snippet } from 'svelte';",
            "",
            "\tconst defaultEntryFormats: DetailEntryFormats = {",
            $"\t\tmoney: '{SyncNaming.EscapeLiteral(moneyPattern)}',",
            $"\t\tmoment: '{SyncNaming.EscapeLiteral(momentPattern)}'",
            "\t};",
            "",
            "\tlet {",
            "\t\tcontract,",
            "\t\tlabels,",
            "\t\tscreen = undefined,",
            "\t\tstate: stateProp = undefined,",
            "\t\terror = undefined,",
            "\t\tonRetry = undefined,",
            "\t\tcommands = [],",
            "\t\tbackHref = undefined,",
            "\t\ttrail = undefined,",
            "\t\tentryFormats = defaultEntryFormats,",
            "\t\trecord = null,",
            "\t\ttitleFact = undefined,",
            "\t\tstatusFact = undefined,",
            "\t\trefusal = undefined,",
            "\t\tnarrowView = $bindable('list'),",
            "\t\tdetailHref = undefined,",
            "\t\tcontrollers = undefined,",
            "\t\tnotice = undefined,",
            "\t\theaderActions = undefined,",
            "\t\ttabs = undefined,",
            "\t\tdialogs = undefined,",
            "\t\tstatus = undefined,",
            "\t\tsummary = undefined,",
            "\t\tfacts = undefined,",
            "\t\tmain = undefined,",
            "\t\taside = undefined,",
            "\t\tactivity = undefined,",
            "\t\tmaster = undefined,",
            "\t\tclass: className = ''",
            "\t}: {",
            "\t\tcontract: DetailContract;",
            "\t\tlabels: DetailPageLabels;",
            "\t\tscreen?: ScreenShellContext | undefined;",
            "\t\tstate?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tcommands?: readonly TemplateCommand[] | undefined;",
            "\t\tbackHref?: string | undefined;",
            "\t\ttrail?: readonly TrailCrumb[] | undefined;",
            "\t\tentryFormats?: DetailEntryFormats | undefined;",
            "\t\trecord?: DetailRecord | Record<string, unknown> | object | null | undefined;",
            "\t\ttitleFact?: string | undefined;",
            "\t\tstatusFact?: string | undefined;",
            "\t\trefusal?: FormRefusal | undefined;",
            "\t\tnarrowView?: 'list' | 'detail' | undefined;",
            "\t\tdetailHref?: string | undefined;",
            "\t\tcontrollers?: Record<string, ScreenShellController> | undefined;",
            "\t\tnotice?: Snippet | undefined;",
            "\t\theaderActions?: Snippet | undefined;",
            "\t\ttabs?: Snippet | undefined;",
            "\t\tdialogs?: Snippet | undefined;",
            "\t\tstatus?: Snippet<[DetailRecord | null]> | undefined;",
            "\t\tsummary?: Snippet<[DetailRecord | null]> | undefined;",
            "\t\tfacts?: Snippet<[DetailRecord | null]> | undefined;",
            "\t\tmain?: Snippet<[DetailRecord | null]> | undefined;",
            "\t\taside?: Snippet<[DetailRecord | null]> | undefined;",
            "\t\tactivity?: Snippet | undefined;",
            "\t\tmaster?: Snippet | undefined;",
            "\t\tclass?: string | undefined;",
            "\t} = $props();",
            "",
        };

        AppendSharedProblemAndSweepHelpers(lines);

        lines.AddRange([
            "\tconst detailRecord = $derived((record ?? null) as DetailRecord | null);",
            "\tconst controllerRefusal = $derived.by((): FormRefusal | undefined => {",
            "\t\tif (controllers === undefined) return undefined;",
            "\t\tfor (const ctrl of Object.values(controllers)) {",
            "\t\t\tif (ctrl.refusal !== undefined) return ctrl.refusal;",
            "\t\t\tif (ctrl.refusalCopy) return { text: ctrl.refusalCopy };",
            "\t\t}",
            "\t\treturn undefined;",
            "\t});",
            "\tconst resolvedRefusal = $derived(refusal ?? controllerRefusal);",
            "\tconst resolvedLabels = $derived<DetailPageLabels>({",
            "\t\t...labels,",
            "\t\ttitleFact: titleFact ?? labels.titleFact,",
            "\t\tstatusFact: statusFact ?? labels.statusFact,",
            "\t\tstates: {",
            "\t\t\t...labels.states,",
            "\t\t\t...(problem !== null",
            "\t\t\t\t? { error: { title: labels.states.error?.title ?? problem.title, description: problem.detail ?? labels.states.error?.description } }",
            "\t\t\t\t: {}),",
            "\t\t\t...(resolvedRefusal !== undefined",
            "\t\t\t\t? { refused: { title: labels.states.refused?.title ?? resolvedRefusal.text, description: resolvedRefusal.text } }",
            "\t\t\t\t: {})",
            "\t\t}",
            "\t});",
            "</script>",
            "",
            "{#snippet documentBodySlot()}",
            "\t{#if main !== undefined}",
            "\t\t{@render main(detailRecord)}",
            "\t{/if}",
            "{/snippet}",
            "",
            "<div",
            "\tdata-shell=\"DetailScreenShell\"",
            "\tdata-state={effectiveState}",
            "\tclass={cn('@container flex w-full min-w-0 flex-col gap-4', className)}",
            ">",
        ]);

        AppendSharedShellChrome(lines, includeBackButton: false);

        lines.AddRange([
            "\t{#if effectiveState !== 'forbidden'}",
            "\t\t{#if status !== undefined}",
            "\t\t\t<div data-region=\"status\">{@render status(detailRecord)}</div>",
            "\t\t{/if}",
            "\t\t{#if summary !== undefined}",
            "\t\t\t<div data-region=\"summary\">{@render summary(detailRecord)}</div>",
            "\t\t{/if}",
            "\t\t{#if resolvedRefusal !== undefined && effectiveState !== 'refused'}",
            "\t\t\t<Alert.Root variant=\"destructive\" data-region=\"refusal\">",
            "\t\t\t\t<Alert.Description>{resolvedRefusal.text}</Alert.Description>",
            "\t\t\t</Alert.Root>",
            "\t\t{/if}",
            "\t{/if}",
            "\t<div class={cn('grid min-w-0 gap-6', aside !== undefined && '@2xl:grid-cols-[minmax(0,1fr)_20rem]')}>",
            "\t\t<div class=\"min-w-0\">",
            "\t\t\t<DetailPage",
            "\t\t\t\t{contract}",
            "\t\t\t\t{entryFormats}",
            "\t\t\t\tlabels={resolvedLabels}",
            "\t\t\t\trecord={detailRecord}",
            "\t\t\t\tstate={effectiveState}",
            "\t\t\t\t{commands}",
            "\t\t\t\t{backHref}",
            "\t\t\t\tonRetry={effectiveOnRetry}",
            "\t\t\t\t{detailHref}",
            "\t\t\t\t{master}",
            "\t\t\t\tbind:narrowView",
            "\t\t\t\tdocumentBody={main !== undefined ? documentBodySlot : undefined}",
            "\t\t\t\t{activity}",
            "\t\t\t/>",
            "\t\t\t{#if facts !== undefined && effectiveState !== 'forbidden'}",
            "\t\t\t\t<div data-region=\"facts-slot\" class=\"min-w-0\">{@render facts(detailRecord)}</div>",
            "\t\t\t{/if}",
            "\t\t</div>",
            "\t\t{#if aside !== undefined && effectiveState !== 'forbidden'}",
            "\t\t\t<aside data-region=\"aside\" class=\"min-w-0\">{@render aside(detailRecord)}</aside>",
            "\t\t{/if}",
            "\t</div>",
            "\t{#if dialogs !== undefined}",
            "\t\t<div data-region=\"dialogs\">{@render dialogs()}</div>",
            "\t{/if}",
            "</div>",
        ]);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders <c>FormScreenShell.generated.svelte</c> wrapping <c>FormPage</c> with all shared and form-specific props and snippets.</summary>
    /// <param name="moneyPattern">The entry point money pattern.</param>
    /// <param name="momentPattern">The entry point moment pattern.</param>
    /// <param name="imports">The resolved module import specifiers.</param>
    /// <returns>The Svelte 5 file text.</returns>
    private static string RenderFormShell(string moneyPattern, string momentPattern, ShellImports imports)
    {
        var formImportLine = imports.FormPageNamed
            ? $"\timport {{ FormPage, type FormContract, type FormPageLabels }} from '{SyncNaming.EscapeLiteral(imports.FormPage)}';"
            : $"\timport FormPage, {{ type FormContract, type FormPageLabels }} from '{SyncNaming.EscapeLiteral(imports.FormPage)}';";
        var lines = new List<string>
        {
            $"<!-- {SyncNaming.HeaderText} -->",
            $"<!-- @implements {ShellTraceId} -->",
            "<script lang=\"ts\" module>",
            $"\timport type {{ FormRefusal, FormValues, TemplateState }} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            "",
            "\texport interface TrailCrumb {",
            "\t\tlabel: string;",
            "\t\thref?: string | undefined;",
            "\t}",
            "",
            "\texport interface ScreenShellContext {",
            "\t\tcanRender?: boolean | undefined;",
            "\t\tpageState?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tpermissions?: readonly string[] | undefined;",
            "\t}",
            "",
            "\texport interface FormShellController {",
            "\t\tform?: unknown;",
            "\t\tvalues?: FormValues | undefined;",
            "\t\tfieldErrors?: Record<string, string> | undefined;",
            "\t\terrors?: Record<string, string> | undefined;",
            "\t\trefusal?: FormRefusal | undefined;",
            "\t\trefusalCode?: string | null | undefined;",
            "\t\trefusalCopy?: string | null | undefined;",
            "\t\tproblem?: unknown;",
            "\t\tisSubmitting?: boolean | undefined;",
            "\t\tsubmit?: ((event?: Event) => void | Promise<void>) | ((values: FormValues) => void | Promise<void>) | undefined;",
            "\t\tleadsToHref?: (() => string | undefined) | undefined;",
            "\t}",
            "</script>",
            "",
            "<script lang=\"ts\">",
            $"\timport * as Alert from '{SyncNaming.EscapeLiteral(imports.Alert)}';",
            $"\timport {{ Button }} from '{SyncNaming.EscapeLiteral(imports.Button)}';",
            $"\timport type {{ ComboboxOption }} from '{SyncNaming.EscapeLiteral(imports.Combobox)}';",
            $"\timport type {{ FormEntryFormats, FormFieldUpload }} from '{SyncNaming.EscapeLiteral(imports.FormFields)}';",
            formImportLine,
            "\timport {",
            "\t\treadForcedState,",
            "\t\ttemplateStates,",
            "\t\ttype TemplateCommand",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            $"\timport {{ cn }} from '{SyncNaming.EscapeLiteral(imports.CnUtils)}';",
            "\timport { onMount, type Snippet } from 'svelte';",
            "",
            "\tconst defaultEntryFormats: FormEntryFormats = {",
            $"\t\tmoney: '{SyncNaming.EscapeLiteral(moneyPattern)}',",
            $"\t\tmoment: '{SyncNaming.EscapeLiteral(momentPattern)}'",
            "\t};",
            "",
            "\tlet {",
            "\t\tcontract,",
            "\t\tlabels,",
            "\t\tscreen = undefined,",
            "\t\tstate: stateProp = undefined,",
            "\t\terror = undefined,",
            "\t\tonRetry = undefined,",
            "\t\tcommands = [],",
            "\t\tbackHref = undefined,",
            "\t\ttrail = undefined,",
            "\t\tentryFormats = defaultEntryFormats,",
            "\t\tcontroller = undefined,",
            "\t\tcontrollers = undefined,",
            "\t\tvalues = $bindable({}),",
            "\t\terrors = undefined,",
            "\t\trefusal = undefined,",
            "\t\toptions = {},",
            "\t\tuploads = {},",
            "\t\tcancelTo = undefined,",
            "\t\tonCancel = undefined,",
            "\t\tonSubmit = undefined,",
            "\t\twidth = 'default',",
            "\t\tnotice = undefined,",
            "\t\theaderActions = undefined,",
            "\t\ttabs = undefined,",
            "\t\tdialogs = undefined,",
            "\t\tfields = undefined,",
            "\t\tbeforeFields = undefined,",
            "\t\tafterFields = undefined,",
            "\t\treview = undefined,",
            "\t\tproblem: problemSlot = undefined,",
            "\t\tactions = undefined,",
            "\t\tclass: className = ''",
            "\t}: {",
            "\t\tcontract: FormContract;",
            "\t\tlabels: FormPageLabels;",
            "\t\tscreen?: ScreenShellContext | undefined;",
            "\t\tstate?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tcommands?: readonly TemplateCommand[] | undefined;",
            "\t\tbackHref?: string | undefined;",
            "\t\ttrail?: readonly TrailCrumb[] | undefined;",
            "\t\tentryFormats?: FormEntryFormats | undefined;",
            "\t\tcontroller?: FormShellController | undefined;",
            "\t\tcontrollers?: Record<string, FormShellController> | undefined;",
            "\t\tvalues?: FormValues;",
            "\t\terrors?: Record<string, string> | undefined;",
            "\t\trefusal?: FormRefusal | undefined;",
            "\t\toptions?: Record<string, readonly ComboboxOption[]> | undefined;",
            "\t\tuploads?: Record<string, FormFieldUpload> | undefined;",
            "\t\tcancelTo?: string | undefined;",
            "\t\tonCancel?: (() => void) | undefined;",
            "\t\tonSubmit?: ((values: FormValues) => void | Promise<void>) | undefined;",
            "\t\twidth?: 'narrow' | 'default' | 'wide' | string | undefined;",
            "\t\tnotice?: Snippet | undefined;",
            "\t\theaderActions?: Snippet | undefined;",
            "\t\ttabs?: Snippet | undefined;",
            "\t\tdialogs?: Snippet | undefined;",
            "\t\tfields?: Snippet | undefined;",
            "\t\tbeforeFields?: Snippet | undefined;",
            "\t\tafterFields?: Snippet | undefined;",
            "\t\treview?: Snippet | undefined;",
            "\t\tproblem?: Snippet<[unknown]> | undefined;",
            "\t\tactions?: Snippet | undefined;",
            "\t\tclass?: string | undefined;",
            "\t} = $props();",
            "",
            "\tlet innerPage = $state<FormPage | undefined>(undefined);",
            "\texport function guard(proceed: () => void): void {",
            "\t\tinnerPage?.guard(proceed);",
            "\t}",
            "\texport function markSaved(): void {",
            "\t\tinnerPage?.markSaved();",
            "\t}",
            "\tconst drawableStates = templateStates.filter((token) => token !== 'signedOut' && token !== 'noBusiness');",
            "\tlet forced = $state<TemplateState | null>(null);",
            "\tonMount(() => {",
            "\t\tforced = readForcedState(drawableStates);",
            "\t});",
            "\tconst activeController = $derived<FormShellController | undefined>(",
            "\t\tcontroller ?? (controllers === undefined ? undefined : Object.values(controllers)[0])",
            "\t);",
            "\tconst resolvedErrors = $derived(errors ?? activeController?.fieldErrors ?? activeController?.errors ?? {});",
            "\tconst resolvedRefusal = $derived<FormRefusal | undefined>(",
            "\t\trefusal ?? activeController?.refusal ?? (activeController?.refusalCopy ? { text: activeController.refusalCopy } : undefined)",
            "\t);",
            "\tconst effectiveError = $derived(error ?? activeController?.problem ?? screen?.error);",
            "\tconst effectiveOnRetry = $derived(onRetry ?? screen?.onRetry);",
            "\tconst effectiveState = $derived<TemplateState>(",
            "\t\tforced ?? (screen?.canRender === false",
            "\t\t\t? 'forbidden'",
            "\t\t\t: stateProp ?? (activeController?.isSubmitting ? 'submitting' : screen?.pageState ?? (resolvedRefusal !== undefined ? 'refused' : 'ready')))",
            "\t);",
            "\tconst problem = $derived(parseProblem(effectiveError));",
            "\tconst widthClass = $derived(",
            "\t\twidth === 'narrow' ? 'max-w-lg' : width === 'wide' ? 'max-w-4xl' : width === 'default' ? 'max-w-2xl' : width",
            "\t);",
            "\tconst resolvedCommands = $derived<readonly TemplateCommand[]>([",
            "\t\t...commands,",
            "\t\t...(cancelTo !== undefined || onCancel !== undefined",
            "\t\t\t? [{ id: 'cancel', label: 'Cancel', href: cancelTo, onclick: onCancel }]",
            "\t\t\t: [])",
            "\t]);",
            "\tfunction isControllerSubmit(",
            "\t\t_fn: NonNullable<FormShellController['submit']>,",
            "\t\thasForm: boolean",
            "\t): _fn is (event?: Event) => void | Promise<void> {",
            "\t\treturn hasForm;",
            "\t}",
            "\tasync function handleSubmit(submitted: FormValues): Promise<void> {",
            "\t\tif (onSubmit !== undefined) {",
            "\t\t\tawait onSubmit(submitted);",
            "\t\t\treturn;",
            "\t\t}",
            "\t\tconst submitFn = activeController?.submit;",
            "\t\tif (submitFn === undefined) return;",
            "\t\tif (isControllerSubmit(submitFn, activeController?.form !== undefined)) {",
            "\t\t\tawait submitFn();",
            "\t\t\treturn;",
            "\t\t}",
            "\t\tawait submitFn(submitted);",
            "\t}",
        };

        AppendParseProblemFunction(lines);

        lines.AddRange([
            "</script>",
            "",
            "<div",
            "\tdata-shell=\"FormScreenShell\"",
            "\tdata-state={effectiveState}",
            "\tclass={cn('@container flex w-full min-w-0 flex-col gap-4', widthClass, className)}",
            ">",
        ]);

        AppendTrailAndHeaderActions(lines, includeBackButton: false);

        lines.AddRange([
            "\t{#if notice !== undefined}",
            "\t\t<div data-region=\"notice\">{@render notice()}</div>",
            "\t{/if}",
            "\t{#if tabs !== undefined}",
            "\t\t<div data-region=\"tabs\">{@render tabs()}</div>",
            "\t{/if}",
            "\t{#if effectiveError !== null && effectiveError !== undefined || resolvedRefusal !== undefined || effectiveState === 'error' || effectiveState === 'refused'}",
            "\t\t{#if problemSlot !== undefined}",
            "\t\t\t<div data-region=\"problem\">{@render problemSlot(effectiveError ?? resolvedRefusal)}</div>",
            "\t\t{:else if problem !== null}",
            "\t\t\t<Alert.Root variant=\"destructive\" data-region=\"problem\" data-slot=\"problem-alert\">",
            "\t\t\t\t<Alert.Title>{problem.title}</Alert.Title>",
            "\t\t\t\t{#if problem.detail}",
            "\t\t\t\t\t<Alert.Description>{problem.detail}</Alert.Description>",
            "\t\t\t\t{/if}",
            "\t\t\t\t{#if effectiveOnRetry !== undefined}",
            "\t\t\t\t\t<div class=\"mt-2\">",
            "\t\t\t\t\t\t<Button variant=\"outline\" size=\"sm\" onclick={effectiveOnRetry}>Try again</Button>",
            "\t\t\t\t\t</div>",
            "\t\t\t\t{/if}",
            "\t\t\t</Alert.Root>",
            "\t\t{/if}",
            "\t{/if}",
            "\t{#if beforeFields !== undefined && effectiveState !== 'forbidden'}",
            "\t\t<div data-region=\"before-fields\">{@render beforeFields()}</div>",
            "\t{/if}",
            "\t<FormPage",
            "\t\tbind:this={innerPage}",
            "\t\t{contract}",
            "\t\t{entryFormats}",
            "\t\t{labels}",
            "\t\tbind:values",
            "\t\terrors={resolvedErrors}",
            "\t\trefusal={resolvedRefusal}",
            "\t\tstate={effectiveState}",
            "\t\tcommands={resolvedCommands}",
            "\t\t{options}",
            "\t\t{uploads}",
            "\t\t{review}",
            "\t\tonSubmit={handleSubmit}",
            "\t\t{backHref}",
            "\t/>",
            "\t{#if fields !== undefined && effectiveState !== 'forbidden'}",
            "\t\t<div data-region=\"fields\">{@render fields()}</div>",
            "\t{/if}",
            "\t{#if afterFields !== undefined && effectiveState !== 'forbidden'}",
            "\t\t<div data-region=\"after-fields\">{@render afterFields()}</div>",
            "\t{/if}",
            "\t{#if actions !== undefined && effectiveState !== 'forbidden'}",
            "\t\t<div data-region=\"actions\">{@render actions()}</div>",
            "\t{/if}",
            "\t{#if dialogs !== undefined}",
            "\t\t<div data-region=\"dialogs\">{@render dialogs()}</div>",
            "\t{/if}",
            "</div>",
        ]);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders <c>SettingsScreenShell.generated.svelte</c> wrapping <c>SettingsPage</c> with all shared and settings-specific props and snippets.</summary>
    /// <param name="moneyPattern">The entry point money pattern.</param>
    /// <param name="momentPattern">The entry point moment pattern.</param>
    /// <param name="imports">The resolved module import specifiers.</param>
    /// <returns>The Svelte 5 file text.</returns>
    private static string RenderSettingsShell(string moneyPattern, string momentPattern, ShellImports imports)
    {
        var settingsImportOpen = imports.SettingsPageNamed
            ? "\timport {\n\t\tSettingsPage,"
            : "\timport SettingsPage, {";
        var lines = new List<string>
        {
            $"<!-- {SyncNaming.HeaderText} -->",
            $"<!-- @implements {ShellTraceId} -->",
            "<script lang=\"ts\" module>",
            $"\timport type {{ FormValues, TemplateState }} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            "",
            "\texport interface TrailCrumb {",
            "\t\tlabel: string;",
            "\t\thref?: string | undefined;",
            "\t}",
            "",
            "\texport interface ScreenShellContext {",
            "\t\tcanRender?: boolean | undefined;",
            "\t\tpageState?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tpermissions?: readonly string[] | undefined;",
            "\t}",
            "",
            "\texport interface SettingsSectionController {",
            "\t\tform?: unknown;",
            "\t\tvalues?: FormValues | undefined;",
            "\t\tfieldErrors?: Record<string, string> | undefined;",
            "\t\terrors?: Record<string, string> | undefined;",
            "\t\trefusal?: { field?: string; text: string } | undefined;",
            "\t\trefusalCode?: string | null | undefined;",
            "\t\trefusalCopy?: string | null | undefined;",
            "\t\tproblem?: unknown;",
            "\t\tisSubmitting?: boolean | undefined;",
            "\t\tsubmit?: ((event?: Event) => void | Promise<void>) | ((values: FormValues) => void | Promise<void>) | undefined;",
            "\t}",
            "</script>",
            "",
            "<script lang=\"ts\">",
            $"\timport * as Alert from '{SyncNaming.EscapeLiteral(imports.Alert)}';",
            $"\timport {{ Button }} from '{SyncNaming.EscapeLiteral(imports.Button)}';",
            $"\timport type {{ FormEntryFormats }} from '{SyncNaming.EscapeLiteral(imports.FormFields)}';",
            settingsImportOpen,
            "\t\ttype SectionBodyContext,",
            "\t\ttype SettingsContract,",
            "\t\ttype SettingsPageLabels,",
            "\t\ttype SettingsRefusal,",
            "\t\ttype SettingsSection",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.SettingsPage)}';",
            "\timport {",
            "\t\treadForcedState,",
            "\t\ttemplateStates,",
            "\t\ttype FormValue,",
            "\t\ttype TemplateCommand",
            $"\t}} from '{SyncNaming.EscapeLiteral(imports.TemplateHelpers)}';",
            $"\timport {{ cn }} from '{SyncNaming.EscapeLiteral(imports.CnUtils)}';",
            "\timport { onMount, type Snippet } from 'svelte';",
            "",
            "\tconst defaultEntryFormats: FormEntryFormats = {",
            $"\t\tmoney: '{SyncNaming.EscapeLiteral(moneyPattern)}',",
            $"\t\tmoment: '{SyncNaming.EscapeLiteral(momentPattern)}'",
            "\t};",
            "",
            "\tlet {",
            "\t\tcontract,",
            "\t\tlabels,",
            "\t\tscreen = undefined,",
            "\t\tstate: stateProp = undefined,",
            "\t\terror = undefined,",
            "\t\tonRetry = undefined,",
            "\t\tcommands = [],",
            "\t\tbackHref = undefined,",
            "\t\ttrail = undefined,",
            "\t\tentryFormats = defaultEntryFormats,",
            "\t\tsections = undefined,",
            "\t\tcontrollers = undefined,",
            "\t\tvalues = $bindable({}),",
            "\t\terrors = {},",
            "\t\trefusals = {},",
            "\t\tlayout = 'rail',",
            "\t\tonSave = undefined,",
            "\t\tonChange = undefined,",
            "\t\tonDiscard = undefined,",
            "\t\tnotice = undefined,",
            "\t\theaderActions = undefined,",
            "\t\ttabs = undefined,",
            "\t\tdialogs = undefined,",
            "\t\tsectionBody = undefined,",
            "\t\tsectionActions = undefined,",
            "\t\tdirectoryGroups = undefined,",
            "\t\tclass: className = ''",
            "\t}: {",
            "\t\tcontract: SettingsContract;",
            "\t\tlabels: SettingsPageLabels;",
            "\t\tscreen?: ScreenShellContext | undefined;",
            "\t\tstate?: TemplateState | undefined;",
            "\t\terror?: unknown;",
            "\t\tonRetry?: (() => void) | undefined;",
            "\t\tcommands?: readonly TemplateCommand[] | undefined;",
            "\t\tbackHref?: string | undefined;",
            "\t\ttrail?: readonly TrailCrumb[] | undefined;",
            "\t\tentryFormats?: FormEntryFormats | undefined;",
            "\t\tsections?: readonly SettingsSection[] | undefined;",
            "\t\tcontrollers?: Record<string, SettingsSectionController> | undefined;",
            "\t\tvalues?: Record<string, FormValues>;",
            "\t\terrors?: Record<string, Record<string, string>> | undefined;",
            "\t\trefusals?: Record<string, SettingsRefusal> | undefined;",
            "\t\tlayout?: 'rail' | 'directory' | undefined;",
            "\t\tonSave?: ((sectionId: string, values: FormValues) => void | Promise<void>) | undefined;",
            "\t\tonChange?: ((sectionId: string, name: string, value: FormValue) => void | Promise<void>) | undefined;",
            "\t\tonDiscard?: ((sectionId: string) => void) | undefined;",
            "\t\tnotice?: Snippet | undefined;",
            "\t\theaderActions?: Snippet | undefined;",
            "\t\ttabs?: Snippet | undefined;",
            "\t\tdialogs?: Snippet | undefined;",
            "\t\tsectionBody?: Snippet<[SectionBodyContext]> | undefined;",
            "\t\tsectionActions?: Snippet<[SectionBodyContext]> | undefined;",
            "\t\tdirectoryGroups?: Snippet | undefined;",
            "\t\tclass?: string | undefined;",
            "\t} = $props();",
            "",
        };

        AppendSharedProblemAndSweepHelpers(lines);

        lines.AddRange([
            "\tlet innerPage = $state<SettingsPage | undefined>(undefined);",
            "\tconst resolvedContract = $derived<SettingsContract>(",
            "\t\tsections !== undefined ? { ...contract, settings: { ...contract.settings, sections } } : contract",
            "\t);",
            "\texport function guard(proceed: () => void): void {",
            "\t\tinnerPage?.guard(proceed);",
            "\t}",
            "\texport function markSaved(sectionId?: string): void {",
            "\t\tif (sectionId !== undefined) {",
            "\t\t\tinnerPage?.markSaved(sectionId);",
            "\t\t\treturn;",
            "\t\t}",
            "\t\tfor (const section of resolvedContract.settings.sections) {",
            "\t\t\tinnerPage?.markSaved(section.command);",
            "\t\t}",
            "\t}",
            "\tconst resolvedErrors = $derived.by(() => {",
            "\t\tif (controllers === undefined) return errors ?? {};",
            "\t\tconst merged: Record<string, Record<string, string>> = {};",
            "\t\tfor (const [sectionId, ctrl] of Object.entries(controllers)) {",
            "\t\t\tconst ctrlErrors = ctrl.fieldErrors ?? ctrl.errors;",
            "\t\t\tif (ctrlErrors !== undefined && Object.keys(ctrlErrors).length > 0) {",
            "\t\t\t\tmerged[sectionId] = ctrlErrors;",
            "\t\t\t}",
            "\t\t}",
            "\t\tfor (const [sectionId, sectionErrors] of Object.entries(errors ?? {})) {",
            "\t\t\tmerged[sectionId] = { ...(merged[sectionId] ?? {}), ...sectionErrors };",
            "\t\t}",
            "\t\treturn merged;",
            "\t});",
            "\tconst resolvedRefusals = $derived.by(() => {",
            "\t\tif (controllers === undefined) return refusals ?? {};",
            "\t\tconst merged: Record<string, SettingsRefusal> = {};",
            "\t\tfor (const [sectionId, ctrl] of Object.entries(controllers)) {",
            "\t\t\tconst ctrlRefusal = ctrl.refusal ?? (ctrl.refusalCopy ? { text: ctrl.refusalCopy } : undefined);",
            "\t\t\tif (ctrlRefusal !== undefined) {",
            "\t\t\t\tmerged[sectionId] = ctrlRefusal;",
            "\t\t\t}",
            "\t\t}",
            "\t\tfor (const [sectionId, sectionRefusal] of Object.entries(refusals ?? {})) {",
            "\t\t\tmerged[sectionId] = sectionRefusal;",
            "\t\t}",
            "\t\treturn merged;",
            "\t});",
            "\tfunction isControllerSubmit(",
            "\t\t_fn: NonNullable<SettingsSectionController['submit']>,",
            "\t\thasForm: boolean",
            "\t): _fn is (event?: Event) => void | Promise<void> {",
            "\t\treturn hasForm;",
            "\t}",
            "\tasync function handleSave(sectionId: string, draft: FormValues): Promise<void> {",
            "\t\tif (onSave !== undefined) {",
            "\t\t\tawait onSave(sectionId, draft);",
            "\t\t\treturn;",
            "\t\t}",
            "\t\tconst ctrl = controllers?.[sectionId];",
            "\t\tconst submitFn = ctrl?.submit;",
            "\t\tif (submitFn === undefined) return;",
            "\t\tif (isControllerSubmit(submitFn, ctrl?.form !== undefined)) {",
            "\t\t\tawait submitFn();",
            "\t\t\treturn;",
            "\t\t}",
            "\t\tawait submitFn(draft);",
            "\t}",
            "\tasync function handleChange(sectionId: string, name: string, value: FormValue): Promise<void> {",
            "\t\tif (onChange !== undefined) {",
            "\t\t\tawait onChange(sectionId, name, value);",
            "\t\t}",
            "\t}",
            "</script>",
            "",
            "{#snippet composedSectionBody(ctx: SectionBodyContext)}",
            "\t{#if sectionBody !== undefined}",
            "\t\t{@render sectionBody(ctx)}",
            "\t{/if}",
            "\t{#if sectionActions !== undefined}",
            "\t\t<div data-region=\"section-actions\" class=\"flex flex-wrap items-center gap-2\">{@render sectionActions(ctx)}</div>",
            "\t{/if}",
            "{/snippet}",
            "",
            "<div",
            "\tdata-shell=\"SettingsScreenShell\"",
            "\tdata-state={effectiveState}",
            "\tdata-layout={layout}",
            "\tclass={cn('@container flex w-full min-w-0 flex-col gap-4', className)}",
            ">",
        ]);

        AppendSharedShellChrome(lines, includeBackButton: false, showProblemOnErrorState: true);

        lines.AddRange([
            "\t{#if layout === 'directory' && directoryGroups !== undefined && effectiveState !== 'forbidden'}",
            "\t\t<div data-region=\"directory-groups\">{@render directoryGroups()}</div>",
            "\t{/if}",
            "\t<SettingsPage",
            "\t\tbind:this={innerPage}",
            "\t\tcontract={resolvedContract}",
            "\t\t{entryFormats}",
            "\t\t{labels}",
            "\t\tbind:values",
            "\t\terrors={resolvedErrors}",
            "\t\trefusals={resolvedRefusals}",
            "\t\tstate={effectiveState}",
            "\t\t{commands}",
            "\t\t{backHref}",
            "\t\tonSave={handleSave}",
            "\t\tonChange={handleChange}",
            "\t\t{onDiscard}",
            "\t\tsectionBody={sectionBody !== undefined || sectionActions !== undefined ? composedSectionBody : undefined}",
            "\t/>",
            "\t{#if dialogs !== undefined}",
            "\t\t<div data-region=\"dialogs\">{@render dialogs()}</div>",
            "\t{/if}",
            "</div>",
        ]);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Appends the shared display-state sweep, permission gate, and problem extraction runes shared across shells.</summary>
    /// <param name="lines">The target line list.</param>
    private static void AppendSharedProblemAndSweepHelpers(List<string> lines)
    {
        lines.AddRange([
            "\tconst drawableStates = templateStates.filter((token) => token !== 'signedOut' && token !== 'noBusiness');",
            "\tlet forced = $state<TemplateState | null>(null);",
            "\tonMount(() => {",
            "\t\tforced = readForcedState(drawableStates);",
            "\t});",
            "\tconst effectiveState = $derived<TemplateState>(",
            "\t\tforced ?? (screen?.canRender === false ? 'forbidden' : stateProp ?? screen?.pageState ?? 'ready')",
            "\t);",
            "\tconst effectiveError = $derived(error ?? screen?.error);",
            "\tconst effectiveOnRetry = $derived(onRetry ?? screen?.onRetry);",
            "\tconst problem = $derived(parseProblem(effectiveError));",
        ]);

        AppendParseProblemFunction(lines);
    }

    /// <summary>Appends the typed problem parser helper without any escape-hatch casts.</summary>
    /// <param name="lines">The target line list.</param>
    private static void AppendParseProblemFunction(List<string> lines)
    {
        lines.AddRange([
            "\tfunction parseProblem(value: unknown): { title: string; detail?: string | undefined; traceId?: string | undefined } | null {",
            "\t\tif (value === null || value === undefined) return null;",
            "\t\tif (typeof value === 'string') return { title: 'Something went wrong', detail: value };",
            "\t\tif (value instanceof Error) return { title: value.name || 'Something went wrong', detail: value.message };",
            "\t\tif (typeof value === 'object') {",
            "\t\t\tconst record = value as Record<string, unknown>;",
            "\t\t\tconst title = typeof record.title === 'string' && record.title.length > 0 ? record.title : typeof record.code === 'string' && record.code.length > 0 ? record.code : 'Something went wrong';",
            "\t\t\tconst detail = typeof record.detail === 'string' ? record.detail : typeof record.message === 'string' ? record.message : undefined;",
            "\t\t\tconst traceId = typeof record.traceId === 'string' ? record.traceId : undefined;",
            "\t\t\treturn { title, detail, traceId };",
            "\t\t}",
            "\t\treturn { title: 'Something went wrong' };",
            "\t}",
        ]);
    }

    /// <summary>Appends the breadcrumb trail, header actions, notice, tabs, and inline problem alert shared across shells.</summary>
    /// <param name="lines">The target line list.</param>
    /// <param name="includeBackButton">Whether to render a standalone back link when the wrapped floorplan lacks <c>backHref</c>.</param>
    /// <param name="showProblemOnErrorState">Whether to render the inline problem alert even when <c>effectiveState</c> is <c>error</c> (for floorplans without built-in retry).</param>
    private static void AppendSharedShellChrome(
        List<string> lines,
        bool includeBackButton,
        bool showProblemOnErrorState = false)
    {
        AppendTrailAndHeaderActions(lines, includeBackButton);

        var problemCondition = showProblemOnErrorState
            ? "problem !== null"
            : "problem !== null && effectiveState !== 'error'";

        lines.AddRange([
            "\t{#if notice !== undefined}",
            "\t\t<div data-region=\"notice\">{@render notice()}</div>",
            "\t{/if}",
            "\t{#if tabs !== undefined}",
            "\t\t<div data-region=\"tabs\">{@render tabs()}</div>",
            "\t{/if}",
            $"\t{{#if {problemCondition}}}",
            "\t\t<Alert.Root variant=\"destructive\" data-region=\"problem\" data-slot=\"problem-alert\">",
            "\t\t\t<Alert.Title>{problem.title}</Alert.Title>",
            "\t\t\t{#if problem.detail}",
            "\t\t\t\t<Alert.Description>",
            "\t\t\t\t\t{problem.detail}",
            "\t\t\t\t\t{#if problem.traceId}",
            "\t\t\t\t\t\t<span class=\"mt-1 block font-mono text-xs\">Trace ID: {problem.traceId}</span>",
            "\t\t\t\t\t{/if}",
            "\t\t\t\t</Alert.Description>",
            "\t\t\t{/if}",
            "\t\t\t{#if effectiveOnRetry !== undefined}",
            "\t\t\t\t<div class=\"mt-2\">",
            "\t\t\t\t\t<Button variant=\"outline\" size=\"sm\" onclick={effectiveOnRetry}>Try again</Button>",
            "\t\t\t\t</div>",
            "\t\t\t{/if}",
            "\t\t</Alert.Root>",
            "\t{/if}",
        ]);
    }

    /// <summary>Appends the breadcrumb trail and header actions regions.</summary>
    /// <param name="lines">The target line list.</param>
    /// <param name="includeBackButton">Whether to render a standalone back link when <c>backHref</c> is provided.</param>
    private static void AppendTrailAndHeaderActions(List<string> lines, bool includeBackButton)
    {
        if (includeBackButton)
        {
            lines.AddRange([
                "\t{#if (trail !== undefined && trail.length > 0) || backHref !== undefined || headerActions !== undefined}",
                "\t\t<div class=\"flex flex-wrap items-center justify-between gap-2\">",
                "\t\t\t<div class=\"flex flex-wrap items-center gap-2\">",
                "\t\t\t\t{#if backHref !== undefined}",
                "\t\t\t\t\t<Button variant=\"ghost\" size=\"sm\" href={backHref}>Back</Button>",
                "\t\t\t\t{/if}",
                "\t\t\t\t{#if trail !== undefined && trail.length > 0}",
                "\t\t\t\t\t<nav aria-label=\"Breadcrumb\" data-region=\"trail\" class=\"flex flex-wrap items-center gap-1.5 text-sm text-muted-foreground\">",
                "\t\t\t\t\t\t{#each trail as crumb, index (crumb.label + ':' + index)}",
                "\t\t\t\t\t\t\t{#if index > 0}<span aria-hidden=\"true\">/</span>{/if}",
                "\t\t\t\t\t\t\t{#if crumb.href !== undefined}",
                "\t\t\t\t\t\t\t\t<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->",
                "\t\t\t\t\t\t\t\t<a href={crumb.href} class=\"hover:text-foreground hover:underline\">{crumb.label}</a>",
                "\t\t\t\t\t\t\t{:else}",
                "\t\t\t\t\t\t\t\t<span class=\"font-medium text-foreground\">{crumb.label}</span>",
                "\t\t\t\t\t\t\t{/if}",
                "\t\t\t\t\t\t{/each}",
                "\t\t\t\t\t</nav>",
                "\t\t\t\t{/if}",
                "\t\t\t</div>",
                "\t\t\t{#if headerActions !== undefined && effectiveState !== 'forbidden'}",
                "\t\t\t\t<div data-region=\"header-actions\" class=\"flex flex-wrap items-center gap-2\">{@render headerActions()}</div>",
                "\t\t\t{/if}",
                "\t\t</div>",
                "\t{/if}",
            ]);
            return;
        }

        lines.AddRange([
            "\t{#if (trail !== undefined && trail.length > 0) || headerActions !== undefined}",
            "\t\t<div class=\"flex flex-wrap items-center justify-between gap-2\">",
            "\t\t\t{#if trail !== undefined && trail.length > 0}",
            "\t\t\t\t<nav aria-label=\"Breadcrumb\" data-region=\"trail\" class=\"flex flex-wrap items-center gap-1.5 text-sm text-muted-foreground\">",
            "\t\t\t\t\t{#each trail as crumb, index (crumb.label + ':' + index)}",
            "\t\t\t\t\t\t{#if index > 0}<span aria-hidden=\"true\">/</span>{/if}",
            "\t\t\t\t\t\t{#if crumb.href !== undefined}",
            "\t\t\t\t\t\t\t<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->",
            "\t\t\t\t\t\t\t<a href={crumb.href} class=\"hover:text-foreground hover:underline\">{crumb.label}</a>",
            "\t\t\t\t\t\t{:else}",
            "\t\t\t\t\t\t\t<span class=\"font-medium text-foreground\">{crumb.label}</span>",
            "\t\t\t\t\t\t{/if}",
            "\t\t\t\t\t{/each}",
            "\t\t\t\t</nav>",
            "\t\t\t{:else}",
            "\t\t\t\t<span></span>",
            "\t\t\t{/if}",
            "\t\t\t{#if headerActions !== undefined && effectiveState !== 'forbidden'}",
            "\t\t\t\t<div data-region=\"header-actions\" class=\"flex flex-wrap items-center gap-2\">{@render headerActions()}</div>",
            "\t\t\t{/if}",
            "\t\t</div>",
            "\t{/if}",
        ]);
    }
}

#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer by the wave contract.
/// <summary>Collects generated Svelte 5 screen archetype shells when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated Svelte 5 screen archetype shells (<c>*ScreenShell.generated.svelte</c>) for CRUD screens whose template facts are complete.</summary>
    /// <param name="model">The built project model holding screen and entry-point records.</param>
    /// <param name="target">The validated <c>screen-shells</c> sync target.</param>
    /// <param name="files">The output list to append generated shell files to.</param>
    /// <param name="errors">The error list receiving any eligibility or target-path violations.</param>
    static partial void CollectScreenShells(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ScreenShellsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402

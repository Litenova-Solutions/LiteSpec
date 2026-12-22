using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Scaffold.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders headless Svelte 5 runes form controllers for eligible <c>form</c>,
///     <c>wizard</c>, and <c>settings</c> screens under <c>src/lib/screens/{screen}/</c>:
///     one shared <c>forms/field-problems.generated.ts</c> module, one
///     <c>forms/{command}.form.generated.svelte.ts</c> module per command with its
///     <c>.confirm.generated.svelte.ts</c> and <c>.dialog.generated.svelte.ts</c> companions,
///     and the thin <c>forms.generated.svelte.ts</c> compatibility barrel re-exporting them.
///     Each controller binds <c>@tanstack/svelte-form</c>
///     to the HeyAPI Zod body schema (the closed <c>z{Pascal}Body</c> export pattern), wires
///     <c>createMutation</c> from <c>./commands.generated.ts</c>, maps RFC 7807 field
///     problems, exposes reactive refusal state and <c>leadsToHref()</c>, reads route
///     parameters through a reactive <c>() =&gt; pathParams</c> accessor so a changed route
///     is never frozen at mount, emits typed localized refusal-copy lookups and
///     <c>ConfirmActionController</c> / <c>FormDialogController</c> helpers for modal and
///     dialog mutations, and carries <c>use-case/&lt;id&gt;#form</c> marks for <c>fe-reader</c>
///     attribution.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenFormsRenderer
{
    /// <summary>The closed HeyAPI Zod body export pattern for operation request bodies.</summary>
    private const string ZodBodyExportPattern = "z{Pascal}Body";

    /// <summary>One resolved command controller descriptor emitted into its per-command form module under <c>forms/</c>.</summary>
    /// <param name="CommandId">The use-case record identifier.</param>
    /// <param name="Camel">The unique camelCase base name for the command.</param>
    /// <param name="Pascal">The unique PascalCase base name for the command.</param>
    /// <param name="ZodBodyName">The resolved HeyAPI Zod body schema export identifier.</param>
    /// <param name="Fields">The command's form fields in record order.</param>
    /// <param name="HasZodBody">Whether the expected Zod body schema exists in <c>zod.gen.ts</c> (always true when absent on disk).</param>
    private sealed record FormCommandSpec(
        string CommandId,
        string Camel,
        string Pascal,
        string ZodBodyName,
        IReadOnlyList<ScreenContractsRenderer.ScreenFormField> Fields,
        bool HasZodBody = true)
    {
        /// <summary>Gets a value indicating whether the command accepts at least one non-route-bound HTTP body field and has a Zod body schema when verified against <c>zod.gen.ts</c>.</summary>
        public bool HasBody => HasZodBody && Fields.Any(entry => string.IsNullOrWhiteSpace(entry.FromRoute));
    }

    /// <summary>One resolved <c>leadsTo</c> route target for <c>leadsToHref()</c>.</summary>
    /// <param name="Id">The target screen record identifier.</param>
    /// <param name="Route">The target screen route template.</param>
    /// <param name="Tokens">Parsed route parameter tokens in order of appearance.</param>
    /// <param name="RequiredParams">Distinct required route parameter names in order of appearance.</param>
    private sealed record ResolvedLeadsToTarget(
        string Id,
        string Route,
        IReadOnlyList<ScreenContractsRenderer.RouteParameterToken> Tokens,
        IReadOnlyList<string> RequiredParams);

    /// <summary>
    ///     Collects <c>forms.generated.svelte.ts</c> files for every eligible screen served by a
    ///     matching Svelte frontend, validating that the frontend declares
    ///     <c>@tanstack/svelte-form</c> in its <c>package.json</c> before emitting files.
    /// </summary>
    /// <param name="model">The built project model holding screens, frontends, and OpenAPI metadata.</param>
    /// <param name="target">The validated <c>screen-forms</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list that receives missing-dependency errors.</param>
    public static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        var frontends = MatchingFrontends(model, target);
        var globalNames = GlobalNamesOf(model);

        foreach (var frontend in frontends)
        {
            var contracts = SyncPlan.ScreenContracts(model, frontend, []);
            var eligible = new List<(ScreenContractsRenderer.ScreenContract Contract, IReadOnlyList<ScreenContractsRenderer.ScreenCommand> Commands)>();

            foreach (var contract in contracts)
            {
                if (!IsEligible(contract, out var commands))
                {
                    continue;
                }

                eligible.Add((contract, commands));
            }

            if (eligible.Count == 0)
            {
                continue;
            }

            if (!HasTanStackSvelteForm(frontend.Path, out var packageJsonPath))
            {
                var relManifest = Path.GetRelativePath(model.Config.Root, packageJsonPath).Replace('\\', '/');
                errors.Add(
                    $"Frontend '{frontend.Name}' requires '@tanstack/svelte-form' in '{relManifest}' for sync target 'screen-forms'.");
                continue;
            }

            var generatedDir = frontend.Client is { } client
                ? client.Generated
                : model.Config.ApiClientSrc.Length > 0
                    ? Path.Combine(model.Config.ApiClientSrc, "generated")
                    : null;
            var zodFile = string.IsNullOrWhiteSpace(generatedDir)
                ? ""
                : Path.GetFullPath(Path.Combine(generatedDir, "zod.gen.ts"));
            var zodExports = SvelteHooksRenderer.ReadExportedSymbols(zodFile);

            foreach (var (contract, commands) in eligible)
            {
                var folder = ScreenScaffoldRender.FolderOf(contract.Id);
                var sliceFolder = ResolveScreenFolder(model.Config.Root, target.Path, folder);
                var zodModule = ResolveZodImportPath(model, frontend, sliceFolder);

                foreach (var splitFile in RenderFiles(contract, commands, zodModule, globalNames, zodExports))
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(sliceFolder, splitFile.RelativePath.Replace('/', Path.DirectorySeparatorChar)),
                        splitFile.Content));
                }
            }
        }
    }

    /// <summary>
    ///     Renders the thin <c>forms.generated.svelte.ts</c> compatibility barrel for one
    ///     screen contract and its eligible command list, re-exporting the shared
    ///     field-problems module and every per-command form, confirm, and dialog module.
    /// </summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="commands">The ordered commands to emit form factories for.</param>
    /// <param name="zodModule">The TypeScript import specifier for the generated HeyAPI Zod module, as written from the screen slice folder.</param>
    /// <param name="globalNames">Optional global HTTP use-case export base names keyed by use-case identifier.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    /// <returns>The rendered TypeScript barrel module with LF line endings.</returns>
    public static string RenderTypeScript(
        ScreenContractsRenderer.ScreenContract contract,
        IReadOnlyList<ScreenContractsRenderer.ScreenCommand> commands,
        string zodModule,
        IReadOnlyDictionary<string, (string Camel, string Pascal)>? globalNames = null,
        IReadOnlySet<string>? zodExports = null) =>
        RenderFiles(contract, commands, zodModule, globalNames, zodExports)
            .Single(splitFile => string.Equals(splitFile.RelativePath, "forms.generated.svelte.ts", StringComparison.Ordinal))
            .Content;

    /// <summary>
    ///     Renders every split form file of one screen contract: the shared
    ///     <c>forms/field-problems.generated.ts</c> module, one form, confirm, and dialog
    ///     module per command under <c>forms/</c>, and the thin
    ///     <c>forms.generated.svelte.ts</c> compatibility barrel.
    /// </summary>
    /// <param name="contract">The screen contract.</param>
    /// <param name="commands">The ordered commands to emit form factories for.</param>
    /// <param name="zodModule">The TypeScript import specifier for the generated HeyAPI Zod module, as written from the screen slice folder.</param>
    /// <param name="globalNames">Optional global HTTP use-case export base names keyed by use-case identifier.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    /// <returns>The split files as screen-relative paths with forward slashes and their contents, barrel last.</returns>
    public static IReadOnlyList<(string RelativePath, string Content)> RenderFiles(
        ScreenContractsRenderer.ScreenContract contract,
        IReadOnlyList<ScreenContractsRenderer.ScreenCommand> commands,
        string zodModule,
        IReadOnlyDictionary<string, (string Camel, string Pascal)>? globalNames = null,
        IReadOnlySet<string>? zodExports = null)
    {
        var specs = BuildCommandSpecs(contract, commands, globalNames, zodExports);
        var isSettings = string.Equals(contract.Archetype, "settings", StringComparison.Ordinal);
        var leadsToTargets = isSettings ? [] : ResolveLeadsToTargets(contract.LeadsTo);
        var hasLeadsToParams = leadsToTargets.Any(target => target.Tokens.Count > 0);
        var formZodModule = ZodModuleForFormsFolder(zodModule);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var stems = specs.Select(spec => UniqueFileStem(spec.Camel, taken)).ToList();
        var splitFiles = new List<(string RelativePath, string Content)>
        {
            ("forms/field-problems.generated.ts", RenderFieldProblems(specs, isSettings, leadsToTargets)),
        };

        for (var index = 0; index < specs.Count; index++)
        {
            var spec = specs[index];
            var stem = stems[index];
            splitFiles.Add(($"forms/{stem}.form.generated.svelte.ts", RenderFormFile(spec, isSettings, hasLeadsToParams, formZodModule)));
            splitFiles.Add(($"forms/{stem}.confirm.generated.svelte.ts", RenderConfirmFile(spec, stem)));
            splitFiles.Add(($"forms/{stem}.dialog.generated.svelte.ts", RenderDialogFile(spec, stem, isSettings)));
        }

        splitFiles.Add(("forms.generated.svelte.ts", RenderFormsBarrel(specs, stems)));
        return splitFiles;
    }

    /// <summary>The top-of-file trace comment lines naming every facet a generated forms file covers, in command order, without duplicates.</summary>
    /// <param name="ids">The facet identifiers the file covers.</param>
    /// <returns>The trace comment lines.</returns>
    private static string[] TraceLinesOf(IEnumerable<string> ids) =>
        ids.Distinct(StringComparer.Ordinal)
            .Select(id => $"/** @implements {SyncNaming.EscapeLiteral(id)} */")
            .ToArray();

    /// <summary>The facet identifiers of the command descriptors, one per command in command order.</summary>
    /// <param name="specs">The command descriptors.</param>
    /// <returns>The facet identifiers.</returns>
    private static string[] FormFacetIdsOf(IEnumerable<FormCommandSpec> specs) =>
        specs.Select(spec => spec.CommandId + "#form").ToArray();

    /// <summary>Renders the shared <c>forms/field-problems.generated.ts</c> module: the RFC 7807 field-problem helpers, the standard form schema type when any command carries a body, and the <c>leadsTo</c> resolver for non-settings screens.</summary>
    /// <param name="specs">The command descriptors of the screen.</param>
    /// <param name="isSettings">True when the screen is a <c>settings</c> screen (omits the <c>leadsTo</c> resolver).</param>
    /// <param name="leadsToTargets">The resolved <c>leadsTo</c> route targets, empty for settings screens.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderFieldProblems(
        List<FormCommandSpec> specs,
        bool isSettings,
        List<ResolvedLeadsToTarget> leadsToTargets)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(FormFacetIdsOf(specs)),
            "",
        ];
        lines.AddRange(FieldProblemHelpers.Split('\n'));

        if (specs.Any(spec => spec.HasBody))
        {
            lines.Add("");
            lines.AddRange(StandardFormSchemaType.Split('\n'));
        }

        if (!isSettings)
        {
            lines.Add("");
            AddLeadsToResolver(lines, leadsToTargets);
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one per-command form module under <c>forms/</c>: the form values and refusal types, the localized refusal copy helpers, and the <c>create{Pascal}Form</c> factory.</summary>
    /// <param name="spec">The command descriptor.</param>
    /// <param name="isSettings">True when the screen is a <c>settings</c> screen (omits <c>leadsToHref</c>).</param>
    /// <param name="hasLeadsToParams">True when a non-settings screen has parameterized <c>leadsTo</c> targets.</param>
    /// <param name="formZodModule">The Zod module specifier as written from the <c>forms/</c> folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderFormFile(
        FormCommandSpec spec,
        bool isSettings,
        bool hasLeadsToParams,
        string formZodModule)
    {
        var needsPageImport = spec.Fields.Any(field => !string.IsNullOrWhiteSpace(field.FromRoute)) || hasLeadsToParams;
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(FormFacetIdsOf([spec])),
            "",
        ];

        if (needsPageImport)
        {
            lines.Add("import { page } from \"$app/state\";");
        }

        lines.Add("import { createForm } from \"@tanstack/svelte-form\";");
        lines.Add("import { createMutation, type QueryClient } from \"@tanstack/svelte-query\";");

        if (spec.HasBody)
        {
            lines.Add("import {");
            lines.Add($"  {spec.ZodBodyName},");
            lines.Add($"}} from \"{SyncNaming.EscapeLiteral(formZodModule)}\";");
        }

        lines.Add("import {");
        lines.Add($"  {spec.Camel}MutationOptions,");
        lines.Add($"  refusalCodeOf{spec.Pascal},");
        lines.Add($"  refusalCopyFor{spec.Pascal},");
        lines.Add("} from \"../commands.generated\";");
        lines.Add("import {");
        lines.Add("  applyDefaultFieldProblems,");

        if (!isSettings)
        {
            lines.Add("  resolveLeadsToHref,");
        }

        if (spec.HasBody)
        {
            lines.Add("  type StandardFormSchema,");
        }

        lines.Add("} from \"./field-problems.generated\";");
        lines.Add("");
        AddFormFactory(lines, spec, isSettings, hasLeadsToParams);
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one per-command confirm module under <c>forms/</c>: the <c>create{Pascal}ConfirmAction</c> factory for modal confirmations.</summary>
    /// <param name="spec">The command descriptor.</param>
    /// <param name="stem">The unique file stem of the command within the <c>forms/</c> folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderConfirmFile(FormCommandSpec spec, string stem)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(FormFacetIdsOf([spec])),
            "",
            "import { createMutation, type QueryClient } from \"@tanstack/svelte-query\";",
            "import {",
            $"  {spec.Camel}MutationOptions,",
            $"  refusalCodeOf{spec.Pascal},",
            "} from \"../commands.generated\";",
            "import {",
            $"  localizedRefusalCopyFor{spec.Pascal},",
            $"  type {spec.Pascal}RefusalCode,",
            $"}} from \"./{stem}.form.generated.svelte\";",
        ];
        lines.Add("");
        AddConfirmActionFactory(lines, spec);
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one per-command dialog module under <c>forms/</c>: the <c>create{Pascal}FormDialog</c> factory wrapping the form controller with dialog open state.</summary>
    /// <param name="spec">The command descriptor.</param>
    /// <param name="stem">The unique file stem of the command within the <c>forms/</c> folder.</param>
    /// <param name="isSettings">True when the screen is a <c>settings</c> screen (omits <c>leadsToHref</c>).</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderDialogFile(FormCommandSpec spec, string stem, bool isSettings)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(FormFacetIdsOf([spec])),
            "",
            "import type { QueryClient } from \"@tanstack/svelte-query\";",
            "import {",
            $"  create{spec.Pascal}Form,",
            $"  type Create{spec.Pascal}FormOptions,",
            $"  type {spec.Pascal}FormValues,",
            $"  type {spec.Pascal}RefusalCode,",
            $"}} from \"./{stem}.form.generated.svelte\";",
        ];
        lines.Add("");
        AddFormDialogFactory(lines, spec, isSettings);
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the thin <c>forms.generated.svelte.ts</c> compatibility barrel: the <c>use-case/&lt;id&gt;#form</c> facet mark, the field-problems re-export, and one re-export per per-command module, in command order.</summary>
    /// <param name="specs">The command descriptors of the screen.</param>
    /// <param name="stems">The file stems of the per-command modules, in command order.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderFormsBarrel(List<FormCommandSpec> specs, List<string> stems)
    {
        List<string> lines =
        [
            SyncNaming.HeaderLine,
            "// Auto-generated by litespec sync. Do not edit.",
            ..TraceLinesOf(FormFacetIdsOf(specs)),
            "",
        ];
        AddImplementsMark(lines, specs);
        lines.Add("");
        lines.Add("export { fieldErrorsFromProblem } from \"./forms/field-problems.generated\";");

        foreach (var stem in stems)
        {
            lines.Add($"export * from \"./forms/{stem}.form.generated.svelte\";");
            lines.Add($"export * from \"./forms/{stem}.confirm.generated.svelte\";");
            lines.Add($"export * from \"./forms/{stem}.dialog.generated.svelte\";");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The unique kebab-case file stem of one command export base within the <c>forms/</c> folder: the kebab form of the camelCase base, or the base with the lowest free numeric suffix when another module already took it.</summary>
    /// <param name="camel">The camelCase export base of the command.</param>
    /// <param name="taken">The file stems already used in the folder, appended in place.</param>
    /// <returns>The unique file stem.</returns>
    private static string UniqueFileStem(string camel, HashSet<string> taken)
    {
        var stem = SyncNaming.Kebab(camel);
        return SyncNaming.UniqueName(stem.Length > 0 ? stem : "value", taken);
    }

    /// <summary>Adjusts a Zod module specifier written for the screen slice folder for a module one folder deeper under <c>forms/</c>: relative specifiers gain one parent segment, package and alias specifiers stay unchanged.</summary>
    /// <param name="zodModule">The Zod module specifier as written from the screen slice folder.</param>
    /// <returns>The Zod module specifier as written from the <c>forms/</c> folder.</returns>
    private static string ZodModuleForFormsFolder(string zodModule)
    {
        string adjusted;

        if (zodModule.StartsWith("./", StringComparison.Ordinal))
        {
            adjusted = "../" + zodModule[2..];
        }
        else if (zodModule.StartsWith("../", StringComparison.Ordinal) || zodModule is "." or "..")
        {
            adjusted = "../" + zodModule;
        }
        else
        {
            adjusted = zodModule;
        }

        return adjusted.EndsWith(".ts", StringComparison.Ordinal) ? adjusted[..^3] : adjusted;
    }

    /// <summary>Finds the Svelte frontends served by <paramref name="target" /> based on path containment.</summary>
    /// <param name="model">The built project model holding configured frontends.</param>
    /// <param name="target">The <c>screen-forms</c> sync target.</param>
    /// <returns>The matching Svelte frontends in declaration order.</returns>
    private static List<FrontendConfig> MatchingFrontends(ProjectModel model, SyncTarget target)
    {
        var svelteFrontends = model.Config.Frontends
            .Where(frontend => frontend.Platform == "svelte")
            .ToList();

        if (svelteFrontends.Count == 0)
        {
            return svelteFrontends;
        }

        var idx = target.Path.IndexOf("{screen}", StringComparison.Ordinal);
        var prefixRel = idx >= 0 ? target.Path[..idx].TrimEnd('/', '\\') : target.Path;
        var prefixAbs = Path.GetFullPath(Path.Combine(
            model.Config.Root,
            prefixRel.Replace('/', Path.DirectorySeparatorChar)));

        var matched = svelteFrontends
            .Where(frontend => IsUnderDirectory(prefixAbs, Path.GetFullPath(frontend.Path)))
            .ToList();

        return matched.Count > 0 ? matched : svelteFrontends;
    }

    /// <summary>Determines whether <paramref name="candidate" /> lies at or beneath <paramref name="directory" />.</summary>
    /// <param name="candidate">The normalized absolute candidate path.</param>
    /// <param name="directory">The normalized absolute root directory.</param>
    /// <returns>True when <paramref name="candidate" /> is equal to or inside <paramref name="directory" />.</returns>
    private static bool IsUnderDirectory(string candidate, string directory)
    {
        var trimmedDir = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var trimmedCandidate = candidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(trimmedCandidate, trimmedDir, StringComparison.OrdinalIgnoreCase)
            || trimmedCandidate.StartsWith(trimmedDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Checks whether a screen is eligible for <c>forms.generated.svelte.ts</c> generation and extracts its command list.</summary>
    /// <param name="contract">The screen contract under evaluation.</param>
    /// <param name="commands">The ordered commands to emit factories for when eligible.</param>
    /// <returns>True when the screen should emit <c>forms.generated.svelte.ts</c>; otherwise false.</returns>
    private static bool IsEligible(
        ScreenContractsRenderer.ScreenContract contract,
        out IReadOnlyList<ScreenContractsRenderer.ScreenCommand> commands)
    {
        commands = [];

        if (contract.OfflineCapable)
        {
            return false;
        }

        if (string.Equals(ScreenContractsRenderer.TransportOf(contract.Transport), "server-session", StringComparison.Ordinal))
        {
            return false;
        }

        if (contract.Archetype is not ("form" or "wizard" or "settings"))
        {
            return false;
        }

        commands = contract.Archetype switch
        {
            "form" => contract.Forms is { Count: > 0 } formList
                ? formList
                : contract.Form is not null
                    ? [contract.Form]
                    : [],
            "wizard" => contract.Form is not null
                ? [contract.Form]
                : contract.Forms is { Count: > 0 } wizardForms
                    ? [wizardForms[0]]
                    : [],
            "settings" => contract.Settings?.Sections ?? [],
            _ => [],
        };

        return commands.Count > 0;
    }

    /// <summary>Checks whether the serving frontend's <c>package.json</c> declares <c>@tanstack/svelte-form</c>.</summary>
    /// <param name="frontendPath">The absolute frontend directory path.</param>
    /// <param name="packageJsonPath">The resolved <c>package.json</c> path for error reporting.</param>
    /// <returns>True when <c>@tanstack/svelte-form</c> is declared in any dependency block; otherwise false.</returns>
    private static bool HasTanStackSvelteForm(string frontendPath, out string packageJsonPath)
    {
        packageJsonPath = Path.Combine(frontendPath, "package.json");

        if (!File.Exists(packageJsonPath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var section in new[] { "dependencies", "devDependencies", "peerDependencies", "optionalDependencies" })
            {
                if (root.TryGetProperty(section, out var deps)
                    && deps.ValueKind == JsonValueKind.Object
                    && deps.TryGetProperty("@tanstack/svelte-form", out _))
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Resolves the absolute screen slice directory by replacing <c>{screen}</c> in <paramref name="targetPath" />.</summary>
    /// <param name="root">The consumer root path.</param>
    /// <param name="targetPath">The target path pattern containing <c>{screen}</c>.</param>
    /// <param name="screenFolder">The kebab-case screen slice folder name.</param>
    /// <returns>The normalized absolute directory path.</returns>
    private static string ResolveScreenFolder(string root, string targetPath, string screenFolder) =>
        Path.GetFullPath(Path.Combine(
            root,
            targetPath.Replace("{screen}", screenFolder, StringComparison.Ordinal).Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>
    ///     Resolves the TypeScript import specifier for the frontend's generated HeyAPI Zod module
    ///     (<c>@scope/api/zod</c> when exported by the API package, <c>#lib/.../zod.gen.ts</c> when
    ///     inside <c>src/lib</c>, or a relative path to <c>zod.gen.ts</c>).
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="frontend">The serving frontend configuration.</param>
    /// <param name="sliceFolder">The absolute screen slice folder where <c>forms.generated.svelte.ts</c> is written.</param>
    /// <returns>The TypeScript module specifier for Zod schema imports.</returns>
    private static string ResolveZodImportPath(ProjectModel model, FrontendConfig frontend, string sliceFolder)
    {
        var generatedDir = frontend.Client is { } client
            ? client.Generated
            : Path.Combine(model.Config.ApiClientSrc, "generated");

        if (TryResolveZodPackageExport(model, frontend, generatedDir, out var packageExport))
        {
            return packageExport;
        }

        var zodFile = Path.GetFullPath(Path.Combine(generatedDir, "zod.gen.ts"));
        var frontendLib = Path.GetFullPath(Path.Combine(frontend.Path, "src", "lib"));

        if (IsUnderDirectory(zodFile, frontendLib))
        {
            var libRel = Path.GetRelativePath(frontendLib, zodFile).Replace('\\', '/');
            return $"#lib/{libRel}";
        }

        var relative = Path.GetRelativePath(sliceFolder, zodFile).Replace('\\', '/');
        return relative.StartsWith('.') ? relative : "./" + relative;
    }

    /// <summary>Attempts to resolve a <c>@scope/pkg/zod</c> package export from the API client's <c>package.json</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="frontend">The serving frontend configuration.</param>
    /// <param name="generatedDir">The generated client folder.</param>
    /// <param name="packageSpecifier">The resolved <c>&lt;pkg&gt;/zod</c> specifier when exported.</param>
    /// <returns>True when the API package explicitly exports <c>./zod</c>; otherwise false.</returns>
    private static bool TryResolveZodPackageExport(
        ProjectModel model,
        FrontendConfig frontend,
        string generatedDir,
        out string packageSpecifier)
    {
        packageSpecifier = "";
        var candidates = new List<string>();

        if (model.Config.DeclaredApiClientRoot is { Length: > 0 } apiRoot)
        {
            candidates.Add(Path.Combine(apiRoot, "package.json"));
        }

        var current = Path.GetFullPath(generatedDir);
        var rootFull = Path.GetFullPath(model.Config.Root);
        var frontendFull = Path.GetFullPath(frontend.Path);

        for (var depth = 0; depth < 4 && IsUnderDirectory(current, rootFull); depth++)
        {
            if (!string.Equals(current, frontendFull, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(Path.Combine(current, "package.json"));
            }

            var parent = Path.GetDirectoryName(current);

            if (parent is null || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            current = parent;
        }

        foreach (var manifestPath in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("name", out var nameProp)
                    || nameProp.ValueKind != JsonValueKind.String
                    || nameProp.GetString() is not { Length: > 0 } packageName)
                {
                    continue;
                }

                if (root.TryGetProperty("exports", out var exportsProp)
                    && exportsProp.ValueKind == JsonValueKind.Object
                    && (exportsProp.TryGetProperty("./zod", out _) || exportsProp.TryGetProperty("./*", out _)))
                {
                    packageSpecifier = $"{packageName}/zod";
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                continue;
            }
        }

        return false;
    }

    /// <summary>
    ///     Computes the global camelCase and PascalCase export names across all HTTP-reachable
    ///     use cases (preferring screen-offered ones when any screen offers one), ordered by module
    ///     then use-case identifier, matching <see cref="SvelteHooksRenderer" /> and
    ///     <see cref="ScreenDataSlicesRenderer" /> so <c>forms.generated.svelte.ts</c> binds to
    ///     exact <c>./commands.generated.ts</c> exports even on cross-module stem collisions.
    /// </summary>
    /// <param name="model">The built project model holding use-case and screen records.</param>
    /// <returns>The camelCase and PascalCase export bases keyed by use-case identifier.</returns>
    private static Dictionary<string, (string Camel, string Pascal)> GlobalNamesOf(ProjectModel model)
    {
        var httpUseCases = model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .Where(record => record.Field(RecordFields.Kind) is "query" or "command")
            .Where(record => IsHttpReachable(model, record))
            .OrderBy(record => ModuleOf(record), StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal)
            .ToList();
        var offered = new HashSet<string>(
            model.Records
                .Where(record => record.Type == RecordTypes.Screen && !record.Derived)
                .SelectMany(record => record.Ids(RecordFields.Offers)),
            StringComparer.Ordinal);
        var selected = httpUseCases.Where(record => offered.Contains(record.Id)).ToList();
        var covered = selected.Count > 0 ? selected : httpUseCases;
        var names = new Dictionary<string, (string Camel, string Pascal)>(StringComparer.Ordinal);
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in covered)
        {
            var stem = StemOf(record.Id);
            names[record.Id] = (
                SyncNaming.UniqueName(CamelName(stem), takenCamel),
                SyncNaming.UniqueName(SyncNaming.SanitizeConstName(stem), takenPascal));
        }

        return names;
    }

    /// <summary>Resolves the module segment of a use-case record for deterministic global name ordering.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>The module name, or empty when undeclared.</returns>
    private static string ModuleOf(Record record)
    {
        if (!string.IsNullOrEmpty(record.Module))
        {
            return record.Module;
        }

        return Identifiers.TrySplit(record.Id, out _, out var home, out _) && home is { Length: > 0 }
            ? home
            : "";
    }

    /// <summary>Extracts the kebab-case stem of a record identifier.</summary>
    /// <param name="id">The record identifier.</param>
    /// <returns>The stem after its slash and module dot.</returns>
    private static string StemOf(string id)
    {
        var name = Identifiers.TrySplit(id, out _, out _, out var tail) && tail.Length > 0 ? tail : id;
        var dot = name.LastIndexOf('.');
        return dot >= 0 ? name[(dot + 1)..] : name;
    }

    /// <summary>Whether the use case is reachable over HTTP: it declares an http block or a web entry point reaches it via <c>via</c>.</summary>
    /// <param name="model">The built project model holding entry-point records.</param>
    /// <param name="record">The use-case record.</param>
    /// <returns>True when HTTP-reachable.</returns>
    private static bool IsHttpReachable(ProjectModel model, Record record)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Http, out var http)
            && http.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        foreach (var target in record.Ids(RecordFields.Via))
        {
            if (model.ById.TryGetValue(target, out var point)
                && point.Type == RecordTypes.EntryPoint
                && ScaffoldNaming.WebKinds.Contains(point.Field(RecordFields.Kind) ?? ""))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Builds unique naming and Zod export descriptors for each command on the screen.</summary>
    /// <param name="contract">The screen contract carrying operation metadata.</param>
    /// <param name="commands">The ordered commands.</param>
    /// <param name="globalNames">Optional global HTTP use-case export base names keyed by use-case identifier.</param>
    /// <param name="zodExports">Exported symbol names read from <c>zod.gen.ts</c> on disk, or null when absent.</param>
    /// <returns>The resolved command descriptors in screen order.</returns>
    private static List<FormCommandSpec> BuildCommandSpecs(
        ScreenContractsRenderer.ScreenContract contract,
        IReadOnlyList<ScreenContractsRenderer.ScreenCommand> commands,
        IReadOnlyDictionary<string, (string Camel, string Pascal)>? globalNames,
        IReadOnlySet<string>? zodExports)
    {
        var takenCamel = new HashSet<string>(StringComparer.Ordinal);
        var takenPascal = new HashSet<string>(StringComparer.Ordinal);

        if (globalNames is not null)
        {
            foreach (var entry in globalNames.Values)
            {
                takenCamel.Add(entry.Camel);
                takenPascal.Add(entry.Pascal);
            }
        }

        var specs = new List<FormCommandSpec>(commands.Count);

        foreach (var command in commands)
        {
            var rawName = StemOf(command.Command);
            string camel;
            string pascal;

            if (globalNames is not null && globalNames.TryGetValue(command.Command, out var known))
            {
                camel = known.Camel;
                pascal = known.Pascal;
            }
            else
            {
                pascal = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(rawName), takenPascal);
                camel = SyncNaming.UniqueName(CamelName(rawName), takenCamel);
            }

            var operationId = contract.Operations?
                .FirstOrDefault(op => string.Equals(op.UseCaseId, command.Command, StringComparison.Ordinal))
                ?.OperationId;
            var opBase = string.IsNullOrWhiteSpace(operationId) ? SyncNaming.SanitizeConstName(rawName) : operationId;
            var pascalOp = SyncNaming.SanitizeConstName(opBase);
            var zodBodyName = ZodBodyExportPattern
                .Replace("{PascalOperationId}", pascalOp, StringComparison.Ordinal)
                .Replace("{Pascal}", pascalOp, StringComparison.Ordinal)
                .Replace("{OperationId}", opBase, StringComparison.Ordinal);
            var hasZodBody = zodExports is null || zodExports.Contains(zodBodyName);

            specs.Add(new FormCommandSpec(command.Command, camel, pascal, zodBodyName, command.Fields, hasZodBody));
        }

        return specs;
    }

    /// <summary>Parses <c>leadsTo</c> screen targets that carry a non-empty route template.</summary>
    /// <param name="leadsTo">The screen's <c>leadsTo</c> targets.</param>
    /// <returns>The parsed targets in target order.</returns>
    private static List<ResolvedLeadsToTarget> ResolveLeadsToTargets(
        IReadOnlyList<ScreenContractsRenderer.LeadsToTarget> leadsTo)
    {
        var resolved = new List<ResolvedLeadsToTarget>();

        foreach (var target in leadsTo.OrderBy(entry => entry.Id, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(target.Route))
            {
                continue;
            }

            var tokens = ScreenContractsRenderer.ParseRouteParameterTokens(target.Route);
            var required = new List<string>();

            foreach (var token in tokens)
            {
                if (!token.Optional && !required.Contains(token.Name, StringComparer.Ordinal))
                {
                    required.Add(token.Name);
                }
            }

            resolved.Add(new ResolvedLeadsToTarget(target.Id, target.Route, tokens, required));
        }

        return resolved;
    }

    /// <summary>Adds the exported <c>litespec</c> facet mark linking the module to each command's <c>#form</c> facet.</summary>
    /// <param name="lines">The TypeScript file lines so far.</param>
    /// <param name="specs">The command descriptors.</param>
    private static void AddImplementsMark(List<string> lines, IReadOnlyList<FormCommandSpec> specs)
    {
        if (specs.Count == 1)
        {
            lines.Add($"export const litespec = {{ implements: \"{SyncNaming.EscapeLiteral(specs[0].CommandId)}#form\" }} as const;");
            return;
        }

        lines.Add("export const litespec = {");
        lines.Add("  implements: [");

        foreach (var spec in specs)
        {
            lines.Add($"    \"{SyncNaming.EscapeLiteral(spec.CommandId)}#form\",");
        }

        lines.Add("  ],");
        lines.Add("} as const;");
    }

    /// <summary>Adds the <c>resolveLeadsToHref</c> helper for <c>form</c> and <c>wizard</c> controllers.</summary>
    /// <param name="lines">The TypeScript file lines so far.</param>
    /// <param name="targets">The resolved <c>leadsTo</c> route targets.</param>
    private static void AddLeadsToResolver(List<string> lines, IReadOnlyList<ResolvedLeadsToTarget> targets)
    {
        if (targets.Count == 0)
        {
            lines.Add("export function resolveLeadsToHref(");
            lines.Add("  _sources: readonly Record<string, unknown>[],");
            lines.Add("): string | undefined {");
            lines.Add("  return undefined;");
            lines.Add("}");
            return;
        }

        var ordered = targets
            .OrderByDescending(target => target.RequiredParams.Count > 0 ? 1 : 0)
            .ThenBy(target => target.Id, StringComparer.Ordinal)
            .ToList();
        var needsHelpers = ordered[0].Tokens.Count > 0;

        if (needsHelpers)
        {
            lines.Add("export function readRouteParamValue(");
            lines.Add("  sources: readonly Record<string, unknown>[],");
            lines.Add("  name: string,");
            lines.Add("): string | number | undefined {");
            lines.Add("  for (const source of sources) {");
            lines.Add("    const value = source[name];");
            lines.Add("    if (typeof value === \"string\" && value.length > 0) {");
            lines.Add("      return value;");
            lines.Add("    }");
            lines.Add("    if (typeof value === \"number\" && Number.isFinite(value)) {");
            lines.Add("      return value;");
            lines.Add("    }");
            lines.Add("  }");
            lines.Add("  return undefined;");
            lines.Add("}");
            lines.Add("");
        }

        var sourcesParam = needsHelpers ? "sources" : "_sources";
        lines.Add("export function resolveLeadsToHref(");
        lines.Add($"  {sourcesParam}: readonly Record<string, unknown>[],");
        lines.Add("): string | undefined {");

        var guaranteedReturn = false;

        foreach (var target in ordered)
        {
            if (target.Tokens.Count == 0)
            {
                lines.Add($"  return \"{SyncNaming.EscapeLiteral(target.Route)}\";");
                guaranteedReturn = true;
                break;
            }

            lines.Add("  {");
            var seenVars = new HashSet<string>(StringComparer.Ordinal);

            foreach (var token in target.Tokens)
            {
                var tsVar = "param_" + SanitizeTsParam(token.Name);

                if (seenVars.Add(tsVar))
                {
                    lines.Add($"    const {tsVar} = readRouteParamValue(sources, \"{SyncNaming.EscapeLiteral(token.Name)}\");");
                }
            }

            if (target.RequiredParams.Count > 0)
            {
                var condition = string.Join(
                    " && ",
                    target.RequiredParams.Select(param => $"param_{SanitizeTsParam(param)} !== undefined"));
                lines.Add($"    if ({condition}) {{");
                lines.Add($"      return `{BuildLeadsToTemplate(target)}`;");
                lines.Add("    }");
            }
            else
            {
                lines.Add($"    return `{BuildLeadsToTemplate(target)}`;");
                lines.Add("  }");
                guaranteedReturn = true;
                break;
            }

            lines.Add("  }");
        }

        if (!guaranteedReturn)
        {
            lines.Add("  return undefined;");
        }

        lines.Add("}");
    }

    /// <summary>Builds a TypeScript template literal body interpolating a <c>leadsTo</c> route's parameter tokens.</summary>
    /// <param name="target">The resolved <c>leadsTo</c> route target.</param>
    /// <returns>The template literal body.</returns>
    private static string BuildLeadsToTemplate(ResolvedLeadsToTarget target)
    {
        var route = target.Route;
        var built = new StringBuilder();
        var cursor = 0;

        foreach (var token in target.Tokens)
        {
            var tsVar = "param_" + SanitizeTsParam(token.Name);
            var optionalSegment = token.Optional
                && token.Start > cursor
                && route[token.Start - 1] == '/'
                && (token.Start + token.Length == route.Length || route[token.Start + token.Length] == '/');

            if (optionalSegment)
            {
                var fallback = cursor == 0 && token.Start == 1 && token.Start + token.Length == route.Length
                    ? "/"
                    : "";
                built.Append(EscapeTemplate(route[cursor..(token.Start - 1)]));
                built.Append("${");
                built.Append(tsVar);
                built.Append(" !== undefined ? `/${encodeURIComponent(String(");
                built.Append(tsVar);
                built.Append("))}` : \"");
                built.Append(fallback);
                built.Append("\"}");
            }
            else if (token.Optional)
            {
                built.Append(EscapeTemplate(route[cursor..token.Start]));
                built.Append("${");
                built.Append(tsVar);
                built.Append(" !== undefined ? encodeURIComponent(String(");
                built.Append(tsVar);
                built.Append(")) : \"\"}");
            }
            else
            {
                built.Append(EscapeTemplate(route[cursor..token.Start]));
                built.Append("${encodeURIComponent(String(");
                built.Append(tsVar);
                built.Append("))}");
            }

            cursor = token.Start + token.Length;
        }

        built.Append(EscapeTemplate(route[cursor..]));
        return built.ToString();
    }

    /// <summary>Adds the exported types, options interface, and <c>create{Pascal}Form</c> factory for one command.</summary>
    /// <param name="lines">The TypeScript file lines so far.</param>
    /// <param name="spec">The command descriptor.</param>
    /// <param name="isSettings">True when the screen is a <c>settings</c> screen (omits <c>leadsToHref</c>).</param>
    /// <param name="hasParameterizedLeadsTo">True when a non-settings screen has parameterized <c>leadsTo</c> targets.</param>
    private static void AddFormFactory(
        List<string> lines,
        FormCommandSpec spec,
        bool isSettings,
        bool hasParameterizedLeadsTo)
    {
        var routeFields = spec.Fields
            .Where(field => !string.IsNullOrWhiteSpace(field.FromRoute))
            .ToList();

        if (spec.HasBody)
        {
            lines.Add($"export type {spec.Pascal}FormValues = ReturnType<typeof {spec.ZodBodyName}[\"parse\"]>;");
        }
        else
        {
            lines.Add($"export type {spec.Pascal}FormValues = Record<string, never>;");
        }

        lines.Add($"export type {spec.Pascal}RefusalCode = Parameters<typeof refusalCopyFor{spec.Pascal}>[0];");
        lines.Add("");
        lines.Add($"export function localizedRefusalCopyFor{spec.Pascal}(code: {spec.Pascal}RefusalCode, overrides?: Partial<Record<{spec.Pascal}RefusalCode, string>>): string {{");
        lines.Add("  const localized = overrides?.[code];");
        lines.Add($"  return localized !== undefined && localized.length > 0 ? localized : refusalCopyFor{spec.Pascal}(code);");
        lines.Add("}");
        lines.Add($"export function refusalCopyResolver{spec.Pascal}(overrides?: Partial<Record<{spec.Pascal}RefusalCode, string>>): (code: {spec.Pascal}RefusalCode) => string {{");
        lines.Add($"  return (code) => localizedRefusalCopyFor{spec.Pascal}(code, overrides);");
        lines.Add("}");
        lines.Add("");
        lines.Add($"export interface Create{spec.Pascal}FormOptions {{");
        lines.Add($"  initial?: Partial<{spec.Pascal}FormValues>;");
        lines.Add("  pathParams?: () => Partial<Record<string, string | number>> | undefined;");
        lines.Add($"  refusalCopyOverrides?: Partial<Record<{spec.Pascal}RefusalCode, string>>;");

        if (spec.HasBody)
        {
            lines.Add($"  extendSchema?: (base: typeof {spec.ZodBodyName}) => {{ readonly \"~standard\"?: unknown; parse: (input: unknown) => unknown }};");
            lines.Add("  validateOnChange?: boolean;");
        }

        lines.Add("  applyFieldProblems?: (form: unknown, error: unknown) => void;");
        lines.Add("  onSuccess?: (result: unknown) => void | Promise<void>;");
        lines.Add($"  onRefusal?: (code: {spec.Pascal}RefusalCode, error: unknown) => void | Promise<void>;");
        lines.Add("}");
        lines.Add("");
        lines.Add($"export function create{spec.Pascal}Form(");
        lines.Add("  queryClient: QueryClient,");
        lines.Add($"  options?: Create{spec.Pascal}FormOptions,");
        lines.Add(") {");

        if (spec.HasBody)
        {
            lines.Add("  const schema = (");
            lines.Add($"    options?.extendSchema ? options.extendSchema({spec.ZodBodyName}) : {spec.ZodBodyName}");
            lines.Add($"  ) as unknown as StandardFormSchema<{spec.Pascal}FormValues>;");
            lines.Add("");
        }
        lines.Add($"  let refusalCode = $state<{spec.Pascal}RefusalCode | null>(null);");
        lines.Add("  let problem = $state<unknown>(null);");
        lines.Add("  let fieldErrors = $state<Record<string, string>>({});");
        if (!isSettings)
        {
            lines.Add("  let lastResult = $state<unknown>(null);");
        }

        lines.Add("  const refusalCopy = $derived(");
        lines.Add($"    refusalCode !== null ? localizedRefusalCopyFor{spec.Pascal}(refusalCode, options?.refusalCopyOverrides) : null,");
        lines.Add("  );");
        lines.Add("");
        lines.Add($"  const mutation = createMutation(() => {spec.Camel}MutationOptions(queryClient));");
        lines.Add("");
        lines.Add("  function readPathParams(): Record<string, string | number> {");
        lines.Add("    const supplied = options?.pathParams?.() ?? {};");
        lines.Add("    const resolved: Record<string, string | number> = {};");
        lines.Add("    for (const [key, value] of Object.entries(supplied)) {");
        lines.Add("      if (value !== undefined) {");
        lines.Add("        resolved[key] = value;");
        lines.Add("      }");
        lines.Add("    }");

        foreach (var field in routeFields)
        {
            var fromRoute = field.FromRoute!;
            var escapedRoute = SyncNaming.EscapeLiteral(fromRoute);
            var varName = "route_" + SanitizeTsParam(field.Name);
            lines.Add($"    const {varName} = supplied[\"{escapedRoute}\"] ?? page.params[\"{escapedRoute}\"];");
            lines.Add($"    if ({varName} !== undefined) {{");
            lines.Add($"      resolved[\"{escapedRoute}\"] ??= {varName};");
            lines.Add("    }");
        }

        lines.Add("    return resolved;");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  const routeSeed: Record<string, unknown> = {};");
        lines.Add("  let resolvedPath = readPathParams();");

        foreach (var field in routeFields)
        {
            var escapedField = SyncNaming.EscapeLiteral(field.Name);
            var escapedRoute = SyncNaming.EscapeLiteral(field.FromRoute!);
            lines.Add($"  if (resolvedPath[\"{escapedRoute}\"] !== undefined) {{");
            lines.Add($"    routeSeed[\"{escapedField}\"] = resolvedPath[\"{escapedRoute}\"];");
            lines.Add("  }");
        }

        lines.Add("");
        lines.Add("  const defaultValues = {");
        lines.Add("    ...(options?.initial ?? {}),");
        lines.Add("    ...routeSeed,");
        lines.Add($"  }} as {spec.Pascal}FormValues;");
        lines.Add("");
        lines.Add("  const form = createForm(() => ({");
        lines.Add("    defaultValues,");

        if (spec.HasBody)
        {
            lines.Add("    validators: {");
            lines.Add("      onSubmit: schema,");
            lines.Add("      ...(options?.validateOnChange ? { onChange: schema } : {}),");
            lines.Add("    },");
            lines.Add("    onSubmit: async ({ value }) => {");
        }
        else
        {
            lines.Add("    onSubmit: async () => {");
        }

        lines.Add("      refusalCode = null;");
        lines.Add("      problem = null;");
        lines.Add("      fieldErrors = {};");
        lines.Add("      try {");

        if (spec.HasBody)
        {
            lines.Add("        const parsed = schema.parse(value);");
            lines.Add("        resolvedPath = readPathParams();");
            lines.Add("        const hasPath = Object.keys(resolvedPath).length > 0;");
            lines.Add("        const variables = hasPath ? { body: parsed, path: resolvedPath } : { body: parsed };");
        }
        else
        {
            lines.Add("        resolvedPath = readPathParams();");
            lines.Add("        const hasPath = Object.keys(resolvedPath).length > 0;");
            lines.Add("        const variables = hasPath ? { path: resolvedPath } : {};");
        }

        lines.Add("        const result = await mutation.mutateAsync(");
        lines.Add("          variables as unknown as Parameters<typeof mutation.mutateAsync>[0],");
        lines.Add("        );");
        if (!isSettings)
        {
            lines.Add("        lastResult = result;");
        }

        lines.Add("        await options?.onSuccess?.(result);");
        lines.Add("      } catch (error) {");
        lines.Add("        problem = error;");
        lines.Add($"        const code = (refusalCodeOf{spec.Pascal}(error) ?? null) as {spec.Pascal}RefusalCode | null;");
        lines.Add("        refusalCode = code;");
        lines.Add("        fieldErrors = applyDefaultFieldProblems(");
        lines.Add("          form as unknown as Parameters<typeof applyDefaultFieldProblems>[0],");
        lines.Add("          error,");
        lines.Add("        );");
        lines.Add("        options?.applyFieldProblems?.(form, error);");
        lines.Add("        if (code !== null) {");
        lines.Add("          await options?.onRefusal?.(code, error);");
        lines.Add("        }");
        lines.Add("      }");
        lines.Add("    },");
        lines.Add("  }));");
        lines.Add("");
        lines.Add($"  async function submit(eventOrValues?: Event | Partial<{spec.Pascal}FormValues>): Promise<void> {{");
        lines.Add("    if (eventOrValues && typeof eventOrValues === \"object\" && \"preventDefault\" in eventOrValues && typeof eventOrValues.preventDefault === \"function\") {");
        lines.Add("      eventOrValues.preventDefault();");
        lines.Add("    } else if (eventOrValues && typeof eventOrValues === \"object\") {");
        lines.Add("      const setField = (form as unknown as { setFieldValue?: (name: string, value: unknown) => void }).setFieldValue;");
        lines.Add("      if (typeof setField === \"function\") {");
        lines.Add("        for (const [fieldName, fieldValue] of Object.entries(eventOrValues)) {");
        lines.Add("          if (fieldValue !== undefined) {");
        lines.Add("            setField(fieldName, fieldValue);");
        lines.Add("          }");
        lines.Add("        }");
        lines.Add("      }");
        lines.Add("    }");
        lines.Add("    await form.handleSubmit();");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  function reset(): void {");
        lines.Add("    form.reset();");
        lines.Add("    refusalCode = null;");
        lines.Add("    problem = null;");
        lines.Add("    fieldErrors = {};");
        lines.Add("    resolvedPath = readPathParams();");

        if (!isSettings)
        {
            lines.Add("    lastResult = null;");
        }

        lines.Add("  }");

        if (!isSettings)
        {
            lines.Add("");
            lines.Add("  function leadsToHref(extraParams?: Record<string, unknown>): string | undefined {");
            lines.Add("    const sources: Record<string, unknown>[] = [];");
            lines.Add("    if (extraParams) {");
            lines.Add("      sources.push(extraParams);");
            lines.Add("    }");
            lines.Add("    if (lastResult !== null && typeof lastResult === \"object\") {");
            lines.Add("      sources.push(lastResult as Record<string, unknown>);");
            lines.Add("    }");
            lines.Add("    if (form.state.values !== null && typeof form.state.values === \"object\") {");
            lines.Add("      sources.push(form.state.values as Record<string, unknown>);");
            lines.Add("    }");
            lines.Add("    sources.push(readPathParams());");

            if (hasParameterizedLeadsTo)
            {
                lines.Add("    sources.push(page.params as Record<string, unknown>);");
            }

            lines.Add("    return resolveLeadsToHref(sources);");
            lines.Add("  }");
        }

        lines.Add("");
        lines.Add("  return {");
        lines.Add("    form,");
        lines.Add("    mutation,");
        lines.Add("    get refusalCode() {");
        lines.Add("      return refusalCode;");
        lines.Add("    },");
        lines.Add("    get refusalCopy() {");
        lines.Add("      return refusalCopy;");
        lines.Add("    },");
        lines.Add("    get problem() {");
        lines.Add("      return problem;");
        lines.Add("    },");
        lines.Add("    get fieldErrors() {");
        lines.Add("      return fieldErrors;");
        lines.Add("    },");
        lines.Add("    get errors() {");
        lines.Add("      return fieldErrors;");
        lines.Add("    },");
        lines.Add("    get isSubmitting() {");
        lines.Add("      return form.state.isSubmitting || mutation.isPending;");
        lines.Add("    },");
        lines.Add("    get isDirty() {");
        lines.Add("      return form.state.isDirty;");
        lines.Add("    },");
        lines.Add("    submit,");
        lines.Add("    reset,");

        if (!isSettings)
        {
            lines.Add("    leadsToHref,");
        }

        lines.Add("  };");
        lines.Add("}");
    }

    /// <summary>Adds the <c>{Pascal}ConfirmActionController</c> helper: open state, a confirm that sends the command with the current reactive path parameters, and localized refusal state for a modal confirmation.</summary>
    /// <param name="lines">The TypeScript file lines so far.</param>
    /// <param name="spec">The command descriptor.</param>
    private static void AddConfirmActionFactory(List<string> lines, FormCommandSpec spec)
    {
        lines.Add($"export interface Create{spec.Pascal}ConfirmActionOptions {{");
        lines.Add("  pathParams?: () => Partial<Record<string, string | number>> | undefined;");
        lines.Add($"  refusalCopyOverrides?: Partial<Record<{spec.Pascal}RefusalCode, string>>;");
        lines.Add("  closeOnSuccess?: boolean;");
        lines.Add("  onSuccess?: (result: unknown) => void | Promise<void>;");
        lines.Add($"  onRefusal?: (code: {spec.Pascal}RefusalCode, error: unknown) => void | Promise<void>;");
        lines.Add("}");
        lines.Add("");
        lines.Add($"export interface {spec.Pascal}ConfirmActionController {{");
        lines.Add("  readonly open: boolean;");
        lines.Add($"  readonly refusalCode: {spec.Pascal}RefusalCode | null;");
        lines.Add("  readonly refusalCopy: string | null;");
        lines.Add("  readonly problem: unknown;");
        lines.Add("  readonly isPending: boolean;");
        lines.Add("  request: () => void;");
        lines.Add("  confirm: () => Promise<void>;");
        lines.Add("  cancel: () => void;");
        lines.Add("}");
        lines.Add("");
        lines.Add($"export function create{spec.Pascal}ConfirmAction(");
        lines.Add("  queryClient: QueryClient,");
        lines.Add($"  options?: Create{spec.Pascal}ConfirmActionOptions,");
        lines.Add(") {");
        lines.Add("  let open = $state(false);");
        lines.Add($"  let refusalCode = $state<{spec.Pascal}RefusalCode | null>(null);");
        lines.Add("  let problem = $state<unknown>(null);");
        lines.Add("  const refusalCopy = $derived(");
        lines.Add($"    refusalCode !== null ? localizedRefusalCopyFor{spec.Pascal}(refusalCode, options?.refusalCopyOverrides) : null,");
        lines.Add("  );");
        lines.Add($"  const mutation = createMutation(() => {spec.Camel}MutationOptions(queryClient));");
        lines.Add("");
        lines.Add("  function request(): void {");
        lines.Add("    refusalCode = null;");
        lines.Add("    problem = null;");
        lines.Add("    open = true;");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  function cancel(): void {");
        lines.Add("    if (!mutation.isPending) {");
        lines.Add("      open = false;");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  async function confirm(): Promise<void> {");
        lines.Add("    refusalCode = null;");
        lines.Add("    problem = null;");
        lines.Add("    try {");
        lines.Add("      const supplied = options?.pathParams?.() ?? {};");
        lines.Add("      const resolvedPath: Record<string, string | number> = {};");
        lines.Add("      for (const [key, value] of Object.entries(supplied)) {");
        lines.Add("        if (value !== undefined) {");
        lines.Add("          resolvedPath[key] = value;");
        lines.Add("        }");
        lines.Add("      }");
        lines.Add("");
        lines.Add("      const hasPath = Object.keys(resolvedPath).length > 0;");
        lines.Add("      const variables = hasPath ? { path: resolvedPath } : {};");
        lines.Add("      const result = await mutation.mutateAsync(");
        lines.Add("        variables as unknown as Parameters<typeof mutation.mutateAsync>[0],");
        lines.Add("      );");
        lines.Add("      await options?.onSuccess?.(result);");
        lines.Add("      if (options?.closeOnSuccess !== false) {");
        lines.Add("        open = false;");
        lines.Add("      }");
        lines.Add("    } catch (error) {");
        lines.Add("      problem = error;");
        lines.Add($"      const code = (refusalCodeOf{spec.Pascal}(error) ?? null) as {spec.Pascal}RefusalCode | null;");
        lines.Add("      refusalCode = code;");
        lines.Add("      if (code !== null) {");
        lines.Add("        await options?.onRefusal?.(code, error);");
        lines.Add("      }");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  return {");
        lines.Add("    mutation,");
        lines.Add("    get open() {");
        lines.Add("      return open;");
        lines.Add("    },");
        lines.Add("    get refusalCode() {");
        lines.Add("      return refusalCode;");
        lines.Add("    },");
        lines.Add("    get refusalCopy() {");
        lines.Add("      return refusalCopy;");
        lines.Add("    },");
        lines.Add("    get problem() {");
        lines.Add("      return problem;");
        lines.Add("    },");
        lines.Add("    get isPending() {");
        lines.Add("      return mutation.isPending;");
        lines.Add("    },");
        lines.Add("    request,");
        lines.Add("    confirm,");
        lines.Add("    cancel,");
        lines.Add("  };");
        lines.Add("}");
    }

    /// <summary>Adds the <c>{Pascal}FormDialogController</c> helper: a form controller wrapped with dialog open state that resets on open and closes on success unless the caller keeps it open.</summary>
    /// <param name="lines">The TypeScript file lines so far.</param>
    /// <param name="spec">The command descriptor.</param>
    /// <param name="isSettings">True when the screen is a <c>settings</c> screen (omits <c>leadsToHref</c>).</param>
    private static void AddFormDialogFactory(List<string> lines, FormCommandSpec spec, bool isSettings)
    {
        lines.Add($"export interface Create{spec.Pascal}FormDialogOptions extends Create{spec.Pascal}FormOptions {{");
        lines.Add("  closeOnSuccess?: boolean;");
        lines.Add("}");
        lines.Add("");
        lines.Add($"export interface {spec.Pascal}FormDialogController {{");
        lines.Add("  readonly open: boolean;");
        lines.Add($"  readonly refusalCode: {spec.Pascal}RefusalCode | null;");
        lines.Add("  readonly refusalCopy: string | null;");
        lines.Add("  readonly problem: unknown;");
        lines.Add("  readonly fieldErrors: Record<string, string>;");
        lines.Add("  readonly errors: Record<string, string>;");
        lines.Add("  readonly isSubmitting: boolean;");
        lines.Add("  readonly isDirty: boolean;");
        lines.Add("  openDialog: () => void;");
        lines.Add("  closeDialog: () => void;");
        lines.Add($"  submit: (eventOrValues?: Event | Partial<{spec.Pascal}FormValues>) => Promise<void>;");
        lines.Add("  reset: () => void;");

        if (!isSettings)
        {
            lines.Add("  leadsToHref: (extraParams?: Record<string, unknown>) => string | undefined;");
        }

        lines.Add("}");
        lines.Add("");
        lines.Add($"export function create{spec.Pascal}FormDialog(");
        lines.Add("  queryClient: QueryClient,");
        lines.Add($"  options?: Create{spec.Pascal}FormDialogOptions,");
        lines.Add(") {");
        lines.Add("  let dialogOpen = $state(false);");
        lines.Add($"  const controller = create{spec.Pascal}Form(queryClient, {{");
        lines.Add("    ...options,");
        lines.Add("    onSuccess: async (result: unknown) => {");
        lines.Add("      await options?.onSuccess?.(result);");
        lines.Add("      if (options?.closeOnSuccess !== false) {");
        lines.Add("        dialogOpen = false;");
        lines.Add("      }");
        lines.Add("    },");
        lines.Add("  });");
        lines.Add("");
        lines.Add("  function openDialog(): void {");
        lines.Add("    controller.reset();");
        lines.Add("    dialogOpen = true;");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  function closeDialog(): void {");
        lines.Add("    if (!controller.isSubmitting) {");
        lines.Add("      dialogOpen = false;");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("");
        lines.Add($"  async function submit(eventOrValues?: Event | Partial<{spec.Pascal}FormValues>): Promise<void> {{");
        lines.Add("    await controller.submit(eventOrValues);");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  function reset(): void {");
        lines.Add("    controller.reset();");
        lines.Add("  }");
        lines.Add("");
        lines.Add("  return {");
        lines.Add("    form: controller.form,");
        lines.Add("    mutation: controller.mutation,");
        lines.Add("    get open() {");
        lines.Add("      return dialogOpen;");
        lines.Add("    },");
        lines.Add("    get refusalCode() {");
        lines.Add("      return controller.refusalCode;");
        lines.Add("    },");
        lines.Add("    get refusalCopy() {");
        lines.Add("      return controller.refusalCopy;");
        lines.Add("    },");
        lines.Add("    get problem() {");
        lines.Add("      return controller.problem;");
        lines.Add("    },");
        lines.Add("    get fieldErrors() {");
        lines.Add("      return controller.fieldErrors;");
        lines.Add("    },");
        lines.Add("    get errors() {");
        lines.Add("      return controller.errors;");
        lines.Add("    },");
        lines.Add("    get isSubmitting() {");
        lines.Add("      return controller.isSubmitting;");
        lines.Add("    },");
        lines.Add("    get isDirty() {");
        lines.Add("      return controller.isDirty;");
        lines.Add("    },");
        lines.Add("    openDialog,");
        lines.Add("    closeDialog,");
        lines.Add("    submit,");
        lines.Add("    reset,");

        if (!isSettings)
        {
            lines.Add("    leadsToHref: controller.leadsToHref,");
        }

        lines.Add("  };");
        lines.Add("}");
    }

    /// <summary>The shared RFC 7807 field-problem extraction and TanStack Form metadata binding helpers.</summary>
    private const string FieldProblemHelpers = """
        export function fieldErrorsFromProblem(problem: unknown): Record<string, string> {
          if (problem === null || typeof problem !== "object") {
            return {};
          }
          const record = problem as Record<string, unknown>;
          const result: Record<string, string> = {};
          const errors = record.errors;
          if (Array.isArray(errors)) {
            for (const entry of errors) {
              if (entry === null || typeof entry !== "object") {
                continue;
              }
              const item = entry as Record<string, unknown>;
              const rawField = typeof item.field === "string"
                ? item.field
                : typeof item.name === "string"
                  ? item.name
                  : typeof item.pointer === "string"
                    ? item.pointer.replace(/^#?\//, "").replace(/\//g, ".")
                    : "";
              const message = typeof item.detail === "string"
                ? item.detail
                : typeof item.message === "string"
                  ? item.message
                  : typeof item.reason === "string"
                    ? item.reason
                    : "";
              if (rawField.length > 0 && message.length > 0 && !(rawField in result)) {
                result[rawField] = message;
              }
            }
          } else if (errors !== null && typeof errors === "object") {
            for (const [key, value] of Object.entries(errors as Record<string, unknown>)) {
              if (typeof value === "string" && value.length > 0) {
                result[key] = value;
              } else if (Array.isArray(value)) {
                const first = value.find((entry): entry is string => typeof entry === "string" && entry.length > 0);
                if (first !== undefined) {
                  result[key] = first;
                }
              }
            }
          }
          if (typeof record.field === "string" && record.field.length > 0 && !(record.field in result)) {
            const text = typeof record.detail === "string"
              ? record.detail
              : typeof record.title === "string"
                ? record.title
                : "";
            if (text.length > 0) {
              result[record.field] = text;
            }
          }
          return result;
        }

        export function applyDefaultFieldProblems(
          form: { setFieldMeta?: (name: string, updater: (prev: Record<string, unknown>) => Record<string, unknown>) => void },
          problem: unknown,
        ): Record<string, string> {
          const mapped = fieldErrorsFromProblem(problem);
          if (typeof form.setFieldMeta === "function") {
            for (const [fieldName, message] of Object.entries(mapped)) {
              form.setFieldMeta(fieldName, (prev) => ({
                ...prev,
                errorMap: {
                  ...((prev.errorMap as Record<string, unknown> | undefined) ?? {}),
                  onSubmit: message,
                },
              }));
            }
          }
          return mapped;
        }
        """;

    /// <summary>
    ///     Structural Standard Schema v1 view matching <c>FormValues</c> so coerced or defaulted
    ///     Zod v4 field schemas (such as <c>z.coerce.bigint()</c> or <c>z.boolean().default(false)</c>)
    ///     satisfy <c>@tanstack/svelte-form</c>'s <c>StandardSchemaV1&lt;TFormData, unknown&gt;</c>
    ///     check against <c>defaultValues</c>.
    /// </summary>
    private const string StandardFormSchemaType = """
        export interface StandardFormSchema<T> {
          readonly "~standard": {
            readonly version: 1;
            readonly vendor: string;
            readonly validate: (
              value: unknown,
              options?: { readonly libraryOptions?: Record<string, unknown> | undefined } | undefined,
            ) =>
              | { readonly value: T; readonly issues?: undefined }
              | { readonly issues: readonly { readonly message: string; readonly path?: readonly (PropertyKey | { readonly key: PropertyKey })[] | undefined }[] }
              | Promise<
                  | { readonly value: T; readonly issues?: undefined }
                  | { readonly issues: readonly { readonly message: string; readonly path?: readonly (PropertyKey | { readonly key: PropertyKey })[] | undefined }[] }
                >;
            readonly types?: { readonly input: T; readonly output: T } | undefined;
          };
          parse: (input: unknown) => T;
        }
        """;

    /// <summary>The camelCase export base of one use-case name, such as submitExpense for submit-expense.</summary>
    /// <param name="name">The use-case name in kebab-case.</param>
    /// <returns>The camelCase base name.</returns>
    private static string CamelName(string name)
    {
        var pascal = SyncNaming.SanitizeConstName(name);

        return pascal.Length > 0 && pascal[0] != '_'
            ? char.ToLowerInvariant(pascal[0]) + pascal[1..]
            : pascal;
    }

    /// <summary>Sanitizes a route parameter name into a safe TypeScript identifier fragment.</summary>
    /// <param name="parameter">The raw route parameter name.</param>
    /// <returns>A valid identifier fragment.</returns>
    private static string SanitizeTsParam(string parameter)
    {
        var built = new StringBuilder(parameter.Length);

        foreach (var ch in parameter)
        {
            built.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        }

        return built.Length == 0 ? "param" : built.ToString();
    }

    /// <summary>Escapes fixed route text for a TypeScript template literal.</summary>
    /// <param name="text">The fixed route text.</param>
    /// <returns>The escaped template literal fragment.</returns>
    private static string EscapeTemplate(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal)
            .Replace("${", "\\${", StringComparison.Ordinal);
}

#pragma warning disable SA1402
/// <summary>Collects generated headless screen form controllers when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated headless screen form controllers when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScreenForms(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ScreenFormsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402

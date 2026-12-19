using System.Text.Json;
using LiteSpec.Cli.Model.Checks.Governance;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Screens;

/// <summary>
///     The generated record file each web frontend imports from its frame: the
///     use-case and screen ids of that frontend's own entry points, so a
///     mistyped mark fails the type check, and the <c>proves</c> helper a
///     browser test annotates with.
/// </summary>
/// <follows>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</follows>
static class FrontendRecords
{
    /// <summary>How long a single-line union may run before each id takes its own line.</summary>
    private const int MaxSingleLineLength = 120;

    /// <summary>
    ///     Writes <c>litespec-records.ts</c> into every Svelte frontend's
    ///     frame, returning the written (or drifted) paths relative to the root.
    /// </summary>
    /// <param name="model">The built project model holding the records and frontends.</param>
    /// <param name="check">When true, reports files that would change without writing to disk.</param>
    /// <returns>The written (or drifted) records file paths, relative to the project root.</returns>
    public static IReadOnlyList<string> Write(ProjectModel model, bool check = false)
    {
        var written = new List<string>();

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Platform is not "svelte")
            {
                continue;
            }

            var useCaseIds = UseCaseIds(model, frontend);
            var screenIds = ScreenIds(model, frontend);
            var path = Path.Combine(frontend.FrameRoot, "litespec-records.ts");
            var rendered = Render(
                useCaseIds,
                screenIds,
                ProofTargetIds(model, frontend),
                Facets(model, useCaseIds, screenIds));

            if (File.Exists(path) && File.ReadAllText(path) == rendered)
            {
                continue;
            }

            if (!check)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, rendered);
            }

            written.Add(PathText.Relative(model.Config.Root, path));
        }

        return written;
    }

    /// <summary>
    ///     The entry point one screen belongs to, derived from its identifier home:
    ///     <c>screen/&lt;entry-point&gt;.&lt;name&gt;</c>, so <c>screen/admin.home</c>
    ///     belongs to <c>entry-point/admin</c>. Null when the identifier names no home.
    /// </summary>
    /// <param name="screen">The screen record whose entry point is wanted.</param>
    /// <returns>The entry point identifier, or null when the screen identifier names no home.</returns>
    public static string? EntryPointOf(Record screen) =>
        Identifiers.TrySplit(screen.Id, out _, out var home, out _) && home is { Length: > 0 }
            ? $"{RecordTypes.EntryPoint}/{home}"
            : null;

    /// <summary>
    ///     The entry points one frontend serves: the entry points of the screens
    ///     it holds a route for, or every browser entry point when it holds none.
    /// </summary>
    /// <param name="model">The built project model holding the screens and entry points.</param>
    /// <param name="frontend">The frontend whose entry points are wanted.</param>
    /// <returns>The entry point ids the frontend serves, in discovery order.</returns>
    public static IReadOnlyList<string> EntryPointsOf(ProjectModel model, FrontendConfig frontend)
    {
        if (frontend.EntryPoint is { Length: > 0 } named)
        {
            return [named];
        }

        var own = model.Screens
            .Where(screen => screen.Frontend == frontend.Name && screen.ScreenId is not null)
            .Select(screen => screen.ScreenId!)
            .Where(id => model.ById.TryGetValue(id, out var record) && record.Type == RecordTypes.Screen)
            .Select(id => EntryPointOf(model.ById[id]))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (own.Count > 0)
        {
            return own;
        }

        return
        [
            .. model.Records
                .Where(record => record.Type == RecordTypes.EntryPoint && record.Field(RecordFields.Kind) == "browser")
                .Select(record => record.Id)
                .OrderBy(id => id, StringComparer.Ordinal),
        ];
    }

    /// <summary>Every use case reached through one of the frontend's entry points, sorted.</summary>
    /// <param name="model">The built project model holding the use cases.</param>
    /// <param name="frontend">The frontend whose reached use cases are wanted.</param>
    /// <returns>The reached use-case ids in ordinal order.</returns>
    public static IReadOnlyList<string> UseCaseIds(ProjectModel model, FrontendConfig frontend)
    {
        var entryPoints = new HashSet<string>(EntryPointsOf(model, frontend), StringComparer.Ordinal);

        return
        [
            .. model.Records
                .Where(record => record.Type == RecordTypes.UseCase
                    && record.Ids(RecordFields.Via).Any(entryPoints.Contains))
                .Select(record => record.Id)
                .OrderBy(id => id, StringComparer.Ordinal),
        ];
    }

    /// <summary>Every use case reached through a browser entry point, sorted (project-wide).</summary>
    /// <param name="model">The built project model holding the use cases.</param>
    /// <returns>Every use-case id reached through a browser entry point, in ordinal order.</returns>
    public static IReadOnlyList<string> UseCaseIds(ProjectModel model) =>
    [
        .. model.Records
            .Where(record => record.Type == RecordTypes.UseCase && ReachedThroughBrowser(model, record))
            .Select(record => record.Id)
            .OrderBy(id => id, StringComparer.Ordinal),
    ];

    /// <summary>Every screen of one of the frontend's entry points, sorted.</summary>
    /// <param name="model">The built project model holding the screens.</param>
    /// <param name="frontend">The frontend whose screens are wanted.</param>
    /// <returns>The screen ids of the frontend entry points, in ordinal order.</returns>
    public static IReadOnlyList<string> ScreenIds(ProjectModel model, FrontendConfig frontend)
    {
        var entryPoints = new HashSet<string>(EntryPointsOf(model, frontend), StringComparer.Ordinal);

        return
        [
            .. model.Records
                .Where(record => record.Type == RecordTypes.Screen
                    && EntryPointOf(record) is { } point && entryPoints.Contains(point))
                .Select(record => record.Id)
                .OrderBy(id => id, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    ///     Every record id a browser test may prove, scoped to the entry point and modules
    ///     reachable by the frontend, and every LiteSpec frontend provision, sorted.
    /// </summary>
    /// <param name="model">The built project model holding the records and provisions.</param>
    /// <param name="frontend">The frontend whose proof targets are wanted.</param>
    /// <returns>Every proof target id in ordinal order.</returns>
    public static IReadOnlyList<string> ProofTargetIds(ProjectModel model, FrontendConfig frontend)
    {
        var reach = FrontendReach.Build(model, frontend);

        return
        [
            .. model.Records
                .Where(record => record.Type is RecordTypes.Scenario or RecordTypes.Rule or RecordTypes.Requirement or RecordTypes.Decision
                    or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
                .Where(record => IsReachableProofTarget(model, record, reach))
                .Select(record => record.Id)
                .Concat(model.Provisions.Where(id =>
                    id.StartsWith("litespec/packs/svelte/", StringComparison.Ordinal)
                    || id.StartsWith("litespec/core/ui-", StringComparison.Ordinal)))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    ///     Every record id a browser test may prove, and every LiteSpec frontend provision, such as
    ///     the route suite's, sorted.
    /// </summary>
    /// <param name="model">The built project model holding the records and provisions.</param>
    /// <returns>Every proof target id in ordinal order.</returns>
    public static IReadOnlyList<string> ProofTargetIds(ProjectModel model) =>
    [
        .. model.Records
            .Where(record => record.Type is RecordTypes.Scenario or RecordTypes.Rule or RecordTypes.Requirement or RecordTypes.Decision
                or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
            .Select(record => record.Id)
            .Concat(model.Provisions.Where(id =>
                id.StartsWith("litespec/packs/svelte/", StringComparison.Ordinal)
                || id.StartsWith("litespec/core/ui-", StringComparison.Ordinal)))
            .OrderBy(id => id, StringComparer.Ordinal),
    ];

    /// <summary>Renders the records file for one frontend.</summary>
    /// <param name="useCaseIds">The use-case ids for the UseCaseId union.</param>
    /// <param name="screenIds">The screen ids for the ScreenId union.</param>
    /// <param name="proofTargetIds">The proof target ids for the ProofTargetId union.</param>
    /// <param name="facets">The per-record facet entries, or null for an empty map.</param>
    /// <returns>The records file text, ending with a newline.</returns>
    public static string Render(
        IReadOnlyList<string> useCaseIds,
        IReadOnlyList<string> screenIds,
        IReadOnlyList<string> proofTargetIds,
        IReadOnlyList<FrontendFacetEntry>? facets = null)
    {
        var lines = new List<string>
        {
            "// This file is generated by litespec model render. Do not edit it by hand.",
        };

        lines.AddRange(Union("UseCaseId", useCaseIds));
        lines.AddRange(Union("ScreenId", screenIds));
        lines.AddRange(Union("ProofTargetId", proofTargetIds));
        lines.Add("export interface LiteSpecMark { readonly implements: UseCaseId | ScreenId }");
        lines.AddRange(FacetsInterface(facets ?? []));
        lines.Add("export interface LiteSpecFacetedMark<Id extends keyof LiteSpecFacets> { readonly implements: Id; readonly facet: LiteSpecFacets[Id]; }");
        lines.Add("export type ProofPlane = \"domain\" | \"integration\" | \"http\" | \"live\";");
        lines.Add("export function proves(id: ProofTargetId, plane?: ProofPlane): { annotation: [{ type: \"proves\"; description: ProofTargetId | `${ProofTargetId}#${ProofPlane}` }] } {");
        lines.Add("  return { annotation: [{ type: \"proves\", description: plane ? `${id}#${plane}` : id }] };");
        lines.Add("}");
        lines.Add("export function screen(id: ScreenId): { type: \"screen\"; description: ScreenId } {");
        lines.Add("  return { type: \"screen\", description: id };");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>One per-record facet map entry.</summary>
    /// <param name="Id">The record id.</param>
    /// <param name="FacetUnion">The TypeScript union of allowed facet values.</param>
    public sealed record FrontendFacetEntry(string Id, string FacetUnion);

    /// <summary>Builds the per-record facet entries for the frontend's use cases and screens.</summary>
    /// <param name="model">The built project model holding the records.</param>
    /// <param name="useCaseIds">The use-case ids in the frontend scope.</param>
    /// <param name="screenIds">The screen ids in the frontend scope.</param>
    /// <returns>The facet entries in ordinal record-id order.</returns>
    private static List<FrontendFacetEntry> Facets(
        ProjectModel model,
        IReadOnlyList<string> useCaseIds,
        IReadOnlyList<string> screenIds)
    {
        var entries = new List<FrontendFacetEntry>(useCaseIds.Count + screenIds.Count);

        foreach (var id in useCaseIds)
        {
            var kind = model.ById.TryGetValue(id, out var record) ? record.Field(RecordFields.Kind) : null;
            var facetUnion = string.Equals(kind, "query", StringComparison.Ordinal)
                ? "\"query\" | \"form\" | \"refusal-handler\""
                : "\"mutation\" | \"form\" | \"refusal-handler\"";
            entries.Add(new FrontendFacetEntry(id, facetUnion));
        }

        foreach (var id in screenIds)
        {
            entries.Add(new FrontendFacetEntry(id, "\"route\" | \"cell\" | \"permission-gate\" | \"prefetch\""));
        }

        return entries;
    }

    /// <summary>Renders the <c>LiteSpecFacets</c> mapped interface.</summary>
    /// <param name="facets">The per-record facet entries.</param>
    /// <returns>The interface declaration lines.</returns>
    private static List<string> FacetsInterface(IReadOnlyList<FrontendFacetEntry> facets)
    {
        if (facets.Count == 0)
        {
            return ["export interface LiteSpecFacets {}"];
        }

        var lines = new List<string> { "export interface LiteSpecFacets {" };

        foreach (var entry in facets)
        {
            lines.Add($"  \"{entry.Id}\": {entry.FacetUnion};");
        }

        lines.Add("}");
        return lines;
    }

    /// <summary>The reachability index computed for one frontend.</summary>
    private sealed class FrontendReach
    {
        /// <summary>Gets the entry point identifiers served by the frontend.</summary>
        public required HashSet<string> EntryPoints { get; init; }
        /// <summary>Gets the screen records served by the frontend.</summary>
        public required List<Record> Screens { get; init; }
        /// <summary>Gets the use case identifiers reached or offered by the frontend.</summary>
        public required HashSet<string> UseCases { get; init; }
        /// <summary>Gets the module names reachable through the frontend's use cases.</summary>
        public required HashSet<string> Modules { get; init; }
        /// <summary>Gets the requirements directly fulfilled by the frontend's entry points, screens, or use cases.</summary>
        public required HashSet<string> DirectRequirements { get; init; }
        /// <summary>Gets the owning modules linked to each feature name.</summary>
        public required Dictionary<string, HashSet<string>> FeatureModules { get; init; }
        /// <summary>Gets the owning modules of use cases fulfilling each requirement.</summary>
        public required Dictionary<string, HashSet<string>> RequirementUseCaseModules { get; init; }
        /// <summary>Gets the decisions followed by code files inside the frontend root.</summary>
        public required HashSet<string> FrontendFollowedDecisions { get; init; }
        /// <summary>Gets the record identifiers cited in steps of reachable use cases.</summary>
        public required HashSet<string> CitedByReachableUseCases { get; init; }

        /// <summary>Computes the frontend's reachable entry points, screens, use cases, modules, and linked targets.</summary>
        /// <param name="model">The built project model.</param>
        /// <param name="frontend">The frontend under scope.</param>
        /// <returns>The computed reachability index.</returns>
        public static FrontendReach Build(ProjectModel model, FrontendConfig frontend)
        {
            var entryPoints = new HashSet<string>(EntryPointsOf(model, frontend), StringComparer.Ordinal);
            var screens = model.RecordsOfType(RecordTypes.Screen)
                .Where(screen => EntryPointOf(screen) is { } point && entryPoints.Contains(point))
                .ToList();
            var useCases = new HashSet<string>(UseCaseIds(model, frontend), StringComparer.Ordinal);

            foreach (var screen in screens)
            {
                foreach (var offered in screen.Ids(RecordFields.Offers))
                {
                    if (model.ById.TryGetValue(offered, out var record) && record.Type == RecordTypes.UseCase)
                    {
                        useCases.Add(offered);
                    }
                }
            }

            var modules = new HashSet<string>(StringComparer.Ordinal);

            foreach (var useCaseId in useCases)
            {
                if (model.ById.TryGetValue(useCaseId, out var useCase)
                    && ModuleOfRecord(model, useCase) is { } module)
                {
                    modules.Add(module);
                }
                else if (IdHome(useCaseId) is { } home)
                {
                    modules.Add(home);
                }
            }

            var directRequirements = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entryId in entryPoints)
            {
                if (model.ById.TryGetValue(entryId, out var entry))
                {
                    directRequirements.UnionWith(entry.ServedFulfills());
                }
            }

            foreach (var screen in screens)
            {
                directRequirements.UnionWith(screen.Ids(RecordFields.Fulfills));
            }

            var citedByReachableUseCases = new HashSet<string>(StringComparer.Ordinal);

            foreach (var useCaseId in useCases)
            {
                if (!model.ById.TryGetValue(useCaseId, out var useCase))
                {
                    continue;
                }

                directRequirements.UnionWith(useCase.Ids(RecordFields.Fulfills));
                citedByReachableUseCases.UnionWith(useCase.AppliedCitations());
            }

            var featureModules = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var requirementUseCaseModules = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            foreach (var feature in model.RecordsOfType(RecordTypes.Feature))
            {
                if (feature.Module is { Length: > 0 } featureModule
                    && IdName(feature.Id) is { } featureName)
                {
                    AddToSetMap(featureModules, featureName, featureModule);
                }
            }

            foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
            {
                if (ModuleOfRecord(model, useCase) is not { } module)
                {
                    continue;
                }

                foreach (var reqId in useCase.Ids(RecordFields.Fulfills))
                {
                    AddToSetMap(requirementUseCaseModules, reqId, module);

                    if (reqId.StartsWith(RecordTypes.Requirement + "/", StringComparison.Ordinal)
                        && IdHome(reqId) is { } featureName)
                    {
                        AddToSetMap(featureModules, featureName, module);
                    }
                }
            }

            var frontendFollowedDecisions = new HashSet<string>(StringComparer.Ordinal);
            var frontendRel = PathText.Relative(model.Config.Root, frontend.Path).TrimEnd('/');
            var frontendRelPrefix = frontendRel.Length > 0 ? frontendRel + "/" : "";
            var frontendAbsPrefix = frontend.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            foreach (var link in model.Follows)
            {
                if (link.To.StartsWith(RecordTypes.Decision + "/", StringComparison.Ordinal)
                    && frontendRelPrefix.Length > 0
                    && link.Path.Replace('\\', '/').StartsWith(frontendRelPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    frontendFollowedDecisions.Add(link.To);
                }
            }

            foreach (var element in model.Code.Elements)
            {
                if (!element.File.StartsWith(frontendAbsPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var mark in element.Marks)
                {
                    if (mark.Verb == MarkVerb.Follows
                        && mark.RecordId.StartsWith(RecordTypes.Decision + "/", StringComparison.Ordinal))
                    {
                        frontendFollowedDecisions.Add(mark.RecordId);
                    }
                }
            }

            return new FrontendReach
            {
                EntryPoints = entryPoints,
                Screens = screens,
                UseCases = useCases,
                Modules = modules,
                DirectRequirements = directRequirements,
                FeatureModules = featureModules,
                RequirementUseCaseModules = requirementUseCaseModules,
                FrontendFollowedDecisions = frontendFollowedDecisions,
                CitedByReachableUseCases = citedByReachableUseCases,
            };
        }
    }

    /// <summary>Tests whether a candidate proof-target record is reachable by the frontend.</summary>
    /// <param name="model">The built project model holding all records.</param>
    /// <param name="record">The candidate proof-target record.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when browser tests for this frontend may prove the record.</returns>
    private static bool IsReachableProofTarget(ProjectModel model, Record record, FrontendReach reach) =>
        record.Type switch
        {
            RecordTypes.Scenario => IsReachableScenario(model, record, reach),
            RecordTypes.Rule => IsReachableRule(model, record, reach),
            RecordTypes.Requirement => IsReachableRequirement(record, reach),
            RecordTypes.Decision => IsReachableDecision(model, record, reach),
            RecordTypes.ExternalSystem => IsReachableExternalSystem(model, record, reach),
            RecordTypes.IntegrationEvent => IsReachableIntegrationEvent(model, record, reach),
            _ => false,
        };

    /// <summary>Tests whether a scenario belongs to a reachable use case or module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scenario">The scenario record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the scenario belongs to a reachable use case or module.</returns>
    private static bool IsReachableScenario(ProjectModel model, Record scenario, FrontendReach reach)
    {
        if (scenario.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        Record? parent = null;

        if (scenario.PageId is { } pageId
            && model.ById.TryGetValue(pageId, out var page)
            && page.Type == RecordTypes.UseCase)
        {
            parent = page;
        }
        else if (IdHome(scenario.Id) is { } home)
        {
            parent = ModelBuilder.UseCaseOf(model, home);
        }

        if (parent is null)
        {
            return false;
        }

        return reach.UseCases.Contains(parent.Id)
            || (ModuleOfRecord(model, parent) is { } parentModule && reach.Modules.Contains(parentModule));
    }

    /// <summary>Tests whether a rule belongs to a reachable module, aggregate, or use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="rule">The rule record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the rule belongs to a reachable module, aggregate, or use case.</returns>
    private static bool IsReachableRule(ProjectModel model, Record rule, FrontendReach reach)
    {
        if (rule.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        if (ModuleOfRecord(model, rule) is { } inferred && reach.Modules.Contains(inferred))
        {
            return true;
        }

        foreach (var governedId in rule.Ids(RecordFields.Governs))
        {
            var baseId = Identifiers.BaseId(governedId);

            if (reach.UseCases.Contains(baseId))
            {
                return true;
            }

            if (model.ById.TryGetValue(baseId, out var governed)
                && ModuleOfRecord(model, governed) is { } governedModule
                && reach.Modules.Contains(governedModule))
            {
                return true;
            }
        }

        return reach.CitedByReachableUseCases.Contains(rule.Id);
    }

    /// <summary>Tests whether a requirement is reached by the frontend's screens, modules, or UI checks.</summary>
    /// <param name="requirement">The requirement record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the requirement is reached by the frontend.</returns>
    private static bool IsReachableRequirement(Record requirement, FrontendReach reach)
    {
        if (reach.DirectRequirements.Contains(requirement.Id))
        {
            return true;
        }

        if (requirement.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        if (IdHome(requirement.Id) is { } featureHome
            && reach.FeatureModules.TryGetValue(featureHome, out var featureModules)
            && featureModules.Count > 0)
        {
            return featureModules.Any(reach.Modules.Contains);
        }

        if (reach.RequirementUseCaseModules.TryGetValue(requirement.Id, out var useCaseModules)
            && useCaseModules.Count > 0)
        {
            return useCaseModules.Any(reach.Modules.Contains);
        }

        return IsFrontendRequirement(requirement);
    }

    /// <summary>Tests whether a decision is module-scoped to a reachable module or is a product-level frontend/UI decision.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="decision">The decision record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the decision is scoped to a reachable module or frontend UI.</returns>
    private static bool IsReachableDecision(ProjectModel model, Record decision, FrontendReach reach)
    {
        if (decision.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        if (DecisionChecks.HomeModuleOf(model, decision.File) is { Length: > 0 } homeModule)
        {
            return reach.Modules.Contains(homeModule);
        }

        if (reach.FrontendFollowedDecisions.Contains(decision.Id))
        {
            return true;
        }

        if (decision.Objects(RecordFields.Admits).Any(entry =>
            entry.TryGetProperty("package", out var package)
            && package.ValueKind == JsonValueKind.String
            && (package.GetString() ?? "").StartsWith("npm:", StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (var targetId in decision.Ids(RecordFields.BasedOn).Concat(decision.Ids("decides")))
        {
            var baseId = Identifiers.BaseId(targetId);

            if (reach.EntryPoints.Contains(baseId)
                || reach.Screens.Any(screen => string.Equals(screen.Id, baseId, StringComparison.Ordinal)))
            {
                return true;
            }

            if (model.ById.TryGetValue(baseId, out var target)
                && target.Type == RecordTypes.Requirement
                && (reach.DirectRequirements.Contains(target.Id) || IsUiRequirementId(target.Id)))
            {
                return true;
            }
        }

        if (IdName(decision.Id) is { } name)
        {
            var segments = name.Split('-', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => segment is "ui" or "frontend" or "svelte" or "browser"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tests whether an external system belongs to or is called by a reachable module or use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="system">The external system record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the external system is reachable by the frontend.</returns>
    private static bool IsReachableExternalSystem(ProjectModel model, Record system, FrontendReach reach)
    {
        if (system.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        foreach (var holder in model.RecordsOfType(RecordTypes.UseCase)
            .Concat(model.RecordsOfType(RecordTypes.Reaction))
            .Concat(model.RecordsOfType(RecordTypes.Job)))
        {
            var calls = holder.EdgeIds(RecordFields.Calls).Concat(holder.EdgeIds(RecordFields.Sends));

            if (!calls.Any(target => string.Equals(Identifiers.BaseId(target), system.Id, StringComparison.Ordinal)))
            {
                continue;
            }

            if (reach.UseCases.Contains(holder.Id)
                || (ModuleOfRecord(model, holder) is { } holderModule && reach.Modules.Contains(holderModule)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tests whether an integration event belongs to or translates an event of a reachable module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="integrationEvent">The integration event record to test.</param>
    /// <param name="reach">The computed frontend reachability index.</param>
    /// <returns>True when the integration event is reachable by the frontend.</returns>
    private static bool IsReachableIntegrationEvent(ProjectModel model, Record integrationEvent, FrontendReach reach)
    {
        if (integrationEvent.Module is { Length: > 0 } module)
        {
            return reach.Modules.Contains(module);
        }

        if (integrationEvent.Field(RecordFields.Translates) is { Length: > 0 } translated
            && model.ById.TryGetValue(Identifiers.BaseId(translated), out var sourceEvent)
            && ModuleOfRecord(model, sourceEvent) is { } eventModule
            && reach.Modules.Contains(eventModule))
        {
            return true;
        }

        foreach (var holder in model.RecordsOfType(RecordTypes.UseCase)
            .Concat(model.RecordsOfType(RecordTypes.Reaction))
            .Concat(model.RecordsOfType(RecordTypes.Job)))
        {
            var edges = holder.EdgeIds(RecordFields.Sends)
                .Concat(holder.Ids(RecordFields.Raises))
                .Concat(holder.Ids(RecordFields.Receives))
                .Concat(holder.Ids("subscribes"));

            if (!edges.Any(target => string.Equals(Identifiers.BaseId(target), integrationEvent.Id, StringComparison.Ordinal)))
            {
                continue;
            }

            if (reach.UseCases.Contains(holder.Id)
                || (ModuleOfRecord(model, holder) is { } holderModule && reach.Modules.Contains(holderModule)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves the owning module name of a record from its folder or identifier structure.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record whose module is wanted.</param>
    /// <returns>The owning module name, or null when product-scoped.</returns>
    private static string? ModuleOfRecord(ProjectModel model, Record record)
    {
        if (record.Module is { Length: > 0 })
        {
            return record.Module;
        }

        if (record.Type == RecordTypes.Module)
        {
            return IdName(record.Id);
        }

        if (record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job
            or RecordTypes.Notification or RecordTypes.Setting or RecordTypes.Aggregate)
        {
            return IdHome(record.Id);
        }

        if (record.Type == RecordTypes.DomainEvent && IdHome(record.Id) is { } eventHome)
        {
            var aggregate = FindAggregateByName(model, eventHome);
            return aggregate is null ? null : ModuleOfRecord(model, aggregate);
        }

        if (record.Type == RecordTypes.Rule && IdHome(record.Id) is { } ruleHome)
        {
            if (model.ById.ContainsKey($"{RecordTypes.Module}/{ruleHome}"))
            {
                return ruleHome;
            }

            var aggregate = FindAggregateByName(model, ruleHome);
            return aggregate is null ? null : ModuleOfRecord(model, aggregate);
        }

        if (record.Type is RecordTypes.Result or RecordTypes.Scenario)
        {
            if (record.PageId is { } pageId && model.ById.TryGetValue(pageId, out var page))
            {
                return ModuleOfRecord(model, page);
            }

            if (IdHome(record.Id) is { } ucHome && ModelBuilder.UseCaseOf(model, ucHome) is { } useCase)
            {
                return ModuleOfRecord(model, useCase);
            }
        }

        return null;
    }

    /// <summary>Finds an aggregate record by its name segment.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="aggregateName">The aggregate name segment.</param>
    /// <returns>The matching aggregate record, or null when absent.</returns>
    private static Record? FindAggregateByName(ProjectModel model, string aggregateName) =>
        model.RecordsOfType(RecordTypes.Aggregate).FirstOrDefault(candidate =>
            string.Equals(IdName(candidate.Id), aggregateName, StringComparison.Ordinal));

    /// <summary>Returns the home segment of a dotted record identifier.</summary>
    /// <param name="id">The record identifier.</param>
    /// <returns>The home segment, or null when absent.</returns>
    private static string? IdHome(string id) =>
        Identifiers.TrySplit(id, out _, out var home, out _) && home is { Length: > 0 } ? home : null;

    /// <summary>Returns the name segment of a record identifier.</summary>
    /// <param name="id">The record identifier.</param>
    /// <returns>The name segment, or null when absent.</returns>
    private static string? IdName(string id) =>
        Identifiers.TrySplit(id, out _, out _, out var name) && name.Length > 0 ? name : null;

    /// <summary>Tests whether a requirement is a product-level UI or route-suite requirement.</summary>
    /// <param name="requirement">The requirement record to test.</param>
    /// <returns>True when the requirement is UI or frontend checked.</returns>
    private static bool IsFrontendRequirement(Record requirement) =>
        IsUiRequirementId(requirement.Id)
        || requirement.Field(RecordFields.Check) is "route-suite" or "token-limits";

    /// <summary>Tests whether an identifier names a UI requirement.</summary>
    /// <param name="id">The requirement identifier.</param>
    /// <returns>True when the identifier starts with <c>requirement/ui-</c>.</returns>
    private static bool IsUiRequirementId(string id) =>
        id.StartsWith($"{RecordTypes.Requirement}/ui-", StringComparison.Ordinal);

    /// <summary>Adds a value to a string-keyed set map.</summary>
    /// <param name="map">The target dictionary.</param>
    /// <param name="key">The dictionary key.</param>
    /// <param name="value">The value to add to the key's set.</param>
    private static void AddToSetMap(Dictionary<string, HashSet<string>> map, string key, string value)
    {
        if (!map.TryGetValue(key, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            map[key] = set;
        }

        set.Add(value);
    }

    /// <summary>Renders one exported union type from a set of ids.</summary>
    /// <param name="name">The exported type name.</param>
    /// <param name="ids">The ids forming the union members.</param>
    /// <returns>The union declaration lines, wrapped when the single-line form runs long.</returns>
    private static List<string> Union(string name, IReadOnlyList<string> ids)
    {
        if (ids.Count == 0)
        {
            return [$"export type {name} = never;"];
        }

        var single = $"export type {name} = {string.Join(" | ", ids.Select(id => $"\"{id}\""))};";

        if (single.Length <= MaxSingleLineLength)
        {
            return [single];
        }

        var lines = new List<string> { $"export type {name} =" };

        for (var index = 0; index < ids.Count; index++)
        {
            lines.Add(index + 1 < ids.Count ? $"  | \"{ids[index]}\"" : $"  | \"{ids[index]}\";");
        }

        return lines;
    }

    /// <summary>Tests whether a record is reached through a browser entry point.</summary>
    /// <param name="model">The built project model holding the entry points.</param>
    /// <param name="record">The record whose via ids are tested.</param>
    /// <returns>True when one via id names a browser entry point.</returns>
    private static bool ReachedThroughBrowser(ProjectModel model, Record record) =>
        record.Ids(RecordFields.Via).Any(id =>
            model.ById.TryGetValue(id, out var point)
            && point.Type == RecordTypes.EntryPoint
            && point.Field(RecordFields.Kind) == "browser");
}

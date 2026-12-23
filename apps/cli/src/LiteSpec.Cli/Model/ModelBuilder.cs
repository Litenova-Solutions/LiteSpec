using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Cache;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Readers.Measures;
using LiteSpec.Cli.Model.Readers.Seeds;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model;

/// <summary>
///     Builds the project model: reads records, code, screens, tests, the test run,
///     and measured-check results, then computes the implements,
///     calls and proves links and the proof states.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
static partial class ModelBuilder
{
    /// <summary>The empty raw fields a cached record with no written fields loads with.</summary>
    private static readonly JsonElement EmptyRaw = JsonElement.Parse("{}");

    /// <summary>The timings recorded for each built model, keyed by the model itself so no model field carries them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ModelTimings> TimingStore = new();

    /// <summary>The version 2 frontend facts of each built model, keyed by the model itself so no model field carries them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FrontendCodingFacts> FrontendFactsStore = new();

    /// <summary>The changed-file scope of one built model, keyed by the model itself so no model field carries it.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, HashSet<string>> ChangedFilesStore = new();

    /// <summary>The affected-module scope computed for one built model, keyed by the model itself so no model field carries it.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, HashSet<string>> ScopedModulesStore = new();

    /// <summary>The model cache counters of one built model, keyed by the model itself so no model field carries them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ModelCacheStats> CacheStatsStore = new();

    /// <summary>The wall-clock milliseconds each part of loading and checking a project took, recorded only when the caller asks for timings.</summary>
    internal sealed class ModelTimings
    {
        /// <summary>Gets or sets the milliseconds loading the consumer configuration took.</summary>
        public long ConfigMs { get; internal set; }

        /// <summary>Gets or sets the milliseconds reading the records took.</summary>
        public long RecordsMs { get; internal set; }

        /// <summary>Gets or sets the milliseconds the backend reader took.</summary>
        public long BackendMs { get; internal set; }

        /// <summary>Gets or sets the milliseconds the frontend readers took.</summary>
        public long FrontendMs { get; internal set; }

        /// <summary>Gets or sets the milliseconds the remaining sequential readers took, excluding the concurrently running scenario reader and the model computations.</summary>
        public long OtherReadersMs { get; internal set; }

        /// <summary>Gets or sets the milliseconds the model computations after the readers took.</summary>
        public long ComputeMs { get; internal set; }

        /// <summary>Gets or sets the wall-clock milliseconds every check together took.</summary>
        public long ChecksMs { get; internal set; }

        /// <summary>Gets or sets the recorded wall-clock total milliseconds, or 0 when none was recorded.</summary>
        public long TotalMs { get; internal set; }

        /// <summary>Gets or sets the slowest individual checks by milliseconds, slowest first.</summary>
        public IReadOnlyList<CheckTiming> SlowestChecks { get; internal set; } = [];

        /// <summary>Gets the total milliseconds: the recorded wall-clock total, else the sum of the phases.</summary>
        public long Total => TotalMs > 0
            ? TotalMs
            : ConfigMs + RecordsMs + BackendMs + FrontendMs + OtherReadersMs + ComputeMs + ChecksMs;
    }

    /// <summary>One individual check and the wall-clock milliseconds it took.</summary>
    /// <param name="Name">The check's declaring type and method name.</param>
    /// <param name="Milliseconds">The wall-clock milliseconds the check took.</param>
    internal sealed record CheckTiming(string Name, long Milliseconds);

    /// <summary>The model cache counters one built model recorded while loading unchanged summaries and scoped findings from <c>.litespec/.cache/</c>.</summary>
    internal sealed class ModelCacheStats
    {
        /// <summary>Gets or sets the record-file summaries loaded unchanged from the cache instead of rewritten.</summary>
        public int RecordCacheHits { get; internal set; }

        /// <summary>Gets or sets the record input files the record reader parsed in this build; zero when the full record cache supplied every record without parsing.</summary>
        public int RecordsParsedFiles { get; internal set; }

        /// <summary>Gets or sets the record-file summaries written to the cache.</summary>
        public int RecordCacheWrites { get; internal set; }

        /// <summary>Gets or sets the syntax summaries loaded unchanged from the cache instead of rewritten.</summary>
        public int SyntaxCacheHits { get; internal set; }

        /// <summary>Gets or sets the syntax summaries written to the cache.</summary>
        public int SyntaxCacheWrites { get; internal set; }

        /// <summary>Gets or sets the scoped check findings loaded from the cache without re-running the checks.</summary>
        public int FindingsCacheHits { get; internal set; }

        /// <summary>Gets or sets the scoped check findings written to the cache.</summary>
        public int FindingsCacheWrites { get; internal set; }
    }

    /// <summary>The model cache counters recorded for one model, created empty on first read.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The model's recorded cache counters.</returns>
    internal static ModelCacheStats CacheStatsOf(ProjectModel model) =>
        CacheStatsStore.GetValue(model, static _ => new ModelCacheStats());

    /// <summary>The version 2 frontend facts one built model carries from its frontend reads to the frontend coding checks.</summary>
    /// <param name="TsConfigFlags">The parsed tsconfig strict flags keyed by frontend name.</param>
    /// <param name="Invalidations">The query invalidation calls the frontend readers found.</param>
    /// <param name="PrefetchCatches">The route loader prefetch calls the frontend readers found.</param>
    /// <param name="VitestTests">The Vitest unit and component tests the frontend readers found.</param>
    /// <param name="RefusalSwitches">The refusal handling switches the frontend readers found.</param>
    internal sealed record FrontendCodingFacts(
        IReadOnlyDictionary<string, TsConfigFlagsFact> TsConfigFlags,
        IReadOnlyList<InvalidationFact> Invalidations,
        IReadOnlyList<PrefetchFact> PrefetchCatches,
        IReadOnlyList<VitestTestFact> VitestTests,
        IReadOnlyList<RefusalSwitchFact> RefusalSwitches)
    {
        /// <summary>The empty facts of a model no frontend read fed.</summary>
        internal static readonly FrontendCodingFacts Empty = new(
            new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal), [], [], [], []);
    }

    /// <summary>The version 2 frontend facts recorded for one model, or the empty facts when no frontend read fed the model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The model's recorded frontend facts.</returns>
    internal static FrontendCodingFacts FrontendCodingFactsOf(ProjectModel model) =>
        FrontendFactsStore.TryGetValue(model, out var facts) ? facts : FrontendCodingFacts.Empty;

    /// <summary>The changed-file scope recorded for one model, or null when the check is not scoped to changed files.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rooted changed file paths, or null.</returns>
    internal static HashSet<string>? ChangedFilesOf(ProjectModel model) =>
        ChangedFilesStore.TryGetValue(model, out var files) ? files : null;

    /// <summary>Records the changed-file scope for one model so checks can report only findings that touch changed files without hiding cross-file evidence.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="files">The rooted changed file paths.</param>
    internal static void SetChangedFiles(ProjectModel model, HashSet<string> files)
    {
        ScopedModulesStore.Remove(model);
        ChangedFilesStore.AddOrUpdate(model, files);
    }

    /// <summary>Records the scoped modules of one model directly, for the scoped model view the checker runs.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scope">The affected and direct dependent module names.</param>
    internal static void SetScopedModules(ProjectModel model, HashSet<string> scope)
    {
        ScopedModulesStore.Remove(model);
        ScopedModulesStore.Add(model, scope);
    }

    /// <summary>
    ///     The modules a scoped check re-evaluates: the affected modules of the changed files
    ///     (or of the one module filter) plus every module whose records directly cite a record
    ///     of an affected module. Null when the model is scoped by neither a changed-file set
    ///     nor a module filter, so an unscoped check reads the whole model as before.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The affected and direct dependent module names, or null for an unscoped model.</returns>
    internal static HashSet<string>? ScopedModulesOf(ProjectModel model)
    {
        if (ScopedModulesStore.TryGetValue(model, out var stored))
        {
            return stored;
        }

        var changed = ChangedFilesOf(model);

        if (changed is null && model.OnlyModule is null)
        {
            return null;
        }

        return ScopedModulesStore.GetValue(model, _ => ComputeScopedModules(model, changed));
    }

    /// <summary>
    ///     Every record identifier one record cites through a contract link field: every field in
    ///     <see cref="RecordTypes.LinkTargets" /> and <see cref="RecordTypes.NestedLinkFields" />, read through
    ///     nested objects and arrays, plus the edge verbs read from <c>effects</c> entries and the citation
    ///     unions a flow or use case carries. A module citing an affected record through any of these fields
    ///     is a direct contract dependent of the affected module.
    /// </summary>
    /// <param name="record">The record whose contract citations are collected.</param>
    /// <returns>Every cited record identifier, in first-citation order.</returns>
    internal static IReadOnlyList<string> ContractTargetsOf(Record record)
    {
        var targets = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Visit(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    if (value.GetString() is { Length: > 0 } single)
                    {
                        var id = UseCaseQueries.UnwrapSelf(single);

                        if (seen.Add(id))
                        {
                            targets.Add(id);
                        }
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var entry in value.EnumerateArray())
                    {
                        Visit(entry);
                    }

                    break;
                case JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                    {
                        Visit(property.Value);
                    }

                    break;
            }
        }

        void Add(string id)
        {
            if (id.Length > 0 && seen.Add(id))
            {
                targets.Add(id);
            }
        }

        if (record.Raw.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in record.Raw.EnumerateObject())
            {
                if (RecordTypes.LinkTargets.ContainsKey(property.Name)
                    || RecordTypes.NestedLinkFields.Contains(property.Name)
                    || property.Name is RecordFields.Refusal or "provision")
                {
                    Visit(property.Value);
                }
            }
        }

        foreach (var verb in new[] { RecordFields.Runs, RecordFields.Sends, RecordFields.Calls, RecordFields.Queries, "commands" })
        {
            foreach (var id in record.EdgeIds(verb))
            {
                Add(id);
            }
        }

        foreach (var id in record.StepCitations())
        {
            Add(id);
        }

        foreach (var id in record.AppliedCitations())
        {
            Add(id);
        }

        foreach (var id in record.ServedFulfills())
        {
            Add(id);
        }

        return targets;
    }

    /// <summary>Computes the affected modules and their direct contract dependents for one scoped model.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="changed">The rooted changed file paths, or null when only a module filter scopes the check.</param>
    /// <returns>The affected and direct dependent module names.</returns>
    private static HashSet<string> ComputeScopedModules(ProjectModel model, HashSet<string>? changed)
    {
        var config = model.Config;
        var affected = new HashSet<string>(StringComparer.Ordinal);
        var affectedIds = new HashSet<string>(StringComparer.Ordinal);

        if (model.OnlyModule is { Length: > 0 } onlyModule)
        {
            affected.Add(onlyModule);
        }

        if (changed is not null)
        {
            foreach (var file in changed)
            {
                if (IsCacheFile(config, file))
                {
                    continue;
                }

                if (RecordPlacement.ModuleOf(file, config) is { Length: > 0 } recordModule)
                {
                    affected.Add(recordModule);
                }
                else if (SourceRoots.ModulePath(config, file) is { Length: > 0 } segments)
                {
                    affected.Add(segments[0]);
                }
            }
        }

        foreach (var record in model.Records)
        {
            if (record.Derived || record.Id.Length == 0)
            {
                continue;
            }

            var fileChanged = changed is not null
                && record.File.Length > 0
                && ContainsPath(changed, record.File);
            var moduleAffected = record.Module is { Length: > 0 } module && ContainsModule(affected, module);

            if (fileChanged || moduleAffected)
            {
                affectedIds.Add(record.Id);

                if (record.Module is { Length: > 0 } ownModule)
                {
                    affected.Add(ownModule);
                }

                if (record.File.Length > 0
                    && RecordPlacement.ModuleOf(record.File, config) is { Length: > 0 } fileModule)
                {
                    affected.Add(fileModule);
                }
            }
        }

        foreach (var record in model.Records)
        {
            if (record.Derived
                || record.Module is not { Length: > 0 } module
                || ContainsModule(affected, module))
            {
                continue;
            }

            if (ContractTargetsOf(record)
                .Concat(record.Ids(RecordFields.DependsOn))
                .Any(target => affectedIds.Contains(target) || affectedIds.Contains(Identifiers.BaseId(target))))
            {
                affected.Add(module);
            }
        }

        return affected;
    }

    /// <summary>
    ///     Whether the finding belongs to the scoped modules or their direct dependents: its
    ///     subject record's module, else its record file's module folder, else its code file's
    ///     module folder. A finding on a changed file itself always belongs. A finding no module
    ///     folder or subject record attributes to any module, such as one on the project file or
    ///     on the carried release manifest, belongs to every scope, so a scoped run reports the
    ///     same global findings a full run reports instead of dropping them silently.
    /// </summary>
    /// <param name="model">The built project model resolving the finding subject.</param>
    /// <param name="finding">The finding to test.</param>
    /// <param name="scope">The affected and direct dependent module names.</param>
    /// <returns>True when the finding sits in the scoped modules or on a changed file.</returns>
    internal static bool InScope(ProjectModel model, Finding finding, HashSet<string> scope)
    {
        var changed = ChangedFilesOf(model);
        Record? subject = null;

        if (finding.Subject is not null
            && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var found))
        {
            subject = found;
        }

        if (changed is not null)
        {
            if (finding.Path.Length > 0 && ContainsPath(changed, finding.Path))
            {
                return true;
            }

            if (subject is not null && subject.File.Length > 0 && ContainsPath(changed, subject.File))
            {
                return true;
            }
        }

        string? codeModule = null;

        if (finding.Path.Length > 0
            && SourceRoots.ModulePath(model.Config, finding.Path) is { Length: > 0 } segments)
        {
            codeModule = segments[0];
        }

        var module = subject?.Module
            ?? (finding.Path.Length > 0 ? RecordPlacement.ModuleOf(finding.Path, model.Config) : null)
            ?? codeModule;

        if (module is { Length: > 0 })
        {
            return ContainsModule(scope, module);
        }

        // No subject record and no module folder attributes the finding to any module: it is a
        // global finding (the project file, the carried manifest, a missing reader), so every
        // scope reports it exactly as a full run does.
        return true;
    }

    /// <summary>Whether any named module spells the same module as the candidate: case, hyphens and underscores ignored.</summary>
    /// <param name="modules">The module names to test.</param>
    /// <param name="module">The candidate module name.</param>
    /// <returns>True when one named module matches the candidate.</returns>
    private static bool ContainsModule(IEnumerable<string> modules, string module) =>
        modules.Any(candidate => ModelOptions.ModuleMatches(candidate, module));

    /// <summary>Whether the rooted paths hold the file, comparing full paths with case ignored.</summary>
    /// <param name="paths">The rooted paths.</param>
    /// <param name="file">The file path.</param>
    /// <returns>True when one rooted path equals the file.</returns>
    private static bool ContainsPath(IEnumerable<string> paths, string file)
    {
        var full = Path.GetFullPath(file);

        return paths.Any(path => string.Equals(Path.GetFullPath(path), full, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether the file sits in the model cache folder, whose own churn never scopes a check.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>True when the file sits under <c>.litespec/.cache/</c>.</returns>
    private static bool IsCacheFile(ConsumerConfig config, string file)
    {
        var relative = Path.GetRelativePath(config.Root, Path.GetFullPath(file)).Replace('\\', '/');

        return relative.Equals(".litespec/.cache", StringComparison.Ordinal)
            || relative.StartsWith(".litespec/.cache/", StringComparison.Ordinal);
    }

    /// <summary>
    ///     The scoped view of one model a scoped check reads: the records of the scoped modules, the
    ///     module-less records every module's checks consult as global context (glossary terms,
    ///     intent and governance records, entry points), the records the kept records cite so a
    ///     citation still resolves, every record sharing a file or a page with a kept record, and
    ///     the code, screen and test facts of the scoped modules. Untouched modules are not scanned
    ///     because their records and facts never enter the view; findings a kept context record
    ///     still raises are dropped by the scope filter afterwards.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scope">The affected and direct dependent module names.</param>
    /// <returns>The model view holding only the scoped facts.</returns>
    internal static ProjectModel ScopedModelOf(ProjectModel model, HashSet<string> scope)
    {
        var config = model.Config;
        var changed = ChangedFilesOf(model);
        var byId = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var record in model.Records.Where(record => record.Id.Length > 0))
        {
            byId.TryAdd(record.Id, record);
        }

        var targetsById = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var (id, record) in byId)
        {
            targetsById[id] = ContractTargetsOf(record);
        }

        var included = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0 || record.Derived)
            {
                continue;
            }

            var inScopeModule = (record.Module is { Length: > 0 } module && ContainsModule(scope, module))
                || (record.File.Length > 0
                    && RecordPlacement.ModuleOf(record.File, config) is { Length: > 0 } folder
                    && ContainsModule(scope, folder));
            var onChangedFile = changed is not null
                && record.File.Length > 0
                && ContainsPath(changed, record.File);

            // A record no module folder holds (a glossary term, an intent or governance record,
            // an entry point) is global context every module's checks consult, so the scoped
            // view always keeps it; its findings are global findings every scope reports.
            var moduleLess = record.Module is not { Length: > 0 };

            if (inScopeModule || onChangedFile || moduleLess)
            {
                included.Add(record.Id);
            }
        }

        // Close over the records the kept records cite, the page holding a kept entry, the entries
        // of a kept page, and every record sharing a kept record's file, until nothing new joins.
        while (true)
        {
            var includedFiles = new HashSet<string>(StringComparer.Ordinal);

            foreach (var record in model.Records)
            {
                if (included.Contains(record.Id) && record.File.Length > 0)
                {
                    includedFiles.Add(record.File);
                }
            }

            var grew = false;

            foreach (var id in included.ToList())
            {
                if (!byId.TryGetValue(id, out var holder))
                {
                    continue;
                }

                if (holder.PageId is { Length: > 0 } pageId && byId.ContainsKey(pageId) && included.Add(pageId))
                {
                    grew = true;
                }

                if (!targetsById.TryGetValue(id, out var targets))
                {
                    continue;
                }

                foreach (var target in targets)
                {
                    var key = byId.ContainsKey(target) ? target : Identifiers.BaseId(target);

                    if (byId.ContainsKey(key) && included.Add(key))
                    {
                        grew = true;
                    }
                }
            }

            foreach (var record in model.Records)
            {
                if (record.Id.Length == 0 || included.Contains(record.Id))
                {
                    continue;
                }

                var sameFile = record.File.Length > 0 && includedFiles.Contains(record.File);
                var samePage = record.PageId is { Length: > 0 } pageId && included.Contains(pageId);

                if ((sameFile || samePage) && included.Add(record.Id))
                {
                    grew = true;
                }
            }

            if (!grew)
            {
                break;
            }
        }

        bool IdKept(string? id) =>
            id is { Length: > 0 } && (included.Contains(id) || included.Contains(Identifiers.BaseId(id)));

        bool FileKept(string file)
        {
            if (file.Length == 0)
            {
                return false;
            }

            if (changed is not null && ContainsPath(changed, file))
            {
                return true;
            }

            if (RecordPlacement.ModuleOf(file, config) is { Length: > 0 } recordModule
                && ContainsModule(scope, recordModule))
            {
                return true;
            }

            return SourceRoots.ModulePath(config, file) is { Length: > 0 } segments
                && ContainsModule(scope, segments[0]);
        }

        var keptFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        List<T> Filter<T>(IEnumerable<T> items, Func<T, string?> fileOf, Func<T, bool> keep)
        {
            var kept = new List<T>();

            foreach (var item in items)
            {
                if (!keep(item))
                {
                    continue;
                }

                kept.Add(item);

                if (fileOf(item) is { Length: > 0 } file)
                {
                    keptFiles.Add(file);
                }
            }

            return kept;
        }

        var finalFiles = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (included.Contains(record.Id) && record.File.Length > 0)
            {
                finalFiles.Add(record.File);
            }
        }

        var scoped = new ProjectModel
        {
            Config = config,
            OnlyModule = model.OnlyModule,
            SyncFilterModule = model.SyncFilterModule,
            SyncDotnetOnly = model.SyncDotnetOnly,
            BackendSemantics = model.BackendSemantics,
            SemanticUnavailableReason = model.SemanticUnavailableReason,
            Provisions = model.Provisions,
            AppliedPages = model.AppliedPages,
            AppliedProvisions = model.AppliedProvisions,
            StepCalls = model.StepCalls,
            StepFacts = model.StepFacts,
            ProbeRoutes = model.ProbeRoutes,
            TestRun = model.TestRun,
            Ledger = model.Ledger,
        };

        foreach (var record in model.Records)
        {
            if (included.Contains(record.Id)
                || (record.Id.Length == 0 && record.File.Length > 0 && finalFiles.Contains(record.File)))
            {
                scoped.Records.Add(record);
            }
        }

        scoped.Bodies.AddRange(model.Bodies.Where(body =>
            (body.PageId is { Length: > 0 } pageId && included.Contains(pageId))
            || finalFiles.Contains(body.File)));
        scoped.Problems.AddRange(model.Problems.Where(problem => InScope(model, problem, scope)));

        var code = new CodeFacts { StageSubscribedDomainEvents = model.Code.StageSubscribedDomainEvents };
        code.KeyLiterals.UnionWith(model.Code.KeyLiterals);
        code.Elements.AddRange(Filter(model.Code.Elements, element => element.File,
            element => FileKept(element.File) || element.Marks.Any(mark => IdKept(mark.RecordId))));
        code.Handlers.AddRange(Filter(model.Code.Handlers, handler => handler.File,
            handler => FileKept(handler.File) || IdKept(handler.UseCaseId) || ContainsModule(scope, handler.Module)));
        code.Reactions.AddRange(Filter(model.Code.Reactions, reaction => reaction.File,
            reaction => FileKept(reaction.File) || IdKept(reaction.RecordId) || IdKept(reaction.UseCaseId)));
        code.Jobs.AddRange(Filter(model.Code.Jobs, job => job.File,
            job => FileKept(job.File) || IdKept(job.RecordId) || IdKept(job.UseCaseId)));
        code.Events.AddRange(Filter(model.Code.Events, codeEvent => codeEvent.File,
            codeEvent => FileKept(codeEvent.File) || IdKept(codeEvent.EventId)));
        code.OutboxDecisions.AddRange(Filter(model.Code.OutboxDecisions, decision => decision.File,
            decision => FileKept(decision.File)));
        code.EventProducers.AddRange(Filter(model.Code.EventProducers, producer => producer.File,
            producer => FileKept(producer.File)));
        code.Literals.AddRange(Filter(model.Code.Literals, literal => literal.File,
            literal => FileKept(literal.File)));
        code.StrayMarks.AddRange(Filter(model.Code.StrayMarks, stray => stray.File,
            stray => FileKept(stray.File) || stray.Marks.Any(mark => IdKept(mark.RecordId))));
        code.Seeds.AddRange(Filter(model.Code.Seeds, seed => seed.File,
            seed => FileKept(seed.File) || IdKept(seed.RecordId)));
        code.Comments.AddRange(Filter(model.Code.Comments, comment => comment.File,
            comment => FileKept(comment.File)));
        code.Endpoints.AddRange(Filter(model.Code.Endpoints, endpoint => endpoint.File,
            endpoint => FileKept(endpoint.File) || IdKept(endpoint.UseCaseId)));
        code.AggregateMethods.AddRange(Filter(model.Code.AggregateMethods, method => method.File,
            method => FileKept(method.File) || IdKept(method.Aggregate)));
        code.AuditActions.AddRange(Filter(model.Code.AuditActions, action => action.File,
            action => FileKept(action.File)));
        code.DomainTypes.AddRange(Filter(model.Code.DomainTypes, type => type.File,
            type => FileKept(type.File)));
        code.RepositoryImplementations.AddRange(Filter(model.Code.RepositoryImplementations, implementation => implementation.File,
            implementation => FileKept(implementation.File)));
        scoped.Code = code;

        var keptScreens = Filter(model.Screens, screen => screen.File,
            screen => FileKept(screen.File) || IdKept(screen.ScreenId) || screen.UseCases.Any(IdKept));
        scoped.Screens.AddRange(keptScreens);
        var screenFiles = keptScreens.Select(screen => screen.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        scoped.ScreenComments.AddRange(Filter(model.ScreenComments, comment => comment.File,
            comment => screenFiles.Contains(comment.File) || FileKept(comment.File)));
        var keptTests = Filter(model.Tests, test => test.File,
            test => FileKept(test.File) || test.Claims.Any(IdKept));
        scoped.Tests.AddRange(keptTests);
        var testFiles = keptTests.Select(test => test.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        scoped.TestComments.AddRange(Filter(model.TestComments, comment => comment.File,
            comment => testFiles.Contains(comment.File) || FileKept(comment.File)));
        scoped.BrowserTests.AddRange(Filter(model.BrowserTests, test => test.File,
            test => FileKept(test.File) || IdKept(test.Flow) || test.Proves.Any(IdKept)));

        scoped.Implements.AddRange(model.Implements.Where(link => IdKept(link.To)));
        scoped.Follows.AddRange(model.Follows.Where(link => IdKept(link.To)));
        scoped.Calls.AddRange(model.Calls.Where(link => IdKept(link.To)));
        scoped.Proves.AddRange(model.Proves.Where(link => IdKept(link.Claim) || IdKept(link.Scenario)));
        scoped.UnmatchedCalls.AddRange(model.UnmatchedCalls.Where(call => screenFiles.Contains(call.File)));

        foreach (var (id, completion) in model.Completion.Where(entry => IdKept(entry.Key)))
        {
            scoped.Completion[id] = completion;
        }

        foreach (var (id, states) in model.ReachableStates.Where(entry => IdKept(entry.Key)))
        {
            scoped.ReachableStates[id] = states;
        }

        foreach (var (id, citations) in model.FlowCitations.Where(entry => IdKept(entry.Key)))
        {
            scoped.FlowCitations[id] = citations;
        }

        foreach (var (id, refusals) in model.DerivedRefusals.Where(entry => IdKept(entry.Key)))
        {
            scoped.DerivedRefusals[id] = refusals;
        }

        foreach (var (id, captures) in model.Captures.Where(entry => IdKept(entry.Key)))
        {
            scoped.Captures[id] = captures;
        }

        foreach (var (id, state) in model.CaptureState.Where(entry => IdKept(entry.Key)))
        {
            scoped.CaptureState[id] = state;
        }

        foreach (var (id, parts) in model.Parts.Where(entry => IdKept(entry.Key)))
        {
            scoped.Parts[id] = parts;
        }

        foreach (var (owner, codes) in model.RefusalCodes)
        {
            scoped.RefusalCodes[owner] = new HashSet<string>(codes, StringComparer.Ordinal);
        }

        scoped.RefusalSets.AddRange(model.RefusalSets.Where(entry =>
            entry.Module.Length == 0 || ContainsModule(scope, entry.Module) || FileKept(entry.File)));
        scoped.Measures.AddRange(model.Measures);
        scoped.ExercisedSteps.UnionWith(model.ExercisedSteps);
        scoped.SourceTrees = model.SourceTrees
            .Where(entry => keptFiles.Contains(entry.Key) || FileKept(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

        var facts = FrontendCodingFactsOf(model);
        FrontendFactsStore.Add(scoped, new FrontendCodingFacts(
            facts.TsConfigFlags,
            [.. facts.Invalidations.Where(fact => FileKept(fact.File) || IdKept(fact.Command))],
            [.. facts.PrefetchCatches.Where(fact => FileKept(fact.File))],
            [.. facts.VitestTests.Where(fact => FileKept(fact.File) || fact.Proves.Any(IdKept))],
            [.. facts.RefusalSwitches.Where(fact => FileKept(fact.File) || IdKept(fact.UseCase))]));

        if (changed is not null)
        {
            SetChangedFiles(scoped, new HashSet<string>(changed, StringComparer.OrdinalIgnoreCase));
        }

        SetScopedModules(scoped, new HashSet<string>(scope, StringComparer.Ordinal));

        return scoped;
    }

    /// <summary>The cache key of one file: its path relative to the consumer root with forward slashes.</summary>
    /// <param name="consumerRoot">The consumer repository root.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>The relative cache key.</returns>
    private static string RelativeCacheKey(string consumerRoot, string file) =>
        Path.GetRelativePath(consumerRoot, Path.GetFullPath(file)).Replace('\\', '/');

    /// <summary>The timings recorded for one model, created empty on first read. Callers call this only when collecting timings, so a model built without timings never allocates a timings entry.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The model's recorded timings.</returns>
    internal static ModelTimings TimingsOf(ProjectModel model) =>
        TimingStore.GetValue(model, static _ => new ModelTimings());

    /// <summary>The whole milliseconds between two Stopwatch timestamps, or 0 when the first stamp is 0 because timings were not collected.</summary>
    /// <param name="from">The starting timestamp.</param>
    /// <param name="to">The ending timestamp.</param>
    /// <returns>The elapsed milliseconds.</returns>
    internal static long ElapsedMs(long from, long to) =>
        from == 0 ? 0 : (long)((to - from) * 1000.0 / Stopwatch.Frequency);

    /// <summary>Builds the model for the consumer, reading only one module's backend projects when one is named.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="onlyModule">The module the backend read is limited to, or null for every project.</param>
    /// <param name="collectTimings">Whether to record the wall-clock milliseconds each load phase took.</param>
    /// <param name="forSync">Whether to skip frontend, scenario, test-run, and proof-ledger readers unused by sync, plus the syntax-cache prime the one-shot backend read replaces.</param>
    /// <param name="noSemanticCompile">Whether to skip the in-process semantic compilation on the dotnet backend read.</param>
    /// <param name="changedFiles">The changed files of a scoped check, rooted or root-relative, or null for a full build. When given (and no single module or sync build is requested), the affected modules are computed from these paths before any backend source file parses, and only those modules' projects parse; a shared or root file in the set falls back to the full backend read.</param>
    /// <returns>The built project model.</returns>
    public static ProjectModel Build(ConsumerConfig config, string? onlyModule = null, bool collectTimings = false, bool forSync = false, bool noSemanticCompile = false, IReadOnlyCollection<string>? changedFiles = null)
    {
        var model = new ProjectModel
        {
            Config = config,
            OnlyModule = string.IsNullOrWhiteSpace(onlyModule) ? null : onlyModule,
        };

        // A scoped build records its changed files before any reader runs, so the
        // backend read below can limit parsing to the affected modules instead of
        // parsing every module and filtering afterwards.
        var scopedChangedFiles = changedFiles is not null && model.OnlyModule is null && !forSync
            ? NormaliseChangedFiles(config, changedFiles)
            : null;

        if (scopedChangedFiles is not null)
        {
            SetChangedFiles(model, scopedChangedFiles);
        }
        var timings = collectTimings ? TimingsOf(model) : null;
        var buildStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var backendMs = 0L;
        var otherMs = 0L;
        var computeMs = 0L;

        // The code and test readers need only the configuration, so they start
        // first and run beside the record read; their results join the model in
        // the same order as before. The backend reader reports its own phase;
        // the scenario reader has no phase and its time is not added to
        // otherReaders, so wall time that overlaps the concurrent reads is
        // never counted twice.
        var stacks = config.ReadsCode ? StackReaders.For(config, includeFrontends: !forSync) : null;

        // A scoped build computes its affected modules from the changed paths and
        // the records they cite before the backend read starts, so unaffected
        // modules' source files never parse. A shared or root changed file makes
        // the computation fall back to the full backend read.
        var scopedBackendModules = scopedChangedFiles is not null && stacks?.Backend is DotnetBackendReader
            ? ScopedBackendModules(config, model.OnlyModule, scopedChangedFiles)
            : null;

        // A one-shot sync build never reuses the primed trees after its single
        // backend read, and that read already parses beside the record read, so
        // priming first would hash and parse every backend file twice in one run.
        var primedSyntaxFiles = !forSync && stacks?.Backend is DotnetBackendReader
            ? PrimeSyntaxCache(config, onlyModule, model, scopedBackendModules)
            : new HashSet<string>(StringComparer.Ordinal);
        var backendRun = stacks is null
            ? null
            : WideStack.Start(() =>
            {
                var started = collectTimings ? Stopwatch.GetTimestamp() : 0;
                var backendRead = stacks.Backend is DotnetBackendReader
                    ? scopedBackendModules is not null
                        ? ReadScopedBackend(config, scopedBackendModules, noSemanticCompile)
                        : onlyModule is { Length: > 0 }
                            ? DotnetBackendReader.ReadForModule(config, onlyModule, includeSemantics: !forSync, noSemanticCompile: noSemanticCompile)
                            : forSync
                                ? DotnetBackendReader.ReadWithoutSemantics(config)
                                : DotnetBackendReader.ReadWithProblems(config, onParsed: null, onlyModule: null, includeSemantics: true, noSemanticCompile: noSemanticCompile)
                    : stacks.Backend.Read(config);
                backendMs = collectTimings ? ElapsedMs(started, Stopwatch.GetTimestamp()) : 0;

                return backendRead;
            });
        var scenarioRun = stacks is null || forSync
            ? null
            : WideStack.Start(() => stacks.Scenarios.Read(config));

        var recordsStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var recordInputFiles = RecordInputFiles(config);
        var recordEntries = RecordCacheEntries(config, recordInputFiles);
        var recordCacheKey = ModelCacheStore.CombineHashes(recordEntries);
        var recordsParsed = false;
        RecordRead read;

        if (TryLoadCachedRecordRead(config, recordEntries, recordCacheKey, out var cachedRead))
        {
            read = cachedRead;
            CacheStatsOf(model).RecordCacheHits += recordInputFiles.Count;
        }
        else
        {
            read = RecordReader.Read(config);
            recordsParsed = true;
            CacheStatsOf(model).RecordsParsedFiles = recordInputFiles.Count;
        }

        if (timings is not null)
        {
            timings.RecordsMs = ElapsedMs(recordsStart, Stopwatch.GetTimestamp());
        }

        model.Problems.AddRange(read.Problems);
        model.Problems.AddRange(config.Problems);
        model.Records.AddRange(read.Records);
        model.Bodies.AddRange(read.Bodies);
        model.Provisions = read.Provisions;
        var appliedStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var applied = AppliedSelectionOf(config, model.Problems);
        otherMs += collectTimings ? ElapsedMs(appliedStart, Stopwatch.GetTimestamp()) : 0;
        model.AppliedPages = applied.Pages;
        model.AppliedProvisions = applied.Provisions;

        // Without an Implementation or Proof claim no stack reader runs: the
        // project claims the record model alone, so code, screens, tests, test
        // runs, coverage and measure results stay unread and every finding
        // about them stays silent through the claim filter in the checker. The
        // proof ledger still loads, because it states hashes the next build compares.
        if (stacks is null || backendRun is null)
        {
            model.Code = new CodeFacts();
            if (!forSync)
            {
                var ledgerStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
                model.Ledger = ProofLedger.Load(config);
                otherMs += collectTimings ? ElapsedMs(ledgerStart, Stopwatch.GetTimestamp()) : 0;
                model.Problems.AddRange(model.Ledger.Problems);
            }
        }
        else
        {
            model.Problems.AddRange(stacks.Problems);
            var backendRead = backendRun();

            if (timings is not null)
            {
                timings.BackendMs = backendMs;
            }

            model.Code = backendRead.Code;
            model.BackendSemantics = backendRead.Semantics;
            model.NoSemanticCompileFastPath = !forSync
                && stacks.Backend is DotnetBackendReader
                && BackendSemantics.FastPathApplies(config, CliHost.Variable(BackendSemantics.ModeVariable), noSemanticCompile);
            model.SourceTrees = backendRead.Trees ?? new Dictionary<string, SyntaxTree>(StringComparer.Ordinal);
            if (backendRead.Trees is { Count: > 0 })
            {
                SyntaxTreeCache.RecordForConfig(config, backendRead.Trees);
            }

            model.SemanticUnavailableReason = backendRead.SemanticUnavailableReason;
            model.Problems.AddRange(backendRead.Problems);

            if (!forSync && scenarioRun is not null)
            {
                var frontendStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
                var screens = ReadScreens(config, stacks, model.Code);

                if (timings is not null)
                {
                    timings.FrontendMs = ElapsedMs(frontendStart, Stopwatch.GetTimestamp());
                }

                model.Screens.AddRange(screens.Screens);
                model.ScreenComments.AddRange(screens.Comments);
                model.BrowserTests.AddRange(screens.BrowserTests);
                model.Problems.AddRange(screens.Findings);
                model.TypeScriptQualified = screens.TypeScriptQualified;
                FrontendFactsStore.Add(model, new FrontendCodingFacts(
                    screens.TsConfigFlags,
                    screens.Invalidations,
                    screens.PrefetchCatches,
                    screens.VitestTests,
                    screens.RefusalSwitches));

                var scenarioRead = scenarioRun();
                var tests = scenarioRead.Tests;

                model.Problems.AddRange(scenarioRead.Problems);
                model.Tests.AddRange(tests.Scenarios);
                model.Code.Elements.AddRange(tests.Elements);
                model.Code.StrayMarks.AddRange(tests.StrayMarks);
                var otherStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
                model.Code.Seeds.AddRange(SeedMarkReader.Read(config));
                model.StepCalls = tests.StepCalls;
                model.StepFacts = tests.StepFacts;
                model.ProbeRoutes = tests.ProbeRoutes;
                model.TestComments.AddRange(tests.Comments);
                model.TestRun = stacks.TestRuns.Read(config);
                model.Ledger = ProofLedger.Load(config);
                model.Problems.AddRange(model.Ledger.Problems);

                model.Measures.AddRange(MeasureReader.Read(config, model.Problems));
                otherMs += collectTimings ? ElapsedMs(otherStart, Stopwatch.GetTimestamp()) : 0;
            }
        }

        var computeStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        ModelLinks.MatchEvents(model);
        ModelLinks.ComputeImplements(model);
        ModelLinks.ComputeFollows(model);
        ComputeCalls(model);
        RefusalCodes.Compute(model);
        if (!forSync)
        {
            ProofConfirmation.Compute(model);
            ProbeContractChecks.Run(model, model.Problems);
            CompletionCalculator.Compute(model);
        }

        ComputeReachableStates(model);
        ComputeFlowCitations(model);
        model.RefusalSets.AddRange(RefusalSetReader.Read(config, model.Problems));
        ComputeDerivedRefusals(model);
        Parts.Compute(model);
        if (!forSync)
        {
            ScreenshotCaptures.Compute(model);
        }
        computeMs = collectTimings ? ElapsedMs(computeStart, Stopwatch.GetTimestamp()) : 0;

        if (timings is not null)
        {
            timings.OtherReadersMs = otherMs;
            timings.ComputeMs = computeMs;
            timings.TotalMs = ElapsedMs(buildStart, Stopwatch.GetTimestamp());
        }

        WriteCacheSummaries(config, model, primedSyntaxFiles);

        if (recordsParsed)
        {
            WriteFullRecordCache(config, recordEntries, recordCacheKey, read);
        }

        return model;
    }

    /// <summary>The changed files as rooted full paths, so every later scope test compares one form; a path that cannot be rooted scopes nothing and is dropped.</summary>
    /// <param name="config">The consumer configuration holding the root a relative path resolves against.</param>
    /// <param name="changedFiles">The changed files as given by the caller, rooted or root-relative.</param>
    /// <returns>The rooted changed file paths.</returns>
    private static HashSet<string> NormaliseChangedFiles(ConsumerConfig config, IReadOnlyCollection<string> changedFiles)
    {
        var normalised = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in changedFiles)
        {
            if (string.IsNullOrWhiteSpace(file))
            {
                continue;
            }

            try
            {
                normalised.Add(Path.IsPathRooted(file)
                    ? Path.GetFullPath(file)
                    : Path.GetFullPath(Path.Combine(config.Root, file.Replace('/', Path.DirectorySeparatorChar))));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // A path that cannot be rooted scopes nothing.
            }
        }

        return normalised;
    }

    /// <summary>
    ///     The modules a scoped backend read parses: the affected modules of the changed paths
    ///     plus the modules whose records directly cite an affected record, computed from the
    ///     records before any backend source file parses. Null when a changed file is shared or
    ///     sits at the root, so the caller falls back to the full backend read; the module-less
    ///     record changes under <c>.litespec/</c> (other than the project file) never fall back,
    ///     because their dependents are exactly what the record citations name.
    /// </summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="onlyModule">The module the backend read is limited to, or null.</param>
    /// <param name="changed">The rooted changed file paths.</param>
    /// <returns>The affected and direct dependent module names, or null for a full read.</returns>
    private static HashSet<string>? ScopedBackendModules(ConsumerConfig config, string? onlyModule, HashSet<string> changed)
    {
        foreach (var file in changed)
        {
            if (IsSharedOrRootChangedFile(config, file))
            {
                return null;
            }
        }

        var probe = new ProjectModel { Config = config, OnlyModule = onlyModule };
        SetChangedFiles(probe, new HashSet<string>(changed, StringComparer.OrdinalIgnoreCase));
        probe.Records.AddRange(RecordReader.Read(config).Records);

        return ScopedModulesOf(probe);
    }

    /// <summary>Whether the changed file belongs to no module: a Kernel, Platform, host, test, frontend or other root file, or the project file itself. A module record file, a module code file (Contracts projects included), a module-less record file, and a cache file belong to the scoped read and never force the full fallback.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="file">The rooted changed file path.</param>
    /// <returns>True when the file forces the full backend read.</returns>
    private static bool IsSharedOrRootChangedFile(ConsumerConfig config, string file)
    {
        var full = Path.GetFullPath(file);

        if (IsCacheFile(config, full))
        {
            return false;
        }

        if (RecordPlacement.ModuleOf(full, config) is { Length: > 0 })
        {
            return false;
        }

        if (SourceRoots.ModulePath(config, full) is { Length: > 0 })
        {
            return false;
        }

        var relative = Path.GetRelativePath(config.Root, full).Replace('\\', '/');

        if (relative.StartsWith(".litespec/", StringComparison.Ordinal))
        {
            return relative.Equals(".litespec/project.yaml", StringComparison.Ordinal);
        }

        return true;
    }

    /// <summary>
    ///     Reads the backend for the scoped modules only, one module read per module merged into
    ///     one read: unaffected modules and the shared roots their reads skip never parse, while
    ///     each module's own Contracts project parses with it. The merged semantics are the first
    ///     module read that built a compilation, and the unavailable reason survives only when
    ///     no module read built one.
    /// </summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="modules">The affected and direct dependent module names.</param>
    /// <param name="noSemanticCompile">Whether to skip the in-process semantic compilation.</param>
    /// <returns>The merged backend read of the scoped modules.</returns>
    private static BackendRead ReadScopedBackend(ConsumerConfig config, HashSet<string> modules, bool noSemanticCompile)
    {
        var merged = new CodeFacts();
        var problems = new List<Finding>();
        var trees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal);
        BackendSemantics? semantics = null;
        string? unavailableReason = null;

        foreach (var module in modules.OrderBy(name => name, StringComparer.Ordinal))
        {
            var read = DotnetBackendReader.ReadForModule(config, module, includeSemantics: true, noSemanticCompile: noSemanticCompile);
            merged.Handlers.AddRange(read.Code.Handlers);
            merged.Reactions.AddRange(read.Code.Reactions);
            merged.Jobs.AddRange(read.Code.Jobs);
            merged.Events.AddRange(read.Code.Events);
            merged.OutboxDecisions.AddRange(read.Code.OutboxDecisions);
            merged.EventProducers.AddRange(read.Code.EventProducers);
            merged.StageSubscribedDomainEvents |= read.Code.StageSubscribedDomainEvents;
            merged.Literals.AddRange(read.Code.Literals);
            merged.Elements.AddRange(read.Code.Elements);
            merged.StrayMarks.AddRange(read.Code.StrayMarks);
            merged.Seeds.AddRange(read.Code.Seeds);
            merged.Comments.AddRange(read.Code.Comments);
            merged.Endpoints.AddRange(read.Code.Endpoints);
            merged.AggregateMethods.AddRange(read.Code.AggregateMethods);
            merged.AuditActions.AddRange(read.Code.AuditActions);
            merged.DomainTypes.AddRange(read.Code.DomainTypes);
            merged.RepositoryImplementations.AddRange(read.Code.RepositoryImplementations);
            merged.KeyLiterals.UnionWith(read.Code.KeyLiterals);
            problems.AddRange(read.Problems);

            if (read.Trees is not null)
            {
                foreach (var (path, tree) in read.Trees)
                {
                    trees[path] = tree;
                }
            }

            semantics ??= read.Semantics;

            if (unavailableReason is null && read.SemanticUnavailableReason is { Length: > 0 } reason)
            {
                unavailableReason = reason;
            }
        }

        problems.Sort((left, right) =>
        {
            var file = string.Compare(left.Path, right.Path, StringComparison.Ordinal);

            return file != 0 ? file : left.Line.CompareTo(right.Line);
        });

        return new BackendRead(merged, problems, semantics, semantics is null ? unavailableReason : null, trees);
    }

    /// <summary>
    ///     Stores one summary per record file and per backend source file under
    ///     <c>.litespec/.cache/</c>, keyed by the file's content hash. A file whose hash
    ///     already holds a cache entry loads that entry instead of rewriting it, so an
    ///     unchanged file is summarized by the cache and a changed file is re-summarized.
    /// </summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="primedSyntaxFiles">The backend files whose syntax summary the build already loaded from the cache.</param>
    private static void WriteCacheSummaries(ConsumerConfig config, ProjectModel model, HashSet<string> primedSyntaxFiles)
    {
        var store = new ModelCacheStore(config.Root);
        var stats = CacheStatsOf(model);

        foreach (var group in model.Records
            .Where(record => !record.Derived && record.File.Length > 0 && record.Id.Length > 0)
            .GroupBy(record => record.File, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var file = group.Key;
            var hash = ModelCacheStore.HashFile(file);

            if (hash.Length == 0)
            {
                continue;
            }

            var key = RelativeCacheKey(config.Root, file);

            if (store.TryReadJson("records", key, hash, out var existing))
            {
                existing?.Dispose();
                stats.RecordCacheHits++;
                continue;
            }

            var members = group.ToList();
            store.WriteJson("records", key, hash, writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("file", key);
                writer.WritePropertyName("records");
                writer.WriteStartArray();

                foreach (var record in members)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", record.Id);
                    writer.WriteString("type", record.Type);

                    if (record.Module is null)
                    {
                        writer.WriteNull("module");
                    }
                    else
                    {
                        writer.WriteString("module", record.Module);
                    }

                    writer.WriteNumber("line", record.Line);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            });
            stats.RecordCacheWrites++;
        }

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (primedSyntaxFiles.Contains(file))
            {
                continue;
            }

            var hash = ModelCacheStore.HashFile(file);

            if (hash.Length == 0)
            {
                continue;
            }

            var key = RelativeCacheKey(config.Root, file);

            if (store.TryReadJson("syntax", key, hash, out var existing))
            {
                // An older summary without the stored source text cannot substitute for a
                // parsed tree, so it is rewritten below instead of counted as a hit.
                var holdsText = existing is not null
                    && existing.RootElement.TryGetProperty("payload", out var payload)
                    && payload.TryGetProperty("text", out _);
                existing?.Dispose();

                if (holdsText)
                {
                    stats.SyntaxCacheHits++;
                    continue;
                }
            }

            var declarations = tree.GetRoot()
                .DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .Select(type => (
                    Name: type.Identifier.Text,
                    Kind: type.Keyword.Text,
                    Line: type.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
                    Members: type.Members.SelectMany(SyntaxMemberNames).ToList()))
                .ToList();
            var typeNames = declarations
                .Select(declaration => declaration.Name)
                .Where(name => name.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            store.WriteJson("syntax", key, hash, writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("file", key);
                writer.WritePropertyName("types");
                writer.WriteStartArray();

                foreach (var typeName in typeNames)
                {
                    writer.WriteStringValue(typeName);
                }

                writer.WriteEndArray();
                writer.WritePropertyName("declarations");
                writer.WriteStartArray();

                foreach (var declaration in declarations)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", declaration.Name);
                    writer.WriteString("kind", declaration.Kind);
                    writer.WriteNumber("line", declaration.Line);
                    writer.WritePropertyName("members");
                    writer.WriteStartArray();

                    foreach (var member in declaration.Members)
                    {
                        writer.WriteStringValue(member);
                    }

                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteString("text", tree.ToString());
                writer.WriteEndObject();
            });
            stats.SyntaxCacheWrites++;
        }
    }

    /// <summary>The files whose content decides the record read: every file the record reader walks plus the explanation beside each record file, in walk order without duplicates.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <returns>The record input files in read order.</returns>
    private static List<string> RecordInputFiles(ConsumerConfig config)
    {
        var files = new List<string>();

        foreach (var root in config.RecordRoots)
        {
            files.AddRange(SourceTree.Files(root, RecordFiles.Extension, RecordFile.ExplanationExtension));
        }

        files.RemoveAll(file => GeneratedFolders.Holds(config, file));
        files.RemoveAll(file => file.Equals(config.GlossaryPath, StringComparison.OrdinalIgnoreCase));
        files.RemoveAll(file => file.Equals(ConsumerRoot.ProjectFile(config.Root), StringComparison.OrdinalIgnoreCase)
            || file.Equals(ConsumerRoot.UiRegistryLockFile(config.Root), StringComparison.OrdinalIgnoreCase));
        files.RemoveAll(file => RecordReader.IsWithheldProofFile(config, file));

        var inputs = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            if (seen.Add(file))
            {
                inputs.Add(file);
            }
        }

        foreach (var file in files.Where(candidate =>
            candidate.EndsWith(RecordFiles.Extension, StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(candidate) != "refusals.yaml"))
        {
            var explanation = RecordFile.ExplanationPathOf(file);

            if (File.Exists(explanation) && seen.Add(explanation))
            {
                inputs.Add(explanation);
            }
        }

        return inputs;
    }

    /// <summary>The content-hash entries of one record read: every input file, the glossary, the project file, and the carried release the provision read comes from.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="files">The record input files.</param>
    /// <returns>The ordered key and content-hash entries.</returns>
    private static List<(string Key, string Hash)> RecordCacheEntries(ConsumerConfig config, IReadOnlyList<string> files)
    {
        var entries = new List<(string Key, string Hash)>();

        void Add(string key, string hash)
        {
            if (entries.All(entry => !string.Equals(entry.Key, key, StringComparison.Ordinal)))
            {
                entries.Add((key, hash));
            }
        }

        foreach (var file in files)
        {
            Add(RelativeCacheKey(config.Root, file), ModelCacheStore.HashFile(file));
        }

        if (config.GlossaryPath.Length > 0)
        {
            Add(RelativeCacheKey(config.Root, config.GlossaryPath), ModelCacheStore.HashFile(config.GlossaryPath));
        }

        var projectFile = ConsumerRoot.ProjectFile(config.Root);
        Add(RelativeCacheKey(config.Root, projectFile), ModelCacheStore.HashFile(projectFile));

        var home = LiteSpecHome.Root;
        Add("litespec-home", home ?? "");
        Add("litespec-manifest", home is {} release ? ModelCacheStore.HashFile(Path.Combine(release, LiteSpecHome.ManifestFile)) : "");

        return entries;
    }

    /// <summary>
    ///     Loads the parsed records, bodies, provisions and problems of one record read from
    ///     <c>.litespec/.cache/</c> when every input file still hashes to the stored key, so an
    ///     unchanged record file is loaded instead of parsed. A miss or a malformed entry falls
    ///     back to the record reader.
    /// </summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="entries">The content-hash entries of the current inputs.</param>
    /// <param name="key">The combined hash of the entries.</param>
    /// <param name="read">The cached record read, or an empty read on a miss.</param>
    /// <returns>True when the cached read was loaded; otherwise false.</returns>
    private static bool TryLoadCachedRecordRead(
        ConsumerConfig config,
        IReadOnlyList<(string Key, string Hash)> entries,
        string key,
        out RecordRead read)
    {
        read = new RecordRead([], [], new HashSet<string>(StringComparer.Ordinal), []);

        if (!new ModelCacheStore(config.Root).TryReadJson("records-full", "project", key, out var document)
            || document is null)
        {
            return false;
        }

        using (document)
        {
            var root = document.RootElement;

            if (!root.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object
                || !payload.TryGetProperty("inputs", out var inputs)
                || inputs.ValueKind != JsonValueKind.Array
                || !payload.TryGetProperty("records", out var recordsNode)
                || recordsNode.ValueKind != JsonValueKind.Array
                || !payload.TryGetProperty("bodies", out var bodiesNode)
                || bodiesNode.ValueKind != JsonValueKind.Array
                || !payload.TryGetProperty("provisions", out var provisionsNode)
                || provisionsNode.ValueKind != JsonValueKind.Array
                || !payload.TryGetProperty("problems", out var problemsNode)
                || problemsNode.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var storedInputs = new List<string>();

            foreach (var input in inputs.EnumerateArray())
            {
                if (input.ValueKind != JsonValueKind.String || input.GetString() is not { } value)
                {
                    return false;
                }

                storedInputs.Add(value);
            }

            if (!storedInputs.SequenceEqual(entries.Select(entry => entry.Key), StringComparer.Ordinal))
            {
                return false;
            }

            var records = new List<Record>();

            foreach (var node in recordsNode.EnumerateArray())
            {
                if (ReadCachedRecord(node) is not { } record)
                {
                    return false;
                }

                records.Add(record);
            }

            var bodies = new List<PageBody>();

            foreach (var node in bodiesNode.EnumerateArray())
            {
                if (ReadCachedBody(node) is not { } body)
                {
                    return false;
                }

                bodies.Add(body);
            }

            var provisions = new HashSet<string>(StringComparer.Ordinal);

            foreach (var node in provisionsNode.EnumerateArray())
            {
                if (node.ValueKind != JsonValueKind.String || node.GetString() is not { } value)
                {
                    return false;
                }

                provisions.Add(value);
            }

            var problems = new List<Finding>();

            foreach (var node in problemsNode.EnumerateArray())
            {
                if (ReadCachedFinding(node) is not { } problem)
                {
                    return false;
                }

                problems.Add(problem);
            }

            read = new RecordRead(records, bodies, provisions, problems);
            return true;
        }
    }

    /// <summary>Stores one parsed record read under <c>.litespec/.cache/</c> keyed by the combined content hash of its inputs, so the next build loads it instead of parsing.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="entries">The content-hash entries of the inputs the read came from.</param>
    /// <param name="key">The combined hash of the entries.</param>
    /// <param name="read">The parsed record read to store.</param>
    private static void WriteFullRecordCache(
        ConsumerConfig config,
        IReadOnlyList<(string Key, string Hash)> entries,
        string key,
        RecordRead read)
    {
        new ModelCacheStore(config.Root).WriteJson("records-full", "project", key, writer =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("inputs");
            writer.WriteStartArray();

            foreach (var entry in entries)
            {
                writer.WriteStringValue(entry.Key);
            }

            writer.WriteEndArray();
            writer.WritePropertyName("records");
            writer.WriteStartArray();

            foreach (var record in read.Records)
            {
                WriteCachedRecord(writer, record);
            }

            writer.WriteEndArray();
            writer.WritePropertyName("bodies");
            writer.WriteStartArray();

            foreach (var body in read.Bodies)
            {
                writer.WriteStartObject();
                writer.WriteString("file", body.File);
                writer.WriteString("body", body.Body);
                writer.WriteNumber("bodyStartLine", body.BodyStartLine);
                WriteCachedString(writer, "pageId", body.PageId);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WritePropertyName("provisions");
            writer.WriteStartArray();

            foreach (var provision in read.Provisions.OrderBy(id => id, StringComparer.Ordinal))
            {
                writer.WriteStringValue(provision);
            }

            writer.WriteEndArray();
            writer.WritePropertyName("problems");
            writer.WriteStartArray();

            foreach (var problem in read.Problems)
            {
                WriteCachedFinding(writer, problem);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });
    }

    /// <summary>Writes one nullable string property of a cached record object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The string value, or null for a JSON null.</param>
    private static void WriteCachedString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    /// <summary>Writes one record with every field a parsed record carries, so the cached payload substitutes for the parse.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="record">The record to write.</param>
    private static void WriteCachedRecord(Utf8JsonWriter writer, Record record)
    {
        writer.WriteStartObject();
        writer.WriteString("type", record.Type);
        writer.WriteString("id", record.Id);
        writer.WriteString("folder", record.Folder);
        WriteCachedString(writer, "module", record.Module);
        writer.WriteString("title", record.Title);
        writer.WriteBoolean("derived", record.Derived);
        writer.WriteString("file", record.File);
        writer.WriteNumber("line", record.Line);

        if (record.IsFileCanonical is null)
        {
            writer.WriteNull("isFileCanonical");
        }
        else
        {
            writer.WriteBoolean("isFileCanonical", record.IsFileCanonical.Value);
        }

        WriteCachedString(writer, "templateFile", record.TemplateFile);
        WriteCachedString(writer, "explanationFile", record.ExplanationFile);
        WriteCachedString(writer, "explanation", record.Explanation);
        writer.WriteBoolean("isEntry", record.IsEntry);
        WriteCachedString(writer, "pageId", record.PageId);
        writer.WritePropertyName("raw");

        if (record.Raw.ValueKind == JsonValueKind.Undefined)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteRawValue(record.Raw.GetRawText());
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes one reader problem as one cached JSON object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="finding">The finding to write.</param>
    private static void WriteCachedFinding(Utf8JsonWriter writer, Finding finding)
    {
        writer.WriteStartObject();
        writer.WriteString("code", finding.Code);
        writer.WriteString("message", finding.Message);
        writer.WriteString("path", finding.Path);
        writer.WriteNumber("line", finding.Line);
        WriteCachedString(writer, "subject", finding.Subject);
        WriteCachedString(writer, "reader", finding.Reader);
        writer.WriteBoolean("readerIsQualified", finding.ReaderIsQualified);
        writer.WriteEndObject();
    }

    /// <summary>Reads one required string property of a cached JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The cached JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? CachedString(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads one nullable string property of a cached JSON object; missing or mistyped reads as a malformed entry sentinel through <paramref name="wellFormed" />.</summary>
    /// <param name="entry">The cached JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <param name="wellFormed">Set false when the property is missing or neither null nor a string.</param>
    /// <returns>The string value, or null for a JSON null.</returns>
    private static string? CachedNullableString(JsonElement entry, string name, out bool wellFormed)
    {
        wellFormed = entry.TryGetProperty(name, out var value)
            && (value.ValueKind == JsonValueKind.Null || value.ValueKind == JsonValueKind.String);

        return wellFormed && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>Reads one record from its cached JSON object, or null when the entry is malformed.</summary>
    /// <param name="entry">The cached record object.</param>
    /// <returns>The record the entry holds, or null.</returns>
    private static Record? ReadCachedRecord(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || CachedString(entry, "type") is not { } type
            || CachedString(entry, "id") is not { } id
            || CachedString(entry, "folder") is not { } folder
            || CachedString(entry, "title") is not { } title
            || CachedString(entry, "file") is not { } file
            || !entry.TryGetProperty("line", out var lineNode)
            || lineNode.ValueKind != JsonValueKind.Number
            || !lineNode.TryGetInt32(out var line)
            || !entry.TryGetProperty("derived", out var derivedNode)
            || derivedNode.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !entry.TryGetProperty("isEntry", out var entryNode)
            || entryNode.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !entry.TryGetProperty("raw", out var rawNode)
            || rawNode.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        var module = CachedNullableString(entry, "module", out var moduleOk);
        var templateFile = CachedNullableString(entry, "templateFile", out var templateOk);
        var explanationFile = CachedNullableString(entry, "explanationFile", out var explanationFileOk);
        var explanation = CachedNullableString(entry, "explanation", out var explanationOk);
        var pageId = CachedNullableString(entry, "pageId", out var pageOk);

        if (!moduleOk || !templateOk || !explanationFileOk || !explanationOk || !pageOk
            || !entry.TryGetProperty("isFileCanonical", out var canonicalNode)
            || canonicalNode.ValueKind is not (JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        return new Record
        {
            Type = type,
            Id = id,
            Folder = folder,
            Module = module,
            Title = title,
            Derived = derivedNode.GetBoolean(),
            File = file,
            Line = line,
            IsFileCanonical = canonicalNode.ValueKind == JsonValueKind.Null ? null : canonicalNode.GetBoolean(),
            TemplateFile = templateFile,
            ExplanationFile = explanationFile,
            Explanation = explanation,
            IsEntry = entryNode.GetBoolean(),
            PageId = pageId,
            Raw = rawNode.ValueKind == JsonValueKind.Null ? EmptyRaw : rawNode.Clone(),
        };
    }

    /// <summary>Reads one body from its cached JSON object, or null when the entry is malformed.</summary>
    /// <param name="entry">The cached body object.</param>
    /// <returns>The body the entry holds, or null.</returns>
    private static PageBody? ReadCachedBody(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || CachedString(entry, "file") is not { } file
            || CachedString(entry, "body") is not { } body
            || !entry.TryGetProperty("bodyStartLine", out var lineNode)
            || lineNode.ValueKind != JsonValueKind.Number
            || !lineNode.TryGetInt32(out var startLine))
        {
            return null;
        }

        var pageId = CachedNullableString(entry, "pageId", out var ok);

        return ok ? new PageBody(file, body, startLine, pageId) : null;
    }

    /// <summary>Reads one reader problem from its cached JSON object, or null when the entry is malformed.</summary>
    /// <param name="entry">The cached finding object.</param>
    /// <returns>The finding the entry holds, or null.</returns>
    private static Finding? ReadCachedFinding(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object
            || CachedString(entry, "code") is not { } code
            || CachedString(entry, "message") is not { } message
            || CachedString(entry, "path") is not { } path
            || !entry.TryGetProperty("line", out var lineNode)
            || lineNode.ValueKind != JsonValueKind.Number
            || !lineNode.TryGetInt32(out var line)
            || !entry.TryGetProperty("readerIsQualified", out var qualifiedNode)
            || qualifiedNode.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        var subject = CachedNullableString(entry, "subject", out var subjectOk);
        var reader = CachedNullableString(entry, "reader", out var readerOk);

        return subjectOk && readerOk
            ? new Finding(code, message, path, line, subject)
            {
                Reader = reader,
                ReaderIsQualified = qualifiedNode.GetBoolean(),
            }
            : null;
    }

    /// <summary>The member names one syntax summary declaration lists for one member.</summary>
    /// <param name="member">The member declaration to name.</param>
    /// <returns>The names the member contributes; empty for a member with no name.</returns>
    private static IEnumerable<string> SyntaxMemberNames(MemberDeclarationSyntax member)
    {
        switch (member)
        {
            case MethodDeclarationSyntax method:
                yield return method.Identifier.Text;
                break;
            case ConstructorDeclarationSyntax constructor:
                yield return constructor.Identifier.Text;
                break;
            case PropertyDeclarationSyntax property:
                yield return property.Identifier.Text;
                break;
            case EventDeclarationSyntax declaration:
                yield return declaration.Identifier.Text;
                break;
            case FieldDeclarationSyntax field:
                foreach (var variable in field.Declaration.Variables)
                {
                    yield return variable.Identifier.Text;
                }

                break;
        }
    }

    /// <summary>Loads the cached record summary of one record file when its content hash still matches.</summary>
    /// <param name="consumerRoot">The consumer repository root holding <c>.litespec/.cache/</c>.</param>
    /// <param name="file">The full record file path.</param>
    /// <param name="recordIds">The record ids the cached summary lists, in file order.</param>
    /// <returns>True when an unchanged cached summary was loaded; otherwise false.</returns>
    internal static bool TryGetCachedRecordSummary(string consumerRoot, string file, out IReadOnlyList<string> recordIds)
    {
        recordIds = [];
        var hash = ModelCacheStore.HashFile(file);

        if (hash.Length == 0
            || !new ModelCacheStore(consumerRoot).TryReadJson("records", RelativeCacheKey(consumerRoot, file), hash, out var document)
            || document is null)
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("payload", out var payload)
                || !payload.TryGetProperty("records", out var records)
                || records.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var ids = new List<string>();

            foreach (var record in records.EnumerateArray())
            {
                if (record.ValueKind != JsonValueKind.Object
                    || !record.TryGetProperty("id", out var id)
                    || id.ValueKind != JsonValueKind.String
                    || id.GetString() is not { Length: > 0 } value)
                {
                    return false;
                }

                ids.Add(value);
            }

            recordIds = ids;
            return true;
        }
    }

    /// <summary>Loads the cached syntax summary of one backend source file when its content hash still matches.</summary>
    /// <param name="consumerRoot">The consumer repository root holding <c>.litespec/.cache/</c>.</param>
    /// <param name="file">The full source file path.</param>
    /// <param name="typeNames">The declared type names the cached summary lists, in declaration order.</param>
    /// <returns>True when an unchanged cached summary was loaded; otherwise false.</returns>
    internal static bool TryGetCachedSyntaxSummary(string consumerRoot, string file, out IReadOnlyList<string> typeNames)
    {
        typeNames = [];
        var hash = ModelCacheStore.HashFile(file);

        if (hash.Length == 0
            || !new ModelCacheStore(consumerRoot).TryReadJson("syntax", RelativeCacheKey(consumerRoot, file), hash, out var document)
            || document is null)
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("payload", out var payload)
                || !payload.TryGetProperty("types", out var types)
                || types.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var names = new List<string>();

            foreach (var type in types.EnumerateArray())
            {
                if (type.ValueKind != JsonValueKind.String || type.GetString() is not { Length: > 0 } value)
                {
                    return false;
                }

                names.Add(value);
            }

            typeNames = names;
            return true;
        }
    }

    /// <summary>Loads the cached syntax tree of one backend source file when its content hash still matches, rebuilt from the source text the summary stored.</summary>
    /// <param name="consumerRoot">The consumer repository root holding <c>.litespec/.cache/</c>.</param>
    /// <param name="file">The full source file path.</param>
    /// <param name="tree">The syntax tree rebuilt from the cached source text, or null on a cache miss.</param>
    /// <returns>True when an unchanged cached summary supplied the tree; otherwise false.</returns>
    internal static bool TryGetCachedSyntaxTree(string consumerRoot, string file, out SyntaxTree? tree)
    {
        tree = null;
        var hash = ModelCacheStore.HashFile(file);

        if (hash.Length == 0
            || !new ModelCacheStore(consumerRoot).TryReadJson("syntax", RelativeCacheKey(consumerRoot, file), hash, out var document)
            || document is null)
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("payload", out var payload)
                || !payload.TryGetProperty("text", out var textNode)
                || textNode.ValueKind != JsonValueKind.String
                || textNode.GetString() is not { } text)
            {
                return false;
            }

            tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview), file);
            return true;
        }
    }

    /// <summary>
    ///     Loads every unchanged backend syntax tree the cache holds into the process syntax tree
    ///     cache before the backend read, so the read reuses the cached trees instead of parsing
    ///     the unchanged files again. A cache miss parses as before and is stored afterwards.
    /// </summary>
    /// <param name="config">The consumer configuration naming the backend roots.</param>
    /// <param name="onlyModule">The module the backend read is limited to, or null for every project.</param>
    /// <param name="model">The built project model recording the cache counters.</param>
    /// <param name="scopedModules">The affected modules of a scoped build, or null when the read is not scoped by changed files; when given, only their files prime.</param>
    /// <returns>The backend files whose tree the cache supplied.</returns>
    private static HashSet<string> PrimeSyntaxCache(ConsumerConfig config, string? onlyModule, ProjectModel model, HashSet<string>? scopedModules = null)
    {
        var primed = new HashSet<string>(StringComparer.Ordinal);
        var stats = CacheStatsOf(model);
        var files = new List<string>();

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                try
                {
                    var kept = scopedModules is not null
                        ? scopedModules.Any(module => ModelOptions.BelongsToModule(config, file, module))
                        : onlyModule is not { Length: > 0 } || ModelOptions.BelongsToModule(config, file, onlyModule);

                    if (kept)
                    {
                        files.Add(file);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // A file the module test cannot place still parses through the backend read.
                }
            }
        }

        if (files.Count == 0)
        {
            return primed;
        }

        var trees = new System.Collections.Concurrent.ConcurrentDictionary<string, SyntaxTree>(StringComparer.Ordinal);
        var hits = 0;
        System.Threading.Tasks.Parallel.ForEach(
            files,
            file =>
            {
                try
                {
                    if (TryGetCachedSyntaxTree(config.Root, file, out var tree) && tree is not null)
                    {
                        trees[file] = tree;
                        System.Threading.Interlocked.Increment(ref hits);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
                {
                    // A corrupt cache entry is a miss; the backend read parses the file.
                }
            });

        if (!trees.IsEmpty)
        {
            SyntaxTreeCache.RecordForConfig(config, trees);

            foreach (var file in trees.Keys)
            {
                primed.Add(file);
            }

            stats.SyntaxCacheHits += hits;
        }

        return primed;
    }

    /// <summary>
    ///     Derives the generic refusals of each use case from its access, inputs, kind and rulebook reads. A refusal is derived, never written.
    /// </summary>
    /// <param name="model">The project model.</param>
    private static void ComputeDerivedRefusals(ProjectModel model)
    {
        model.DerivedRefusals.Clear();

        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase && !record.Derived))
        {
            model.DerivedRefusals[useCase.Id] = RefusalSetReader.DeriveFor(useCase, model.ById);
        }
    }

    /// <summary>
    ///     Computes each flow's citations: the union of its steps' <c>carries</c>, which a flow never states itself.
    /// </summary>
    /// <param name="model">The project model.</param>
    private static void ComputeFlowCitations(ProjectModel model)
    {
        model.FlowCitations.Clear();

        foreach (var flow in model.Records.Where(record => record.Type == RecordTypes.Flow && !record.Derived))
        {
            model.FlowCitations[flow.Id] = [.. flow.StepCitations()];
        }
    }

    /// <summary>
    ///     Computes each aggregate's reachable states: every state a transition leads
    ///     into, plus every state a transition leaves that nothing leads into, which
    ///     starts its lifecycle.
    /// </summary>
    /// <param name="model">The project model.</param>
    private static void ComputeReachableStates(ProjectModel model)
    {
        foreach (var aggregate in model.Records.Where(record => record.Type == RecordTypes.Aggregate))
        {
            var entered = new HashSet<string>(StringComparer.Ordinal);
            var left = new HashSet<string>(StringComparer.Ordinal);

            if (aggregate.Raw.ValueKind == JsonValueKind.Object
                && aggregate.Raw.TryGetProperty(RecordFields.Transitions, out var transitions)
                && transitions.ValueKind == JsonValueKind.Array)
            {
                foreach (var transition in transitions.EnumerateArray())
                {
                    if (transition.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (transition.TryGetProperty("from", out var from)
                        && from.ValueKind == JsonValueKind.String
                        && from.GetString() is { Length: > 0 } start
                        && start != RecordReader.Creation)
                    {
                        // A creation leaves no state: "-" marks that the instance did not exist yet.
                        left.Add(start);
                    }

                    if (transition.TryGetProperty("to", out var to)
                        && to.ValueKind == JsonValueKind.String
                        && to.GetString() is { Length: > 0 } end)
                    {
                        entered.Add(end);
                    }
                }
            }

            left.ExceptWith(entered);
            entered.UnionWith(left);
            model.ReachableStates[aggregate.Id] = entered;
        }
    }

    /// <summary>
    ///     The standard pages and provisions the project's stacks and extensions apply, through the
    ///     shared stack layout. Empty when the carried release or its manifest cannot
    ///     be read, so a provision check falls back to existence only; that failure
    ///     is reported as a <c>reader-missing</c> problem naming the manifest.
    /// </summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="problems">The problems a failure is reported into.</param>
    /// <returns>The applied pages and the applied provisions.</returns>
    private static (HashSet<string> Pages, HashSet<string> Provisions) AppliedSelectionOf(ConsumerConfig config, List<Finding> problems)
    {
        var home = LiteSpecHome.Root;

        if (home is null)
        {
            problems.Add(new Finding(
                "reader-missing",
                $"The LiteSpec manifest '{LiteSpecHome.ManifestFile}' could not be read: no LiteSpec release was found; the applied pages were not read.",
                Path.Combine(config.Root, LiteSpecHome.ManifestFile),
                1,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });

            return EmptySelection();
        }

        var manifestFile = Path.Combine(home, LiteSpecHome.ManifestFile);

        if (!File.Exists(manifestFile))
        {
            problems.Add(new Finding(
                "reader-missing",
                $"The LiteSpec manifest '{manifestFile}' could not be read: the file does not exist; the applied pages were not read.",
                manifestFile,
                1,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });

            return EmptySelection();
        }

        try
        {
            var manifest = LiteSpecHome.ReadManifest(home);

            return (
                new HashSet<string>(
                    StackSelection.AppliedPages(home, manifest, config.Shape, config.Stacks, config.Extensions),
                    StringComparer.Ordinal),
                new HashSet<string>(
                    StackSelection.AppliedProvisions(home, manifest, config.Shape, config.Stacks, config.Extensions),
                    StringComparer.Ordinal));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            problems.Add(new Finding(
                "reader-missing",
                $"The LiteSpec manifest '{manifestFile}' could not be read: {exception.Message}; the applied pages were not read.",
                manifestFile,
                1,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });

            return EmptySelection();
        }
    }

    /// <summary>The empty applied selection: no applied pages and no applied provisions.</summary>
    /// <returns>The empty applied selection.</returns>
    private static (HashSet<string> Pages, HashSet<string> Provisions) EmptySelection() =>
        (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

    /// <summary>
    ///     Reads every frontend's routes through its own reader. Screens keep the
    ///     frontends' order; comments are ordered by file and line across frontends.
    /// </summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="stacks">The readers the project's stacks select.</param>
    /// <param name="code">The code model.</param>
    /// <returns>The screens, comments, browser tests, and findings every frontend read.</returns>
    private static ScreenRead ReadScreens(ConsumerConfig config, StackSet stacks, CodeFacts code)
    {
        var screens = new List<CodeScreen>();
        var comments = new List<CodeComment>();
        var browserTests = new List<CodeBrowserTest>();
        var findings = new List<Finding>();
        var vitestTests = new List<VitestTestFact>();
        var invalidations = new List<InvalidationFact>();
        var refusalSwitches = new List<RefusalSwitchFact>();
        var prefetchCatches = new List<PrefetchFact>();
        var tsconfigFlags = new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal);
        var qualified = false;

        foreach (var frontend in stacks.Frontends)
        {
            var read = frontend.Read(config, code);

            screens.AddRange(read.Screens);
            comments.AddRange(read.Comments);
            browserTests.AddRange(read.BrowserTests);
            findings.AddRange(read.Findings);
            vitestTests.AddRange(read.VitestTests);
            invalidations.AddRange(read.Invalidations);
            refusalSwitches.AddRange(read.RefusalSwitches);
            prefetchCatches.AddRange(read.PrefetchCatches);

            foreach (var (name, flags) in read.TsConfigFlags)
            {
                tsconfigFlags[name] = flags;
            }

            qualified |= read.TypeScriptQualified;
        }

        return new ScreenRead(
            screens,
            [.. comments
                .OrderBy(comment => comment.File, StringComparer.Ordinal)
                .ThenBy(comment => comment.Line)])
        {
            BrowserTests = browserTests,
            VitestTests = vitestTests,
            Invalidations = invalidations,
            RefusalSwitches = refusalSwitches,
            PrefetchCatches = prefetchCatches,
            TsConfigFlags = tsconfigFlags,
            Findings = findings,
            TypeScriptQualified = qualified,
        };
    }

    /// <summary>The record's links with their targets, for model.json.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="record">The record whose links are resolved.</param>
    /// <returns>The record's links with their targets.</returns>
    public static Dictionary<string, List<string>> ResolvedLinks(ProjectModel model, Record record) =>
        ModelLinks.ResolvedLinks(model, record);

    /// <summary>Every id a link field names, reading through nested objects and self() grants.</summary>
    /// <param name="value">The link field value.</param>
    /// <returns>Every id a link field names.</returns>
    public static List<string> TargetsOf(JsonElement value)
    {
        var targets = new List<string>();

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                if (value.GetString() is { } single)
                {
                    targets.Add(UseCaseQueries.UnwrapSelf(single));
                }

                break;

            case JsonValueKind.Array:
                foreach (var entry in value.EnumerateArray())
                {
                    targets.AddRange(TargetsOf(entry));
                }

                break;

            case JsonValueKind.Object:
                foreach (var name in new[] { "role", "useCase", "requires", "events", "actor", "grant", "runs", "sends", "calls", "queries", "commands", "fallback", "enforcedBy", "basedOn", "authority", "operation", "event", "movedBy", "boundBy", "widenedBy", "verifiedBy", "consentRule", "deliveredThrough", "arrivesThrough", "through", "cites" })
                {
                    if (value.TryGetProperty(name, out var nested))
                    {
                        targets.AddRange(TargetsOf(nested));
                    }
                }

                break;
        }

        return targets;
    }

    /// <summary>Computes the calls links and the unmatched screen operations.</summary>
    /// <param name="model">The project model.</param>
    internal static void ComputeCalls(ProjectModel model)
    {
        foreach (var screen in model.Screens)
        {
            foreach (var call in screen.PairedCalls())
            {
                model.Calls.Add(new CallsLink(
                    $"{screen.Frontend} {screen.Route}", call.UseCase, call.Operation));
            }
        }

        var byRoute = new HashSet<string>(StringComparer.Ordinal);
        var byOperation = new HashSet<string>(StringComparer.Ordinal);

        foreach (var endpoint in model.Code.Endpoints)
        {
            if (endpoint.Operation.Length > 0)
            {
                byOperation.Add(Naming.OperationKey(endpoint.Operation));
            }

            if (endpoint.Method.Length > 0 && endpoint.Route.Length > 0)
            {
                byRoute.Add($"{endpoint.Method} {Template(endpoint.Route)}");
            }
        }

        foreach (var screen in model.Screens)
        {
            foreach (var operation in screen.Operations)
            {
                if (!byRoute.Contains($"{operation.Method} {Template(operation.Path)}")
                    && !byOperation.Contains(Naming.OperationKey(operation.Name)))
                {
                    model.UnmatchedCalls.Add(new UnmatchedCall(
                        $"{screen.Frontend} {screen.Route}", operation.Name, screen.File));
                }
            }
        }

        model.UnmatchedCalls.Sort((left, right) =>
        {
            var screen = string.Compare(left.Screen, right.Screen, StringComparison.Ordinal);

            return screen != 0
                ? screen
                : string.Compare(left.Operation, right.Operation, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     The route template with parameter constraints removed, mirroring the frontend
    ///     reader's join so unmatched calls are exactly the operations it drops.
    /// </summary>
    /// <param name="route">The route template.</param>
    /// <returns>The route template with parameter constraints removed.</returns>
    private static string Template(string route) => TemplateConstraint().Replace(route, "{$1}");

    /// <summary>The parameter-constraint part of a route template.</summary>
    /// <returns>The regular expression matching a parameter constraint.</returns>
    [GeneratedRegex(@"\{(?<name>[^}:]+):[^}]+\}")]
    private static partial Regex TemplateConstraint();

    /// <summary>Whether the use case lets anonymous callers in.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the use case's access grant is anonymous.</returns>
    public static bool Anonymous(Record useCase) => UseCaseQueries.Anonymous(useCase);

    /// <summary>
    ///     The permission the use case's access grant names, reading through self(),
    ///     or null when the grant is anonymous, system, or missing.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The permission the grant names, or null when it names none.</returns>
    public static string? GrantedPermission(Record useCase) => UseCaseQueries.GrantedPermission(useCase);

    /// <summary>Whether any of the use case's inputs carries rules.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when one of the use case's inputs carries rules.</returns>
    public static bool HasValidatedInput(Record useCase) => UseCaseQueries.HasValidatedInput(useCase);

    /// <summary>Whether the use case runs in the background: a reaction or job runs it.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when a reaction or job runs the use case.</returns>
    public static bool BackgroundOnly(ProjectModel model, Record useCase) => UseCaseQueries.BackgroundOnly(model, useCase);

    /// <summary>The aggregate whose folder holds the use case's page.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The aggregate holding the use case's page, or null when none holds it.</returns>
    public static Record? AggregateOf(ProjectModel model, Record useCase) => UseCaseQueries.AggregateOf(model, useCase);

    /// <summary>The use case a result or scenario home names, when one holds it.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="home">The home name a result or scenario identifier carries.</param>
    /// <returns>The use case the home names, or null when none holds it.</returns>
    public static Record? UseCaseOf(ProjectModel model, string home) =>
        model.UseCasesByName.TryGetValue(home, out var useCase) ? useCase : null;

    /// <summary>
    ///     Confirms a proves claim. A steps test proves through the public boundary: a
    ///     when step of the use case's steps class or generated-client operation plus a
    ///     then step, asserting the refusal code for a refusal. A refusal also confirms
    ///     from the HTTP status the project's refusal table maps to its code, or from a
    ///     client code the project's refusal map translates to it. An integration test
    ///     proves by constructing the message it sends or requesting the use case's own
    ///     endpoint, plus an assertion. No test constructs a handler, an aggregate, or a
    ///     repository directly. A rule claim confirms through a scenario the same test
    ///     proves, or through an integration fact that resolves a service from the host
    ///     and calls the message type of a governed use case or the governed aggregate.
    ///     A requirement, decision, external-system, or integration-event claim
    ///     confirms once it resolves and the test asserts something: no step,
    ///     message, or effect analysis applies, and its passing run marks it
    ///     tested. A provision claim confirms when the carried release holds it.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the test confirms the claim.</returns>
    public static bool Confirm(ProjectModel model, CodeScenarioTest test, string claim) =>
        ProofConfirmation.Confirm(model, test, claim);

    /// <summary>
    ///     Confirms a browser test's claim: a scenario confirms when one of its
    ///     <c>gotos</c> matches the <c>address</c> of a screen that offers the
    ///     scenario's use case (a <c>[param]</c> or <c>{}</c> segment matches any
    ///     segment), and its <c>codes</c> hold the refusal code (a refusal
    ///     scenario) or one of its asserted texts is the result's sentence or the
    ///     scenario's Then text (a success scenario). Rule and provision claims
    ///     follow the same rules as a backend test's claims.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The browser test.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the browser test confirms the claim.</returns>
    public static bool BrowserConfirm(ProjectModel model, CodeBrowserTest test, string claim) =>
        ProofConfirmation.BrowserConfirm(model, test, claim);
}

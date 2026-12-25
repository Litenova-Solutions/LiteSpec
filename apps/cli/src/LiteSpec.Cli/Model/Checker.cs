using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Cache;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Checks.Behavior;
using LiteSpec.Cli.Model.Checks.Governance;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Checks.Intent;
using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Model.Checks.RecordShape;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model;

/// <summary>
///     Every model check: schema, identifiers, citations, gates, proof, reach, graph and levels.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static partial class Checker
{

    /// <summary>Fields the semantic hash skips: identity and nested entries, which carry their own hash.</summary>
    internal static readonly HashSet<string> HashExcluded = new(StringComparer.Ordinal)
    {
        "type", "id", "title", "results", "scenarios", "refusals", "permissions", "entryPoints",
    };

    /// <summary>
    ///     The semantic hash over the record: every written field except identity
    ///     and nested entries, canonicalized and hashed to eight hex characters.
    ///     The stale-proof ledger compares it across runs.
    /// </summary>
    /// <param name="record">The record whose written fields are hashed.</param>
    /// <returns>The eight-hex-character semantic hash of the record.</returns>
    public static string SemanticHash(Record record)
    {
        var built = new StringBuilder();

        CanonicalJson.WriteTopLevel(record.Raw, built, HashExcluded);

        var bytes = Sha256.Hash(Encoding.UTF8.GetBytes(built.ToString()));

        return Convert.ToHexString(bytes)[..8].ToLowerInvariant();
    }

    /// <summary>
    ///     One check and the record layer every finding it can emit belongs to. A check tagged
    ///     <see cref="RecordLayer.Implementation" /> or <see cref="RecordLayer.Proof" /> emits only codes of
    ///     that layer, so a project that does not claim the layer discards every finding it could raise and
    ///     the check does not run. Every other check is tagged <see cref="RecordLayer.Any" /> and always runs.
    /// </summary>
    /// <param name="Run">The check delegate. It reads the built model and adds its findings to the list it is given.</param>
    /// <param name="Layer">The one layer every code the check can emit requires, or Any when it can emit a code of another layer.</param>
    private sealed record TaggedCheck(Action<ProjectModel, List<Finding>> Run, RecordLayer Layer);

    /// <summary>Tags a check that can emit a finding of more than one layer, so it always runs.</summary>
    /// <param name="run">The check delegate.</param>
    /// <returns>The check tagged Any.</returns>
    private static TaggedCheck Any(Action<ProjectModel, List<Finding>> run) => new(run, RecordLayer.Any);

    /// <summary>Tags a check whose every finding code belongs to the Implementation layer.</summary>
    /// <param name="run">The check delegate.</param>
    /// <returns>The check tagged Implementation.</returns>
    private static TaggedCheck Implementation(Action<ProjectModel, List<Finding>> run) => new(run, RecordLayer.Implementation);

    /// <summary>Tags a check whose every finding code belongs to the Proof layer.</summary>
    /// <param name="run">The check delegate.</param>
    /// <returns>The check tagged Proof.</returns>
    private static TaggedCheck Proof(Action<ProjectModel, List<Finding>> run) => new(run, RecordLayer.Proof);

    /// <summary>The findings cache format version: bumped whenever the key inputs or the cached findings layout change, so a scoped run never reuses findings an older checker stored. Version 6 keys scoped runs by their changed-file signature and scoped module set, so a warm <c>--changed</c> run cannot reuse or pollute the findings of a full check.</summary>
    internal const string FindingsCacheVersion = "findings-cache-v6";

    /// <summary>The names of the checks that ran in the last timed check of each model, in reporting order.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, string[]> RanCheckNames = new();

    /// <summary>The suppression plan of the last partition of each model, so waiver discovery runs once per check invocation on one model instead of once per repeated check of it.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, SuppressMemo> SuppressMemos = new();

    /// <summary>The gate serializing suppression memo reads and writes, because a warm host can check one model from several requests.</summary>
    private static readonly object SuppressGate = new();

    /// <summary>One memoized suppression partition and the fingerprint of the inputs that produced it.</summary>
    /// <param name="Key">The fingerprint of the findings, waiver records, record identities and date the partition was computed from.</param>
    /// <param name="Result">The standing and covered findings the partition produced.</param>
    private sealed class SuppressMemo(string Key, (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Result)
    {
        /// <summary>Gets the fingerprint of the inputs the memoized partition was computed from.</summary>
        public string Key { get; } = Key;

        /// <summary>Gets the standing and covered findings the memoized partition produced.</summary>
        public (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Result { get; } = Result;
    }

    /// <summary>Every check in reporting order. Each reads the built model and adds its findings to the list it is given.</summary>
    private static readonly TaggedCheck[] Checks =
    [
        Any(SchemaChecks.Run),
        Any(IdentifierChecks.Run),
        Any(DuplicateKeyChecks.Run),
        Any(RecordNameChecks.RunNames),
        Any(RecordNameChecks.Run),
        Any(CitationChecks.Run),
        Any(ProseReferenceChecks.Run),
        Any(GateChecks.Run),
        Any(RuleStatementChecks.Run),
        Any(WaiverChecks.Run),
        Any((model, findings) => findings.AddRange(GitHooksChecks.Run(model))),
        Any(ProofChecks.Run),
        Implementation(ProofChecks.RunStepUnimplemented),
        Proof(ProofChecks.RunUnverified),
        Proof(ProofChecks.RunProofInvalid),
        Proof(WithheldProofChecks.Run),
        Implementation(RefusalOwnershipChecks.Run),
        Any(RefusalPlacementChecks.Run),
        Any(ResultScenarioChecks.Run),
        Any(ScenarioResultChecks.Run),
        Any(GuardRaceChecks.Run),
        Any(FulfilmentChecks.Run),
        Any(FulfilmentChecks.RunRequirementCited),
        Any(FulfilmentChecks.RunConstraintCited),
        Any(LinkChecks.Run),
        Any(LinkDirectionChecks.Run),
        Any(SourcedStatementChecks.Run),
        Any(ConstraintChecks.Run),
        Any(FormatChecks.Run),
        Any(TemplateValueChecks.Run),
        Any(SizeTypeChecks.Run),
        Any(ReachChecks.RunReach),
        Implementation(ReachChecks.RunBehavior),
        Any(ReachChecks.RunIntentUnreached),
        Any(ReachChecks.RunRoleOrphan),
        Any(ReachChecks.RunPermissionOrphan),
        Any(ReachChecks.RunRoleGranted),
        Any(AccessChecks.Run),
        Any(UseCaseVerbChecks.Run),
        Any(FolderChecks.Run),
        Any(LocalityChecks.Run),
        Implementation(DuplicateLogicChecks.Run),
        Implementation(LiteSpec.Cli.Model.Checks.Review.RepositoryBudgetChecks.Run),
        Any(LiteSpec.Cli.Model.Checks.Review.EffectsQueriesBudgetChecks.Run),
        Implementation(LiteSpec.Cli.Model.Checks.Review.HandlerSizeChecks.Run),
        Proof(LiteSpec.Cli.Model.Checks.Review.TestClassSizeChecks.Run),
        Implementation(LiteSpec.Cli.Model.Checks.Review.FlatNullableChecks.Run),
        Implementation(BackendPlacementChecks.Run),
        Implementation(TestPlacementChecks.Run),
        Implementation(ClosedTestFolderChecks.Run),
        Implementation(TestProjectPolicyChecks.Run),
        Implementation(FrontendPlacementChecks.Run),
        Implementation(ClosedFolderChecks.Run),
        Any(ClosedWorkspaceChecks.Run),
        Implementation(IdentifierPlacementChecks.Run),
        Implementation(DefinitionChecks.Run),
        Implementation(IdempotencyReplayChecks.Run),
        Implementation(MarkChecks.Run),
        Implementation(ReactionSubscriptionChecks.Run),
        Implementation(EventProducerChecks.Run),
        Implementation(ReactionDuplicateChecks.Run),
        Implementation(OutboxDecisionChecks.Run),
        Implementation(SyncFileChecks.Run),
        Any(ScreenChecks.Run),
        Any(UiBlueprintChecks.Run),
        Any(UiDetailLevelChecks.Run),
        Implementation(WriteChecks.Run),
        Implementation(ResultChecks.Run),
        Any(MessageFieldChecks.Run),
        Implementation(RefusalDeclarationChecks.Run),
        Any(EffectChecks.Run),
        Implementation(ApiOperationChecks.Run),
        Any(HttpContractChecks.Run),
        Implementation(ClientFreshnessChecks.Run),
        Implementation(ReasonlessNameChecks.Run),
        Implementation(RepositoryUseChecks.Run),
        Implementation(PartChecks.Run),
        Any(OperationsChecks.Run),
        Any(SettingChecks.Run),
        Any(SettingFlagChecks.Run),
        Any(DependencyChecks.Run),
        Implementation(AnalyzerSuppressionChecks.Run),
        Implementation(AggregatePartParityCheck.Run),
        Implementation(DomainEventFieldParityCheck.Run),
        Implementation(AggregateTransitionParityCheck.Run),
        Implementation(RuleTableCodeParityCheck.Run),
        Implementation(UnrecordedCode.RunParityChecks),
        Implementation(UnrecordedCode.RunCommentOnlyChecks),
        Implementation(PersistenceMappingChecks.Run),
        Implementation(DiRegistrationChecks.Run),
        Implementation(TsConfigStrictnessChecks.Run),
        Implementation(FrontendDataChecks.Run),
        Implementation(FrontendRefusalChecks.Run),
        Any(LifecycleChecks.Run),
        Any(PrivacyChecks.RunErasure),
        Any(PrivacyChecks.RunRetention),
        Any(ErasureParticipantChecks.Run),
        Any(CalculationChecks.Run),
        Any(AutomationChecks.RunOnFailurePlacement),
        Any(AutomationChecks.RunReactionTrigger),
        Any(CompensationChecks.Run),
        Any(AsyncSettleChecks.Run),
        Proof(MeasuredChecks.Run),
        Any(GraphChecks.RunOrphaned),
        Any(GraphChecks.RunReferenceOverlap),
        Any(GraphChecks.RunRuleTablePack),
        Any(RuleTableChecks.RunValueClosedSet),
        Any(RuleTableChecks.RunKeyResolves),
        Any(RuleTableChecks.RunRolePlayed),
        Any(RuleTableChecks.RunEmptySummary),
        Any(RuleTableChecks.RunCoverage),
        Any(RuleTableChecks.RunExplanationLanguages),
        Any(RuleTableChecks.RunAmountSign),
        Any(RulebookChecks.RunVariationUndeclared),
        Any(RulebookChecks.RunSetMissing),
        Any(ParentChecks.Run),
        Any(IntentChecks.Run),
        Any(CastChecks.Run),
        Any(GraphChecks.RunStepUnserved),
        Any(EffectLoopChecks.Run),
        Any(ReadModelChecks.Run),
        Any(ConsistencyChecks.RunConsistency),
        Any(QueryChecks.RunQueryOutput),
        Any(QueryChecks.RunPaging),
        Any(QueryChecks.RunWidening),
        Any(QueryEdgeChecks.Run),
        Any(CommandEdgeChecks.Run),
        Any(ProcessStepChecks.Run),
        Any(AutomationAccessChecks.Run),
        Any(IdempotencyKeyChecks.Run),
        Any(ModuleEventSubscriberChecks.Run),
        Any(DomainEventOutcomeChecks.Run),
        Any(EnforcementJobChecks.Run),
        Any(SingleAggregateChecks.Run),
        Any(FreshnessChecks.Run),
        Any(GraphChecks.RunSettingDefault),
        Any(ConsistencyChecks.RunReservation),
        Any(GraphChecks.RunNotificationSender),
        Any(RequirementChecks.Run),
        Any(AutomationChecks.RunOutcomes),
        Any(AutomationChecks.RunSchedule),
        Any(ProseChecks.Run),
        Any(ConsistencyChecks.RunManyAggregates),
        Any(ConsistencyChecks.RunAtomicityDrift),
        Any(ConsistencyChecks.RunAtomicityInvalid),
        Any(ConsistencyChecks.RunGuard),
        Any(RuleBindsChecks.Run),
        Any(ContractChecks.RunTypedInputs),
        Any(ContractChecks.RunIdentifiedParts),
        Any(CallerIdentifierChecks.Run),
        Any(SweepChecks.RunSystemCommandDerivedId),
        Implementation(StrictEnforcementChecks.Run),
        Any(GraphChecks.RunExercises),
        Any(ContractChecks.RunDoors),
        Any(ExtensionFieldChecks.Run),
        Any(AuditTargetChecks.Run),
        Any(ScopeChecks.Run),
        Any(AgentProtocolChecks.RunRegion),
        Any(AgentProtocolChecks.RunOversized),
        Any(AgentProtocolChecks.RunSkill),
        Any(ToolchainChecks.Run),
        Any(DecisionChecks.RunKind),
        Implementation(DecisionChecks.RunScope),
        Implementation(DecisionChecks.RunHome),
        Any(ConventionChecks.RunFolder),
        Any(ConventionChecks.RunScope),
        Any(ConventionChecks.RunUnreached),
        Any(RunEventVisibilityChecksBridge),
        Any(RunHoldAndJobKindChecksBridge),
        Any(RunSharedRefusalNamespaceChecksBridge),
        Implementation(RunAggregateStateParityBridge)
    ];

    /// <summary>Invokes the event visibility and integration value checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    private static void RunEventVisibilityChecksBridge(ProjectModel model, List<Finding> findings) =>
        RunEventVisibilityChecks(model, findings);

    /// <summary>Runs the event visibility and integration value checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunEventVisibilityChecks(ProjectModel model, List<Finding> findings);

    /// <summary>Invokes the hold duration and job kind checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    private static void RunHoldAndJobKindChecksBridge(ProjectModel model, List<Finding> findings) =>
        RunHoldAndJobKindChecks(model, findings);

    /// <summary>Runs the hold duration and job kind checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunHoldAndJobKindChecks(ProjectModel model, List<Finding> findings);

    /// <summary>Invokes the shared refusal namespace checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    private static void RunSharedRefusalNamespaceChecksBridge(ProjectModel model, List<Finding> findings) =>
        RunSharedRefusalNamespaceChecks(model, findings);

    /// <summary>Runs the shared refusal namespace checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunSharedRefusalNamespaceChecks(ProjectModel model, List<Finding> findings);

    /// <summary>Invokes the aggregate state parity check when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    private static void RunAggregateStateParityBridge(ProjectModel model, List<Finding> findings) =>
        RunAggregateStateParity(model, findings);

    /// <summary>Runs the aggregate state parity check when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunAggregateStateParity(ProjectModel model, List<Finding> findings);

    /// <summary>Runs every check, partitioning findings from waivers.</summary>
    /// <param name="model">The built project model to check.</param>
    /// <param name="collectTimings">Whether to record each check's wall time under parallel load and the checks makespan on the model's timings.</param>
    /// <returns>The findings that stand and the findings waivers cover, each in sorted order.</returns>
    public static (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Check(ProjectModel model, bool collectTimings = false)
    {
        var started = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var scope = ModelBuilder.ScopedModulesOf(model);

        // A check whose inputs still hash to the cached key reuses the findings the
        // last run stored under .litespec/.cache/ instead of re-evaluating the
        // checks. Scoped and full runs key separately, so neither reuses the
        // other's findings. Timed runs never read the cache, so their timings
        // always measure real check work.
        if (model.BuiltFromDisk
            && !collectTimings
            && TryReadFindingsCache(model, scope, out var cachedFindings, out var cachedCovered))
        {
            ModelBuilder.CacheStatsOf(model).FindingsCacheHits++;
            return (cachedFindings, cachedCovered);
        }

        // The checks only read the built model, so they run in parallel, each into its
        // own list, taking the next check as a thread frees; the lists join in the order above.
        // A check tagged with an unclaimed layer is skipped before it runs: every code it can
        // emit names that layer, so the layer filter below would discard each of its findings.
        // A scoped check runs every check against the scoped model view instead: only the
        // affected modules and their direct contract dependents (plus the records they cite)
        // enter the view, so untouched modules are never scanned, on the first scoped run too.
        var checkModel = scope is not null ? ModelBuilder.ScopedModelOf(model, scope) : model;
        var raised = new List<Finding>[Checks.Length];
        var checkMs = collectTimings ? new long[Checks.Length] : null;

        if (checkMs is not null)
        {
            Array.Fill(checkMs, -1L);
        }

        // The checks read the shared record indexes and the parsed backend trees
        // together, so each builds once here: whichever thread first touched a
        // not-yet-built index or the shared tree cache would otherwise hold the
        // other WideStack threads at its build, and that wait would land in
        // every waiting check's wall time under load.
        _ = checkModel.ById;
        _ = checkModel.RecordsByType;

        if (checkModel.Config.ReadsCode)
        {
            _ = LiteSpec.Cli.Model.Checks.Review.ReviewSources.Trees(checkModel);
        }

        WideStack.ForEach(Checks.Length, index =>
        {
            var tagged = Checks[index];

            if (!Covers(tagged.Layer, model.Config.Layers))
            {
                raised[index] = [];
                return;
            }

            var own = new List<Finding>();
            var checkStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
            tagged.Run(checkModel, own);

            if (checkMs is not null)
            {
                checkMs[index] = ModelBuilder.ElapsedMs(checkStart, Stopwatch.GetTimestamp());
            }

            raised[index] = own;
        });

        var findings = new List<Finding>(checkModel.Problems);

        foreach (var own in raised)
        {
            findings.AddRange(own);
        }

        // A backend read that tried semantic mode, failed, and fell back to syntax
        // reports one global finding naming the concrete reason, so degraded facts
        // never pass as a clean semantic inspection. The model command decides its
        // outcome: reported in a normal check, blocking under --release.
        if (model.BackendSemantics is null && model.SemanticUnavailableReason is { Length: > 0 } unavailable)
        {
            findings.Add(new Finding(
                "semantic-read-degraded",
                $"Backend semantic read degraded to syntax: {unavailable}",
                Path.Combine(model.Config.Root, ".litespec", "project.yaml"),
                1,
                null));
        }

        // A project reports only the findings its layer claims cover.
        findings.RemoveAll(finding => !model.Config.Layers.Covers(finding.Code, model.Config.Extensions));

        // The model cache folder holds tool output the builder itself writes under
        // .litespec/.cache/, so no finding may point at it: it is safe to delete at any
        // time and never part of the closed folder set a consumer authors.
        findings.RemoveAll(finding => IsCacheFinding(model, finding));

        findings.Sort((left, right) =>
        {
            // Several checks run in parallel, so findings on one line are tied
            // by code and message to print in the same order on every run.
            var path = string.Compare(left.Path, right.Path, StringComparison.Ordinal);

            if (path != 0)
            {
                return path;
            }

            var line = left.Line.CompareTo(right.Line);

            if (line != 0)
            {
                return line;
            }

            var code = string.Compare(left.Code, right.Code, StringComparison.Ordinal);
            return code != 0 ? code : string.Compare(left.Message, right.Message, StringComparison.Ordinal);
        });

        // Merged codes can reach one defect from two checks: one code, place and subject report once.
        findings = findings
            .GroupBy(finding => (finding.Code, finding.Path, finding.Line, finding.Subject))
            .Select(group => group.First())
            .ToList();

        // A scoped check reports only the findings of its affected modules and their direct
        // contract dependents, exactly the findings a full run scopes to the same modules. A
        // finding whose attributed module no record declares is global, so a scoped run never
        // drops it for naming a module outside the declared set.
        if (scope is not null)
        {
            var declaredModules = ClosedFolderChecks.DeclaredModules(model);
            findings.RemoveAll(finding =>
                !IsUndeclaredModuleFinding(model, finding, declaredModules)
                && !ModelBuilder.InScope(model, finding, scope));
        }

        // Waivers partition against the full model, so a waiver recorded outside the scope
        // still covers the in-scope finding it names, exactly as a full run partitions it.
        var result = Suppress(model, findings);

        if (model.BuiltFromDisk && !collectTimings)
        {
            WriteFindingsCache(model, scope, result.Findings, result.Covered);

            // Computing the findings key refreshed manifest entries through fast
            // hashes; persist the single manifest once here as well as at the
            // end of the build that preceded this check.
            new ModelCacheStore(model.Config.Root).FlushFileIndex();
        }

        if (collectTimings)
        {
            RecordTimings(model, checkMs!, ModelBuilder.ElapsedMs(started, Stopwatch.GetTimestamp()));
        }

        return result;
    }

    /// <summary>Whether the finding belongs to a module no record declares, so every scope reports it as a global finding.</summary>
    /// <param name="model">The built project model resolving the finding subject and the declared modules.</param>
    /// <param name="finding">The finding to test.</param>
    /// <param name="declaredModules">The module names the records declare.</param>
    /// <returns>True when the finding attributes to a module outside the declared set; otherwise false.</returns>
    private static bool IsUndeclaredModuleFinding(ProjectModel model, Finding finding, List<string> declaredModules)
    {
        var module = AttributedModuleOf(model, finding);

        return module is { Length: > 0 }
            && !declaredModules.Any(declared => ModelOptions.ModuleMatches(declared, module));
    }

    /// <summary>The module a finding belongs to: its subject record's module, else its record file's module folder, else its code file's module folder.</summary>
    /// <param name="model">The built project model resolving the finding subject.</param>
    /// <param name="finding">The finding to attribute.</param>
    /// <returns>The attributed module name, or null when no module attributes the finding.</returns>
    private static string? AttributedModuleOf(ProjectModel model, Finding finding)
    {
        Record? subject = null;

        if (finding.Subject is not null
            && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var found))
        {
            subject = found;
        }

        string? codeModule = null;

        if (finding.Path.Length > 0
            && LiteSpec.Cli.Model.Readers.Dotnet.SourceRoots.ModulePath(model.Config, finding.Path) is { Length: > 0 } segments)
        {
            codeModule = segments[0];
        }

        return subject?.Module
            ?? (finding.Path.Length > 0 ? RecordPlacement.ModuleOf(finding.Path, model.Config) : null)
            ?? codeModule;
    }

    /// <summary>The directory and <c>*.csproj</c> listing under the consumer root, excluding build outputs and the model cache, so a stray folder or project invalidates the findings cache.</summary>
    /// <param name="root">The consumer root to list.</param>
    /// <returns>The sorted listing lines joined by line breaks, or empty when the root does not exist.</returns>
    private static string WorkspaceListing(string root)
    {
        if (!Directory.Exists(root))
        {
            return "";
        }

        var lines = new List<string>();
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var folder = pending.Pop();

            try
            {
                foreach (var project in Directory.EnumerateFiles(folder, "*.csproj"))
                {
                    lines.Add("proj:" + RelativeToRoot(root, project));
                }

                foreach (var child in Directory.EnumerateDirectories(folder))
                {
                    var relative = RelativeToRoot(root, child);

                    if (relative.Equals(ModelCacheStore.RelativeDirectory, StringComparison.Ordinal)
                        || relative.StartsWith(ModelCacheStore.RelativeDirectory + "/", StringComparison.Ordinal)
                        || SourceTree.IsSkippedAt(root, child))
                    {
                        continue;
                    }

                    lines.Add("dir:" + relative);
                    pending.Push(child);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (!string.Equals(folder, root, StringComparison.Ordinal))
                {
                    lines.Add("unreadable:" + RelativeToRoot(root, folder));
                }
            }
        }

        lines.Sort(StringComparer.Ordinal);

        return string.Join("\n", lines);
    }

    /// <summary>Whether the finding sits on the model cache folder the builder writes under <c>.litespec/.cache/</c>.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="finding">The finding to test.</param>
    /// <returns>True when the finding's path is the cache folder or sits under it.</returns>
    private static bool IsCacheFinding(ProjectModel model, Finding finding)
    {
        if (finding.Path.Length == 0)
        {
            return false;
        }

        var relative = Path.GetRelativePath(model.Config.Root, Path.GetFullPath(finding.Path)).Replace('\\', '/');

        return relative.Equals(ModelCacheStore.RelativeDirectory, StringComparison.Ordinal)
            || relative.StartsWith(ModelCacheStore.RelativeDirectory + "/", StringComparison.Ordinal);
    }

    /// <summary>Stores the checks phase makespan and the eight slowest individual checks by wall time under parallel load on the model's timings.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="checkMs">Each check's wall time under parallel load in milliseconds, in reporting order.</param>
    /// <param name="totalMs">The whole checks phase makespan in milliseconds: the wall time until the last parallel check returns, not the sum of the per-check times.</param>
    private static void RecordTimings(ProjectModel model, long[] checkMs, long totalMs)
    {
        var timings = ModelBuilder.TimingsOf(model);
        timings.ChecksMs = totalMs;
        timings.SlowestChecks =
        [
            .. Checks.Select((check, index) => new ModelBuilder.CheckTiming(CheckName(check.Run), checkMs[index]))
                .Where(entry => entry.Milliseconds >= 0)
                .OrderByDescending(entry => entry.Milliseconds)
                .ThenBy(entry => entry.Name, StringComparer.Ordinal)
                .Take(8),
        ];
        RanCheckNames.Remove(model);
        RanCheckNames.Add(
            model,
            [.. Checks.Where((_, index) => checkMs[index] >= 0).Select(check => CheckName(check.Run))]);
    }

    /// <summary>Whether a check tagged with a layer runs under a claim: an Any check always runs, and a tagged check runs only when its layer is claimed, under either practice.</summary>
    /// <param name="layer">The layer the check is tagged with.</param>
    /// <param name="claims">The layers the project claims.</param>
    /// <returns>True when the check runs.</returns>
    private static bool Covers(RecordLayer layer, LayerClaims claims) => layer switch
    {
        RecordLayer.Any => true,
        RecordLayer.Implementation => claims.Implementation is not null,
        RecordLayer.Proof => claims.Proof is not null,
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "Not a layer a check is tagged with."),
    };

    /// <summary>The names of the checks that ran in the last timed check of a model, in reporting order; empty when no timed check ran on it.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ran check names.</returns>
    internal static IReadOnlyList<string> RanCheckNamesOf(ProjectModel model) =>
        RanCheckNames.TryGetValue(model, out var names) ? names : [];

    /// <summary>The printed name of one check: its declaring type and method name.</summary>
    /// <param name="check">The check delegate.</param>
    /// <returns>The type and method name of the check.</returns>
    private static string CheckName(Action<ProjectModel, List<Finding>> check) =>
        check.Method.DeclaringType is { } type ? $"{type.Name}.{check.Method.Name}" : check.Method.Name;

    /// <summary>
    ///     The findings cache key of one check: the checker version and check set, the
    ///     combined content hash of every file the checks read (records, problems, backend,
    ///     screens, frontend facts, tests, the test run, the proof ledger and measures), the
    ///     project and carried-release configuration, plus the scoped modules (or the full-run
    ///     marker), the module filter, the changed files by content hash and the day, so any
    ///     input change, any check-logic change or any waiver expiry date change misses the
    ///     cache, and a full run never reuses findings a scoped run stored.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scope">The affected and direct dependent module names, or null for a full run.</param>
    /// <returns>The combined SHA-256 cache key.</returns>
    private static string FindingsCacheKey(ProjectModel model, HashSet<string>? scope)
    {
        var config = model.Config;
        var store = new ModelCacheStore(config.Root);
        var entries = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["checker-version"] = FindingsCacheVersion,
            ["checks"] = ModelCacheStore.HashText(string.Join(",", Checks.Select(check => CheckName(check.Run)))),
            ["scope"] = scope is null
                ? "full-scope"
                : ModelCacheStore.HashText(string.Join(",", scope.OrderBy(name => name, StringComparer.Ordinal))),
            ["semantic-unavailable"] = model.SemanticUnavailableReason ?? "",
            ["only-module"] = model.OnlyModule ?? "",
            ["date"] = DateTime.UtcNow.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["shape"] = config.Shape,
            ["stacks"] = string.Join(",", config.Stacks),
            ["extensions"] = string.Join(",", config.Extensions),
            ["manifest"] = LiteSpecHome.Root is { } home
                ? store.HashFileFast(Path.Combine(home, LiteSpecHome.ManifestFile))
                : "",
        };

        string Resolve(string path) => Path.IsPathRooted(path) ? path : Path.Combine(config.Root, path);

        void AddFile(string file)
        {
            if (file.Length > 0)
            {
                // Frontend and test facts carry root-relative file paths; resolve them against
                // the consumer root so their content hashes decide the key on every run.
                var full = Resolve(file);
                entries[RelativeToRoot(config.Root, full)] = store.HashFileFast(full);
            }
        }

        void AddText(string key, string text) => entries[key] = ModelCacheStore.HashText(text);

        foreach (var file in model.Records
            .Where(record => !record.Derived && record.File.Length > 0)
            .Select(record => record.File)
            .Distinct(StringComparer.Ordinal))
        {
            AddFile(file);
        }

        foreach (var problem in model.Problems)
        {
            AddFile(problem.Path);
        }

        foreach (var file in model.SourceTrees.Keys)
        {
            AddFile(file);
        }

        foreach (var screen in model.Screens)
        {
            AddFile(screen.File);
        }

        foreach (var comment in model.ScreenComments)
        {
            AddFile(comment.File);
        }

        foreach (var test in model.BrowserTests)
        {
            AddFile(test.File);
        }

        foreach (var test in model.Tests)
        {
            AddFile(test.File);
        }

        foreach (var comment in model.TestComments)
        {
            AddFile(comment.File);
        }

        foreach (var element in model.Code.Elements)
        {
            AddFile(element.File);
        }

        foreach (var handler in model.Code.Handlers)
        {
            AddFile(handler.File);
        }

        foreach (var reaction in model.Code.Reactions)
        {
            AddFile(reaction.File);
        }

        foreach (var job in model.Code.Jobs)
        {
            AddFile(job.File);
        }

        foreach (var codeEvent in model.Code.Events)
        {
            AddFile(codeEvent.File);
        }

        foreach (var decision in model.Code.OutboxDecisions)
        {
            AddFile(decision.File);
        }

        foreach (var producer in model.Code.EventProducers)
        {
            AddFile(producer.File);
        }

        foreach (var literal in model.Code.Literals)
        {
            AddFile(literal.File);
        }

        foreach (var stray in model.Code.StrayMarks)
        {
            AddFile(stray.File);
        }

        foreach (var seed in model.Code.Seeds)
        {
            AddFile(seed.File);
        }

        foreach (var comment in model.Code.Comments)
        {
            AddFile(comment.File);
        }

        foreach (var endpoint in model.Code.Endpoints)
        {
            AddFile(endpoint.File);
        }

        foreach (var method in model.Code.AggregateMethods)
        {
            AddFile(method.File);
        }

        foreach (var action in model.Code.AuditActions)
        {
            AddFile(action.File);
        }

        foreach (var type in model.Code.DomainTypes)
        {
            AddFile(type.File);
        }

        foreach (var implementation in model.Code.RepositoryImplementations)
        {
            AddFile(implementation.File);
        }

        foreach (var refusalSet in model.RefusalSets)
        {
            AddFile(refusalSet.File);
        }

        var facts = ModelBuilder.FrontendCodingFactsOf(model);

        foreach (var fact in facts.Invalidations)
        {
            AddFile(fact.File);
        }

        foreach (var fact in facts.PrefetchCatches)
        {
            AddFile(fact.File);
        }

        foreach (var fact in facts.RefusalSwitches)
        {
            AddFile(fact.File);
        }

        foreach (var fact in facts.VitestTests)
        {
            AddFile(fact.File);
        }

        foreach (var flags in facts.TsConfigFlags.Values)
        {
            AddFile(flags.File);
        }

        AddFile(LiteSpec.Cli.Model.Proof.ProofLedger.PathOf(config));
        AddText(
            "ledger",
            string.Join(
                "\n",
                model.Ledger.Entries
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => $"{entry.Key}={entry.Value.Commit}|{entry.Value.Outcome}|{entry.Value.Run}|{entry.Value.TreeHash}|{entry.Value.Plane ?? ""}")));

        AddText(
            "measures",
            string.Join(
                "\n",
                model.Measures
                    .OrderBy(measure => measure.Tool, StringComparer.Ordinal)
                    .ThenBy(measure => measure.Check, StringComparer.Ordinal)
                    .ThenBy(measure => measure.Source, StringComparer.Ordinal)
                    .Select(measure => $"{measure.Tool}|{measure.Check}|{measure.Passed}|{measure.Value ?? ""}|{measure.Source}")));

        foreach (var measure in model.Measures)
        {
            if (measure.Source.Length > 0 && File.Exists(Resolve(measure.Source)))
            {
                AddFile(Resolve(measure.Source));
            }
        }

        if (model.TestRun is { } run)
        {
            foreach (var file in run.Files)
            {
                AddFile(Resolve(file));
            }

            var text = new StringBuilder();
            text.Append(run.Total).Append('|').Append(run.Passed).Append('|').Append(run.Failed).Append('|').Append(run.Date ?? "").Append('\n');
            text.AppendJoin('\n', run.Flaky.OrderBy(name => name, StringComparer.Ordinal)).Append('\n');

            foreach (var (name, outcome) in run.OutcomeByTest.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                text.Append(name).Append('=').Append(outcome).Append('\n');
            }

            foreach (var (name, outcome) in run.OutcomeByMethod.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                text.Append(name).Append('=').Append(outcome).Append('\n');
            }

            foreach (var (name, outcome) in run.OutcomeByTitle.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                text.Append(name).Append('=').Append(outcome).Append('\n');
            }

            foreach (var (name, outcome) in run.OutcomeByScenario.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                text.Append(name).Append('=').Append(outcome).Append('\n');
            }

            AddText("test-run", text.ToString());
        }

        AddText("workspace-listing", WorkspaceListing(config.Root));
        AddFile(Path.Combine(config.Root, ".litespec", "project.yaml"));
        AddFile(Path.Combine(config.Root, "AGENTS.md"));
        AddFile(Path.Combine(config.Root, "CLAUDE.md"));
        AddFile(Path.Combine(config.Root, ".editorconfig"));
        AddFile(Path.Combine(config.Root, "Directory.Build.props"));
        AddFile(Path.Combine(config.Root, "Directory.Packages.props"));
        AddFile(Path.Combine(config.Root, ".config", "dotnet-tools.json"));

        foreach (var projectFile in SourceTree.Files(config.Root, ".csproj")
            .Concat(SourceTree.Files(config.Root, ".slnx"))
            .Concat(SourceTree.Files(config.Root, ".sln"))
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            AddFile(projectFile);
        }

        foreach (var extraDir in new[]
        {
            Path.Combine(config.Root, ".agents", "skills"),
            Path.Combine(config.Root, ".agents", "rules"),
            Path.Combine(config.Root, ".githooks"),
            Path.Combine(config.Root, ".github", "workflows"),
        })
        {
            if (!Directory.Exists(extraDir))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(extraDir, "*", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                AddFile(file);
            }
        }

        var changed = ModelBuilder.ChangedFilesOf(model);

        if (changed is not null)
        {
            foreach (var file in changed.OrderBy(path => path, StringComparer.Ordinal))
            {
                var relative = RelativeToRoot(config.Root, file);

                if (!relative.StartsWith(".litespec/.cache/", StringComparison.Ordinal))
                {
                    entries[$"changed:{relative}"] = store.HashFileFast(file);
                }
            }

            // The scoped diff signature: the changed paths themselves plus the affected
            // module set, so two scoped runs over different diffs never share findings
            // even when every file they read hashes alike.
            entries["changed-signature"] = ModelCacheStore.HashText(
                string.Join("\n", changed
                    .Select(file => RelativeToRoot(config.Root, file))
                    .OrderBy(path => path, StringComparer.Ordinal))
                + "|"
                + (scope is null ? "full-scope" : string.Join(",", scope.OrderBy(name => name, StringComparer.Ordinal))));
        }
        else
        {
            entries["changed-signature"] = "";
        }

        return ModelCacheStore.CombineHashes(entries.Select(entry => (entry.Key, entry.Value)));
    }

    /// <summary>The file path relative to the consumer root with forward slashes, for cache keys.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>The relative path.</returns>
    private static string RelativeToRoot(string root, string file) =>
        Path.GetRelativePath(root, Path.GetFullPath(file)).Replace('\\', '/');

    /// <summary>Loads the findings an unchanged run stored under <c>.litespec/.cache/</c>; scoped and full runs read only their own key.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scope">The affected and direct dependent module names, or null for a full run.</param>
    /// <param name="findings">The standing findings the cache lists.</param>
    /// <param name="covered">The covered findings the cache lists.</param>
    /// <returns>True when a matching cache entry was loaded; otherwise false.</returns>
    private static bool TryReadFindingsCache(
        ProjectModel model,
        HashSet<string>? scope,
        out IReadOnlyList<Finding> findings,
        out IReadOnlyList<Finding> covered)
    {
        findings = [];
        covered = [];
        var key = FindingsCacheKey(model, scope);

        if (!new ModelCacheStore(model.Config.Root).TryReadJson("check-findings", key, key, out var document)
            || document is null)
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("payload", out var payload)
                || !payload.TryGetProperty("findings", out var findingsNode)
                || findingsNode.ValueKind != JsonValueKind.Array
                || !payload.TryGetProperty("covered", out var coveredNode)
                || coveredNode.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var standing = ReadFindings(findingsNode);
            var waived = ReadFindings(coveredNode);

            if (standing is null || waived is null)
            {
                return false;
            }

            findings = standing;
            covered = waived;
            return true;
        }
    }

    /// <summary>Reads one cached findings array, or null when one entry is malformed.</summary>
    /// <param name="array">The cached findings array.</param>
    /// <returns>The findings, or null on a malformed entry.</returns>
    private static List<Finding>? ReadFindings(JsonElement array)
    {
        var findings = new List<Finding>();

        foreach (var entry in array.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || StringProperty(entry, "code") is not { Length: > 0 } code
                || StringProperty(entry, "message") is not { } message
                || StringProperty(entry, "path") is not { } path
                || !entry.TryGetProperty("line", out var lineNode)
                || lineNode.ValueKind != JsonValueKind.Number
                || !lineNode.TryGetInt32(out var line))
            {
                return null;
            }

            findings.Add(new Finding(code, message, path, line, StringProperty(entry, "subject"))
            {
                Reader = StringProperty(entry, "reader"),
                ReaderIsQualified = !entry.TryGetProperty("readerIsQualified", out var qualifiedNode)
                    || qualifiedNode.ValueKind != JsonValueKind.False,
            });
        }

        return findings;
    }

    /// <summary>Reads one string property of a cached JSON object, or null when it is missing, null or not a string.</summary>
    /// <param name="entry">The cached JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? StringProperty(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Stores the findings of one check under <c>.litespec/.cache/</c> keyed by the findings cache key; a full run stores under the full-run key.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="scope">The affected and direct dependent module names, or null for a full run.</param>
    /// <param name="findings">The standing findings to store.</param>
    /// <param name="covered">The covered findings to store.</param>
    private static void WriteFindingsCache(
        ProjectModel model,
        HashSet<string>? scope,
        IReadOnlyList<Finding> findings,
        IReadOnlyList<Finding> covered)
    {
        var key = FindingsCacheKey(model, scope);
        new ModelCacheStore(model.Config.Root).WriteJson("check-findings", key, key, writer =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("findings");
            writer.WriteStartArray();

            foreach (var finding in findings)
            {
                WriteFinding(writer, finding);
            }

            writer.WriteEndArray();
            writer.WritePropertyName("covered");
            writer.WriteStartArray();

            foreach (var finding in covered)
            {
                WriteFinding(writer, finding);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        ModelBuilder.CacheStatsOf(model).FindingsCacheWrites++;
    }

    /// <summary>Writes one finding as one cached JSON object.</summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="finding">The finding to write.</param>
    private static void WriteFinding(Utf8JsonWriter writer, Finding finding)
    {
        writer.WriteStartObject();
        writer.WriteString("code", finding.Code);
        writer.WriteString("message", finding.Message);
        writer.WriteString("path", finding.Path);
        writer.WriteNumber("line", finding.Line);

        if (finding.Subject is null)
        {
            writer.WriteNull("subject");
        }
        else
        {
            writer.WriteString("subject", finding.Subject);
        }

        if (finding.Reader is null)
        {
            writer.WriteNull("reader");
        }
        else
        {
            writer.WriteString("reader", finding.Reader);
        }

        writer.WriteBoolean("readerIsQualified", finding.ReaderIsQualified);
        writer.WriteEndObject();
    }

    /// <summary>
    ///     Partitions findings into the ones that stand and the ones a waiver covers. Suppression
    ///     discovery is single-plan per check invocation: this partition is the one call a check
    ///     makes, and a repeated check of the same model with unchanged findings, waiver records
    ///     and date reuses the memoized partition instead of discovering waivers again.
    /// </summary>
    /// <param name="model">The built project model the findings belong to.</param>
    /// <param name="findings">The findings from every check, in sorted order.</param>
    /// <returns>The standing findings and the suppressed findings.</returns>
    private static (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Suppress(
        ProjectModel model, List<Finding> findings)
    {
        var key = SuppressionKey(model, findings);

        lock (SuppressGate)
        {
            if (SuppressMemos.TryGetValue(model, out var memo) && memo.Key == key)
            {
                return memo.Result;
            }

            var result = Suppression.Partition(
                findings,
                model.Records,
                model.Config.Root,
                DateTime.UtcNow.Date,
                home => ModelBuilder.UseCaseOf(model, home)?.Id,
                null);
            SuppressMemos.Remove(model);
            SuppressMemos.Add(model, new SuppressMemo(key, result));
            return result;
        }
    }

    /// <summary>The fingerprint of one suppression partition: the date, every record identity, every waiver record as written, and every finding identity.</summary>
    /// <param name="model">The built project model the findings belong to.</param>
    /// <param name="findings">The findings to partition, in sorted order.</param>
    /// <returns>The combined SHA-256 fingerprint.</returns>
    private static string SuppressionKey(ProjectModel model, List<Finding> findings)
    {
        var text = new StringBuilder();
        text.Append(DateTime.UtcNow.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('\n');

        foreach (var record in model.Records)
        {
            if (!record.Derived)
            {
                text.Append(record.Id).Append('\n');
            }
        }

        foreach (var waiver in model.Records.Where(record => !record.Derived && record.Type == "waiver"))
        {
            text.Append(waiver.Raw.GetRawText()).Append('\n');
        }

        foreach (var finding in findings)
        {
            text.Append(finding.Code).Append('|')
                .Append(finding.Path).Append('|')
                .Append(finding.Line).Append('|')
                .Append(finding.Subject ?? "").Append('|')
                .Append(finding.Message).Append('\n');
        }

        return ModelCacheStore.HashText(text.ToString());
    }

    /// <summary>Whether the file sits under the project's implementation decisions folder.</summary>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <param name="file">The file path to test.</param>
    /// <returns>True when the file sits under the implementation decisions folder.</returns>
    internal static bool UnderImplementationDecisions(ConsumerConfig config, string file) =>
        MarkChecks.UnderImplementationDecisions(config, file);
}

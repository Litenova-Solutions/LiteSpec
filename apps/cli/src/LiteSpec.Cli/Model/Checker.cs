using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.RegularExpressions;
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

    /// <summary>The names of the checks that ran in the last timed check of each model, in reporting order.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, string[]> RanCheckNames = new();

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
        Implementation(FrontendPlacementChecks.Run),
        Implementation(ClosedFolderChecks.Run),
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
        Any(GraphChecks.RunExercises),
        Any(ContractChecks.RunDoors),
        Any(ExtensionFieldChecks.Run),
        Any(AuditTargetChecks.Run),
        Any(ScopeChecks.Run),
        Any(AgentProtocolChecks.RunRegion),
        Any(AgentProtocolChecks.RunSkill),
        Any(AgentProtocolChecks.RunUnreached),
        Any(ToolchainChecks.Run),
        Any(DecisionChecks.RunKind),
        Implementation(DecisionChecks.RunScope),
        Implementation(DecisionChecks.RunHome),
        Any(ConventionChecks.RunFolder),
        Any(ConventionChecks.RunScope),
        Any(ConventionChecks.RunUnreached),
        Implementation(RunAggregateStateParityBridge)
    ];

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

        // The checks only read the built model, so they run in parallel, each into its
        // own list, taking the next check as a thread frees; the lists join in the order above.
        // A check tagged with an unclaimed layer is skipped before it runs: every code it can
        // emit names that layer, so the layer filter below would discard each of its findings.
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
        _ = model.ById;
        _ = model.RecordsByType;

        if (model.Config.ReadsCode)
        {
            _ = LiteSpec.Cli.Model.Checks.Review.ReviewSources.Trees(model);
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
            tagged.Run(model, own);

            if (checkMs is not null)
            {
                checkMs[index] = ModelBuilder.ElapsedMs(checkStart, Stopwatch.GetTimestamp());
            }

            raised[index] = own;
        });

        var findings = new List<Finding>(model.Problems);

        foreach (var own in raised)
        {
            findings.AddRange(own);
        }

        // A project reports only the findings its layer claims cover.
        findings.RemoveAll(finding => !model.Config.Layers.Covers(finding.Code, model.Config.Extensions));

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

        var result = Suppress(model, findings);

        if (collectTimings)
        {
            RecordTimings(model, checkMs!, ModelBuilder.ElapsedMs(started, Stopwatch.GetTimestamp()));
        }

        return result;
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

    /// <summary>Partitions findings into the ones that stand and the ones a waiver covers.</summary>
    /// <param name="model">The built project model the findings belong to.</param>
    /// <param name="findings">The findings from every check, in sorted order.</param>
    /// <returns>The standing findings and the suppressed findings.</returns>
    private static (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Suppress(
        ProjectModel model, List<Finding> findings)
    {
        var codes = CodesOfProvision();

        return Suppression.Partition(
            findings,
            model.Records,
            model.Config.Root,
            DateTime.UtcNow.Date,
            home => ModelBuilder.UseCaseOf(model, home)?.Id,
            provision => codes.TryGetValue(provision, out var governed) ? governed : []);
    }

    /// <summary>
    ///     The finding codes each provision governs, from the codes its Checked by
    ///     line names, and the codes each page governs, the union of its provisions' codes.
    ///     Built once per check, so a waiver covers its provision or its page.
    /// </summary>
    /// <returns>The finding codes governed by each provision or page identifier, or an empty map when no LiteSpec home is found.</returns>
    private static Dictionary<string, IReadOnlyList<string>> CodesOfProvision()
    {
        var empty = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var home = LiteSpecHome.Root;

        if (home is null || !Directory.Exists(Path.Combine(home, "docs")))
        {
            return empty;
        }

        var governed = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var pages = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var row in Provisions.Collect(home))
        {
            var codes = new List<string>();

            foreach (Match match in CodeSpan.Matches(row.Evidence))
            {
                var code = match.Groups["code"].Value;

                if (FindingCodes.IsKnown(code) && !codes.Contains(code))
                {
                    codes.Add(code);
                }
            }

            if (codes.Count == 0)
            {
                continue;
            }

            governed[row.Id] = codes;

            var page = row.Id.Split('#')[0];

            if (!pages.TryGetValue(page, out var pageCodes))
            {
                pageCodes = [];
                pages[page] = pageCodes;
            }

            foreach (var code in codes.Where(candidate => !pageCodes.Contains(candidate)))
            {
                pageCodes.Add(code);
            }
        }

        foreach (var (page, pageCodes) in pages)
        {
            governed[page] = pageCodes;
        }

        return governed;
    }

    /// <summary>The pattern matching one backtick-quoted code span in a Checked by line.</summary>
    private static readonly Regex CodeSpan = new("`(?<code>[^`]+)`", RegexOptions.Compiled);

    /// <summary>Whether the file sits under the project's implementation decisions folder.</summary>
    /// <param name="config">The consumer configuration holding the project root.</param>
    /// <param name="file">The file path to test.</param>
    /// <returns>True when the file sits under the implementation decisions folder.</returns>
    internal static bool UnderImplementationDecisions(ConsumerConfig config, string file) =>
        MarkChecks.UnderImplementationDecisions(config, file);
}

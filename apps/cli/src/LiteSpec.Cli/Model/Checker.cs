using System.Collections.Concurrent;
using System.Diagnostics;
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

    /// <summary>Every check in reporting order. Each reads the built model and adds its findings to the list it is given.</summary>
    private static readonly Action<ProjectModel, List<Finding>>[] Checks =
    [
        SchemaChecks.Run,
        IdentifierChecks.Run,
        DuplicateKeyChecks.Run,
        RecordNameChecks.RunNames,
        RecordNameChecks.Run,
        CitationChecks.Run,
        ProseReferenceChecks.Run,
        GateChecks.Run,
        RuleStatementChecks.Run,
        WaiverChecks.Run,
        ProofChecks.Run,
        ProofChecks.RunStepUnimplemented,
        ProofChecks.RunUnverified,
        ProofChecks.RunProofInvalid,
        RefusalOwnershipChecks.Run,
        RefusalPlacementChecks.Run,
        ResultScenarioChecks.Run,
        ScenarioResultChecks.Run,
        GuardRaceChecks.Run,
        FulfilmentChecks.Run,
        FulfilmentChecks.RunRequirementCited,
        FulfilmentChecks.RunConstraintCited,
        LinkChecks.Run,
        LinkDirectionChecks.Run,
        SourcedStatementChecks.Run,
        ConstraintChecks.Run,
        FormatChecks.Run,
        TemplateValueChecks.Run,
        SizeTypeChecks.Run,
        ReachChecks.RunReach,
        ReachChecks.RunBehavior,
        ReachChecks.RunIntentUnreached,
        ReachChecks.RunRoleOrphan,
        ReachChecks.RunPermissionOrphan,
        ReachChecks.RunRoleGranted,
        AccessChecks.Run,
        UseCaseVerbChecks.Run,
        FolderChecks.Run,
        LocalityChecks.Run,
        DuplicateLogicChecks.Run,
        LiteSpec.Cli.Model.Checks.Review.RepositoryBudgetChecks.Run,
        LiteSpec.Cli.Model.Checks.Review.EffectsQueriesBudgetChecks.Run,
        LiteSpec.Cli.Model.Checks.Review.HandlerSizeChecks.Run,
        LiteSpec.Cli.Model.Checks.Review.FlatNullableChecks.Run,
        BackendPlacementChecks.Run,
        TestPlacementChecks.Run,
        FrontendPlacementChecks.Run,
        ClosedFolderChecks.Run,
        IdentifierPlacementChecks.Run,
        DefinitionChecks.Run,
        IdempotencyReplayChecks.Run,
        MarkChecks.Run,
        ReactionSubscriptionChecks.Run,
        OutboxDecisionChecks.Run,
        SyncFileChecks.Run,
        ScreenChecks.Run,
        UiBlueprintChecks.Run,
        UiDetailLevelChecks.Run,
        WriteChecks.Run,
        ResultChecks.Run,
        MessageFieldChecks.Run,
        RefusalDeclarationChecks.Run,
        EffectChecks.Run,
        ApiOperationChecks.Run,
        ClientFreshnessChecks.Run,
        ReasonlessNameChecks.Run,
        RepositoryUseChecks.Run,
        PartChecks.Run,
        OperationsChecks.Run,
        SettingChecks.Run,
        DependencyChecks.Run,
        AnalyzerSuppressionChecks.Run,
        LifecycleChecks.Run,
        PrivacyChecks.RunErasure,
        PrivacyChecks.RunRetention,
        ErasureParticipantChecks.Run,
        CalculationChecks.Run,
        AutomationChecks.RunOnFailurePlacement,
        AutomationChecks.RunReactionTrigger,
        CompensationChecks.Run,
        AsyncSettleChecks.Run,
        MeasuredChecks.Run,
        GraphChecks.RunOrphaned,
        GraphChecks.RunReferenceOverlap,
        GraphChecks.RunRuleTablePack,
        RuleTableChecks.RunValueClosedSet,
        RuleTableChecks.RunKeyResolves,
        RuleTableChecks.RunRolePlayed,
        RuleTableChecks.RunEmptySummary,
        RuleTableChecks.RunCoverage,
        RuleTableChecks.RunExplanationLanguages,
        RuleTableChecks.RunAmountSign,
        RulebookChecks.RunVariationUndeclared,
        RulebookChecks.RunSetMissing,
        ParentChecks.Run,
        IntentChecks.Run,
        CastChecks.Run,
        GraphChecks.RunStepUnserved,
        EffectLoopChecks.Run,
        ReadModelChecks.Run,
        ConsistencyChecks.RunConsistency,
        QueryChecks.RunQueryOutput,
        QueryChecks.RunPaging,
        QueryChecks.RunWidening,
        QueryEdgeChecks.Run,
        CommandEdgeChecks.Run,
        ProcessStepChecks.Run,
        AutomationAccessChecks.Run,
        IdempotencyKeyChecks.Run,
        ModuleEventSubscriberChecks.Run,
        DomainEventOutcomeChecks.Run,
        EnforcementJobChecks.Run,
        SingleAggregateChecks.Run,
        FreshnessChecks.Run,
        GraphChecks.RunSettingDefault,
        ConsistencyChecks.RunReservation,
        GraphChecks.RunNotificationSender,
        RequirementChecks.Run,
        AutomationChecks.RunOutcomes,
        AutomationChecks.RunSchedule,
        ProseChecks.Run,
        ConsistencyChecks.RunManyAggregates,
        ConsistencyChecks.RunAtomicityDrift,
        ConsistencyChecks.RunAtomicityInvalid,
        ConsistencyChecks.RunGuard,
        RuleBindsChecks.Run,
        ContractChecks.RunTypedInputs,
        ContractChecks.RunIdentifiedParts,
        CallerIdentifierChecks.Run,
        GraphChecks.RunExercises,
        ContractChecks.RunDoors,
        ExtensionFieldChecks.Run,
        AuditTargetChecks.Run,
        ScopeChecks.Run,
        AgentProtocolChecks.RunRegion,
        AgentProtocolChecks.RunSkill,
        AgentProtocolChecks.RunUnreached,
        ToolchainChecks.Run,
        DecisionChecks.RunKind,
        DecisionChecks.RunScope,
        DecisionChecks.RunHome,
        ConventionChecks.RunFolder,
        ConventionChecks.RunScope,
        ConventionChecks.RunUnreached,
        RunAggregateStateParityBridge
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
    /// <param name="collectTimings">Whether to record the wall-clock milliseconds each check took on the model's timings.</param>
    /// <returns>The findings that stand and the findings waivers cover, each in sorted order.</returns>
    public static (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Check(ProjectModel model, bool collectTimings = false)
    {
        var started = collectTimings ? Stopwatch.GetTimestamp() : 0;

        // The checks only read the built model, so they run in parallel, each into its
        // own list, taking the next check as a thread frees; the lists join in the order above.
        var raised = new List<Finding>[Checks.Length];
        var checkMs = collectTimings ? new long[Checks.Length] : null;

        WideStack.ForEach(Checks.Length, index =>
        {
            var own = new List<Finding>();
            var checkStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
            Checks[index](model, own);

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

    /// <summary>Stores the checks wall-clock total and the eight slowest individual checks on the model's timings.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="checkMs">Each check's elapsed milliseconds, in reporting order.</param>
    /// <param name="totalMs">The whole checks wall-clock milliseconds.</param>
    private static void RecordTimings(ProjectModel model, long[] checkMs, long totalMs)
    {
        var timings = ModelBuilder.TimingsOf(model);
        timings.ChecksMs = totalMs;
        timings.SlowestChecks =
        [
            .. Checks.Select((check, index) => new ModelBuilder.CheckTiming(CheckName(check), checkMs[index]))
                .OrderByDescending(entry => entry.Milliseconds)
                .ThenBy(entry => entry.Name, StringComparer.Ordinal)
                .Take(8),
        ];
    }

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

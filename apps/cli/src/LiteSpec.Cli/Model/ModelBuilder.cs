using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Readers;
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

namespace LiteSpec.Cli.Model;

/// <summary>
///     Builds the project model: reads records, code, screens, tests, the test run,
///     and measured-check results, then computes the implements,
///     calls and proves links and the proof states.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
static partial class ModelBuilder
{
    /// <summary>The timings recorded for each built model, keyed by the model itself so no model field carries them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ModelTimings> TimingStore = new();

    /// <summary>The version 2 frontend facts of each built model, keyed by the model itself so no model field carries them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FrontendCodingFacts> FrontendFactsStore = new();

    /// <summary>The changed-file scope of one built model, keyed by the model itself so no model field carries it.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, HashSet<string>> ChangedFilesStore = new();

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
    internal static void SetChangedFiles(ProjectModel model, HashSet<string> files) =>
        ChangedFilesStore.Add(model, files);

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
    /// <param name="forSync">Whether to skip frontend, scenario, test-run, and proof-ledger readers unused by sync.</param>
    /// <returns>The built project model.</returns>
    public static ProjectModel Build(ConsumerConfig config, string? onlyModule = null, bool collectTimings = false, bool forSync = false)
    {
        var model = new ProjectModel
        {
            Config = config,
            OnlyModule = string.IsNullOrWhiteSpace(onlyModule) ? null : onlyModule,
        };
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
        var stacks = config.ReadsCode ? StackReaders.For(config) : null;
        var backendRun = stacks is null
            ? null
            : WideStack.Start(() =>
            {
                var started = collectTimings ? Stopwatch.GetTimestamp() : 0;
                var backendRead = stacks.Backend is DotnetBackendReader
                    ? onlyModule is { Length: > 0 }
                        ? DotnetBackendReader.ReadForModule(config, onlyModule, includeSemantics: !forSync)
                        : forSync
                            ? DotnetBackendReader.ReadWithoutSemantics(config)
                            : stacks.Backend.Read(config)
                    : stacks.Backend.Read(config);
                backendMs = collectTimings ? ElapsedMs(started, Stopwatch.GetTimestamp()) : 0;

                return backendRead;
            });
        var scenarioRun = stacks is null || forSync
            ? null
            : WideStack.Start(() => stacks.Scenarios.Read(config));

        var recordsStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var read = RecordReader.Read(config);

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

        return model;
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

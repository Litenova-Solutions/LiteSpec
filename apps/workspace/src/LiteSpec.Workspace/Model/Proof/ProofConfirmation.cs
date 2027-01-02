using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Proof;

/// <summary>
///     Confirms what a test proves: whether a backend or browser test's claim on a
///     scenario, a rule, or a self-confirming record holds through the public
///     boundary the test drives.
/// </summary>
static class ProofConfirmation
{
    /// <summary>Computes the proves links of every backend and browser test.</summary>
    /// <param name="model">The project model.</param>
    public static void Compute(ProjectModel model)
    {
        IngestProbeReports(model);
        var index = ProofIndex.Build(model);
        var faceted = model.Code.Elements
            .Where(element => element.Marks.Any(mark => mark.Verb == MarkVerb.Proves && mark.Facet is { Length: > 0 }))
            .ToList();

        var backend = new List<ProvesLink>[model.Tests.Count];

        void FillBackend(int slot)
        {
            var test = model.Tests[slot];
            var passing = model.TestRun is not null
                && model.TestRun.OutcomeByMethod.TryGetValue(test.Name, out var outcome)
                    ? outcome == "Passed"
                    : (bool?)null;
            var links = new List<ProvesLink>(test.Claims.Count);

            foreach (var claim in test.Claims)
            {
                links.Add(new ProvesLink(
                    test.Name, claim, Confirm(model, index, test, claim), passing, Indirect(index, claim),
                    BackendPlane(faceted, test, claim)));
            }

            backend[slot] = links;
        }

        if (model.Tests.Count > 32)
        {
            System.Threading.Tasks.Parallel.For(0, model.Tests.Count, FillBackend);
        }
        else
        {
            for (var slot = 0; slot < model.Tests.Count; slot++)
            {
                FillBackend(slot);
            }
        }

        foreach (var links in backend)
        {
            model.Proves.AddRange(links);
        }

        var browser = new List<ProvesLink>[model.BrowserTests.Count];

        void FillBrowser(int slot)
        {
            var test = model.BrowserTests[slot];
            var passing = model.TestRun?.PassingOfTitle(test.Title);
            var links = new List<ProvesLink>(test.Proves.Count);

            foreach (var claim in test.Proves)
            {
                links.Add(new ProvesLink(
                    test.Title, claim, BrowserConfirm(model, index, test, claim), passing, Indirect(index, claim),
                    PlaneOfClaim(claim) ?? ElementPlane(faceted, BaseClaimOf(claim), null, null, test.File)));
            }

            browser[slot] = links;
        }

        if (model.BrowserTests.Count > 32)
        {
            System.Threading.Tasks.Parallel.For(0, model.BrowserTests.Count, FillBrowser);
        }
        else
        {
            for (var slot = 0; slot < model.BrowserTests.Count; slot++)
            {
                FillBrowser(slot);
            }
        }

        foreach (var links in browser)
        {
            model.Proves.AddRange(links);
        }

        // Vitest unit and component tests from the frontend reader confirm through the
        // same claim rules: a test with no expect call proves nothing, and a claim on a
        // requirement, decision, external system, or integration event must cite its
        // target in the test title, file, or facts.
        foreach (var fact in ModelBuilder.FrontendCodingFactsOf(model).VitestTests)
        {
            var passing = model.TestRun?.PassingOfTitle(fact.Title);

            foreach (var claim in fact.Proves)
            {
                model.Proves.Add(new ProvesLink(
                    fact.Title, claim, VitestConfirm(model, index, fact, claim), passing, Indirect(index, claim),
                    PlaneOfClaim(claim) ?? ElementPlane(faceted, BaseClaimOf(claim), null, null, fact.File)));
            }
        }

        // A result file proves a scenario directly only when the outcome is trusted:
        // a probe outcome from .litespec/verify/report.json or
        // .litespec/verify/full-report.json for a scenario holding a probe object, or
        // an outcome with a matching scanned test. An unverified JUnit
        // litespec.proves property with neither proves nothing.
        if (model.TestRun is not null)
        {
            var probeRun = model.TestRun.Files.Any(file =>
            {
                var path = file.Replace('\\', '/');

                return path.EndsWith(".litespec/verify/report.json", StringComparison.Ordinal)
                    || path.EndsWith(".litespec/verify/full-report.json", StringComparison.Ordinal);
            });
            var proved = model.TestRun.OutcomeByScenario
                .OrderBy(entry => entry.Key, StringComparer.Ordinal);

            foreach (var (claim, outcome) in proved)
            {
                if (!model.ById.TryGetValue(claim, out var claimed) || claimed.Type != RecordTypes.Scenario)
                {
                    continue;
                }

                var hasProbe = claimed.Raw.ValueKind == JsonValueKind.Object
                    && claimed.Raw.TryGetProperty("probe", out var probe)
                    && probe.ValueKind == JsonValueKind.Object;
                var scanned = model.Tests.Any(test =>
                        test.Claims.Any(claimedId => string.Equals(claimedId, claim, StringComparison.Ordinal)))
                    || model.BrowserTests.Any(test =>
                        test.Proves.Any(claimedId => string.Equals(claimedId, claim, StringComparison.Ordinal)));

                var nonDotnetJUnitOnly = !probeRun
                    && (model.Config.Layers.Proof == LayerPractice.Own
                        || (model.Tests.Count == 0 && model.BrowserTests.Count == 0));

                if (!((probeRun && hasProbe) || scanned || nonDotnetJUnitOnly))
                {
                    continue;
                }

                model.Proves.Add(new ProvesLink(
                    claim, claim, true, outcome == "Passed", Indirect(index, claim)));
            }
        }

        ComputeExercised(model, index);
        CheckPlaceholderProbes(model);
    }

    /// <summary>
    ///     Ingests scenario-probe outcomes from the verify reports into the test run:
    ///     every probe entry of <c>.litespec/verify/report.json</c> and of
    ///     <c>.litespec/verify/full-report.json</c> merges into
    ///     <c>OutcomeByScenario</c>, so a probe run proves its scenario whether verify
    ///     ran alone or through the full verification. An unreachable probe records no
    ///     outcome. A report that cannot be read records nothing.
    /// </summary>
    /// <param name="model">The project model whose test run receives the probe outcomes.</param>
    private static void IngestProbeReports(ProjectModel model)
    {
        foreach (var relative in new[] { ".litespec/verify/report.json", ".litespec/verify/full-report.json" })
        {
            var absolute = Path.Combine(model.Config.Root, relative.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(absolute))
            {
                continue;
            }

            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(File.ReadAllBytes(absolute));
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            using (document)
            {
                var added = 0;
                var passed = 0;

                foreach (var (scenario, outcome) in ProbeOutcomesOf(document.RootElement))
                {
                    model.TestRun ??= new TestRun();
                    var known = model.TestRun.OutcomeByScenario.ContainsKey(scenario);
                    model.TestRun.MergeOutcome(model.TestRun.OutcomeByScenario, scenario, outcome);
                    model.TestRun.MergeOutcome(model.TestRun.OutcomeByTest, scenario, outcome);

                    if (!known && model.TestRun.OutcomeByScenario[scenario] == outcome)
                    {
                        added++;
                        passed += outcome == "Passed" ? 1 : 0;
                    }
                }

                if (added == 0)
                {
                    continue;
                }

                model.TestRun!.Total += added;
                model.TestRun.Passed += passed;
                model.TestRun.Failed += added - passed;

                if (!model.TestRun.Files.Contains(relative, StringComparer.Ordinal))
                {
                    model.TestRun.Files.Add(relative);
                }

                model.TestRun.Date ??= File.GetLastWriteTimeUtc(absolute)
                    .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    ///     The scenario-probe outcomes a verify report states: every entry of every
    ///     <c>probes</c> array in the document, wherever it sits, whose result reads
    ///     passed or failed. An unreachable or missing result yields no outcome.
    /// </summary>
    /// <param name="root">The parsed verify report document.</param>
    /// <returns>The scenario outcomes the report states, in document order.</returns>
    private static List<(string Scenario, string Outcome)> ProbeOutcomesOf(JsonElement root)
    {
        var outcomes = new List<(string Scenario, string Outcome)>();

        void Visit(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Object)
            {
                if (value.TryGetProperty("probes", out var probes) && probes.ValueKind == JsonValueKind.Array)
                {
                    foreach (var probe in probes.EnumerateArray())
                    {
                        if (probe.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        var scenario = TextOf(probe, "scenario") ?? TextOf(probe, "scenarioId");
                        var result = TextOf(probe, "result")?.Trim().ToLowerInvariant();
                        var outcome = result switch
                        {
                            "passed" or "pass" => "Passed",
                            "failed" or "fail" => "Failed",
                            _ => null,
                        };

                        if (scenario is { Length: > 0 } && outcome is not null)
                        {
                            outcomes.Add((scenario, outcome));
                        }
                    }
                }

                foreach (var property in value.EnumerateObject())
                {
                    Visit(property.Value);
                }
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray())
                {
                    Visit(item);
                }
            }
        }

        Visit(root);

        return outcomes;
    }

    /// <summary>The string a JSON object property holds, or null when it holds none.</summary>
    /// <param name="holder">The JSON object to read.</param>
    /// <param name="name">The property name to read.</param>
    /// <returns>The property text, or null.</returns>
    private static string? TextOf(JsonElement holder, string name) =>
        holder.ValueKind == JsonValueKind.Object
        && holder.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    ///     A flow step is exercised when a passing test proved a scenario of a
    ///     use case that serves the step.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    private static void ComputeExercised(ProjectModel model, ProofIndex index)
    {
        foreach (var link in model.Proves)
        {
            if (link.Passing != true || !link.Confirmed)
            {
                continue;
            }

            if (!model.ById.TryGetValue(link.Claim, out var scenario) || scenario.Type != RecordTypes.Scenario)
            {
                continue;
            }

            if (!Identifiers.TrySplit(scenario.Id, out _, out var home, out _) || home is null
                || index.UseCaseOf(home) is not { } useCase)
            {
                continue;
            }

            foreach (var step in useCase.Ids(RecordFields.Serves))
            {
                if (step.StartsWith("step/", StringComparison.Ordinal))
                {
                    model.ExercisedSteps.Add(step);
                }
            }
        }
    }

    /// <summary>The proof plane a claim carries after its number sign, or null for a bare claim.</summary>
    /// <param name="claim">The claimed record identifier as written.</param>
    /// <returns>The proof plane facet, or null when the claim is bare.</returns>
    private static string? PlaneOfClaim(string claim) =>
        Identifiers.TrySplitFacet(claim, MarkVerb.Proves, out _, out var facet) && facet is { Length: > 0 } ? facet : null;

    /// <summary>The bare record identifier a claim names, without any proof plane facet.</summary>
    /// <param name="claim">The claimed record identifier as written.</param>
    /// <returns>The bare record identifier.</returns>
    private static string BaseClaimOf(string claim) =>
        Identifiers.TrySplitFacet(claim, MarkVerb.Proves, out var baseId, out _) ? baseId : claim;

    /// <summary>
    ///     The proof plane of a backend test's claim: the plane the claim itself
    ///     carries when it has one, else the facet of the proves mark on the
    ///     test's marked element, matched by class and member, then by member
    ///     and file.
    /// </summary>
    /// <param name="faceted">The marked elements carrying a faceted proves mark.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="claim">The claimed record identifier.</param>
    /// <returns>The proof plane facet, or null for a bare mark.</returns>
    private static string? BackendPlane(IReadOnlyList<MarkedElement> faceted, CodeScenarioTest test, string claim)
    {
        if (PlaneOfClaim(claim) is { Length: > 0 } plane)
        {
            return plane;
        }

        var baseId = BaseClaimOf(claim);

        if (test.ClaimPlanes.TryGetValue(baseId, out var recordedPlane) && recordedPlane.Length > 0)
        {
            return recordedPlane;
        }

        var dot = test.Name.LastIndexOf('.');
        var member = dot >= 0 ? test.Name[(dot + 1)..] : test.Name;

        return ElementPlane(faceted, baseId, test.Class, member, test.File)
            ?? ElementPlane(faceted, baseId, null, member, test.File);
    }

    /// <summary>
    ///     The facet of the first proves mark naming <paramref name="baseId" /> on an
    ///     element matching every given selector: class, member, and, when no class
    ///     is given, file. Null when no element matches.
    /// </summary>
    /// <param name="elements">The marked elements carrying a faceted proves mark.</param>
    /// <param name="baseId">The bare claimed record identifier.</param>
    /// <param name="cls">The class name to match, or null for any class.</param>
    /// <param name="member">The member name to match, or null for any member.</param>
    /// <param name="file">The file to match when no class is given, or null.</param>
    /// <returns>The proof plane facet, or null.</returns>
    private static string? ElementPlane(IReadOnlyList<MarkedElement> elements, string baseId, string? cls, string? member, string? file)
    {
        foreach (var element in elements)
        {
            if (cls is not null && !string.Equals(element.Class, cls, StringComparison.Ordinal))
            {
                continue;
            }

            if (member is not null && !string.Equals(element.Member, member, StringComparison.Ordinal))
            {
                continue;
            }

            if (cls is null && file is not null && !SameFile(element.File, file))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Proves
                    && string.Equals(mark.RecordId, baseId, StringComparison.Ordinal)
                    && mark.Facet is { Length: > 0 } facet)
                {
                    return facet;
                }
            }
        }

        return null;
    }

    /// <summary>Whether two file paths name the same file, ignoring separator style and a leading directory on either side.</summary>
    /// <param name="left">The first path.</param>
    /// <param name="right">The second path.</param>
    /// <returns>True when the paths match exactly or one ends with the other at a separator.</returns>
    private static bool SameFile(string left, string right)
    {
        var a = left.Replace('\\', '/');
        var b = right.Replace('\\', '/');

        return string.Equals(a, b, StringComparison.Ordinal)
            || a.EndsWith("/" + b, StringComparison.Ordinal)
            || b.EndsWith("/" + a, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The lookups the confirmation paths read, indexed once from the model so no
    ///     per-test path scans every record, endpoint, screen, or reaction. Every
    ///     dictionary is filled by <see cref="Build" /> before any parallel
    ///     confirmation starts, and the build warms the model's own lazy indexes, so a
    ///     worker thread only reads fully built dictionaries.
    /// </summary>
    private sealed class ProofIndex
    {
        /// <summary>Gets the use case each home name names, the first when names repeat.</summary>
        public required IReadOnlyDictionary<string, Record> UseCasesByHome { get; init; }

        /// <summary>Gets the PascalCase leaf name of every aggregate record.</summary>
        public required HashSet<string> AggregatePascalNames { get; init; }

        /// <summary>Gets the aggregate whose folder holds each use case, by use case id.</summary>
        public required Dictionary<string, Record?> AggregateByUseCaseId { get; init; }

        /// <summary>Gets the ids of the use cases a reaction or job runs.</summary>
        public required IReadOnlySet<string> BackgroundUseCaseIds { get; init; }

        /// <summary>Gets whether each scenario is indirect: its use case runs in the background only.</summary>
        public required Dictionary<string, bool> IndirectByScenarioId { get; init; }

        /// <summary>Gets the endpoints with a route, grouped by the use case id they serve.</summary>
        public required Dictionary<string, List<EndpointOperation>> EndpointsByUseCaseId { get; init; }

        /// <summary>Gets the routed screens, grouped by each use case id they offer.</summary>
        public required Dictionary<string, List<Record>> ScreensByOfferedUseCaseId { get; init; }

        /// <summary>Gets the jobs that run each use case, by the id of the use case they run.</summary>
        public required Dictionary<string, List<Record>> JobsByRunsUseCaseId { get; init; }

        /// <summary>Gets the events that set each use case off, by use case id.</summary>
        public required Dictionary<string, HashSet<string>> TriggerEventsByUseCaseId { get; init; }

        /// <summary>Gets the producer use cases of each use case, by use case id.</summary>
        public required Dictionary<string, List<Record>> ProducersByUseCaseId { get; init; }

        /// <summary>Gets the declared refusal code each synced C# <c>*RefusalCodes.Member</c> constant resolves to.</summary>
        public required Dictionary<string, string> RefusalConstantToCode { get; init; }

        /// <summary>Gets each reaction, job, or process record indexed by its leaf home name.</summary>
        public required Dictionary<string, Record> TriggerHomesByName { get; init; }

        /// <summary>Gets the method names declared on each aggregate type, by aggregate PascalCase name.</summary>
        public required Dictionary<string, HashSet<string>> AggregateMethodsByType { get; init; }

        /// <summary>Gets the implementing C# type names for each rule record, from implements marks.</summary>
        public required Dictionary<string, HashSet<string>> ImplementersByRuleId { get; init; }

        /// <summary>Gets the implementing Domain C# type names for each use case (directly or via governing rules).</summary>
        public required Dictionary<string, HashSet<string>> DomainImplementersByUseCaseId { get; init; }

        /// <summary>Builds the lookups from the model and warms its lazy indexes.</summary>
        /// <param name="model">The project model.</param>
        /// <returns>The lookups over the model's records, endpoints, and code.</returns>
        public static ProofIndex Build(ProjectModel model)
        {
            _ = model.ById;
            _ = model.RecordsByType;
            _ = model.UseCasesByName;
            _ = model.AggregatesByFolder;
            _ = model.BackgroundRunIds;
            _ = model.UseCaseRunners;

            var aggregatePascalNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
            {
                if (Identifiers.TrySplit(aggregate.Id, out _, out _, out var leaf) && leaf is not null)
                {
                    aggregatePascalNames.Add(Naming.Pascal(leaf));
                }
            }

            var useCases = model.RecordsOfType(RecordTypes.UseCase);
            var aggregateByUseCaseId = new Dictionary<string, Record?>(StringComparer.Ordinal);

            foreach (var useCase in useCases)
            {
                aggregateByUseCaseId[useCase.Id] = UseCaseQueries.AggregateOf(model, useCase);
            }

            var endpointsByUseCaseId = new Dictionary<string, List<EndpointOperation>>(StringComparer.Ordinal);

            foreach (var endpoint in model.Code.Endpoints)
            {
                if (endpoint.Route.Length == 0)
                {
                    continue;
                }

                if (!endpointsByUseCaseId.TryGetValue(endpoint.UseCaseId, out var endpoints))
                {
                    endpoints = [];
                    endpointsByUseCaseId[endpoint.UseCaseId] = endpoints;
                }

                endpoints.Add(endpoint);
            }

            var screensByOfferedUseCaseId = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

            foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
            {
                if (screen.Field(RecordFields.Route) is null)
                {
                    continue;
                }

                foreach (var offered in screen.Ids(RecordFields.Offers))
                {
                    if (!screensByOfferedUseCaseId.TryGetValue(offered, out var screens))
                    {
                        screens = [];
                        screensByOfferedUseCaseId[offered] = screens;
                    }

                    screens.Add(screen);
                }
            }

            var jobsByRunsUseCaseId = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

            foreach (var job in model.RecordsOfType(RecordTypes.Job))
            {
                foreach (var target in job.EdgeIds(RecordFields.Runs))
                {
                    if (!jobsByRunsUseCaseId.TryGetValue(target, out var jobs))
                    {
                        jobs = [];
                        jobsByRunsUseCaseId[target] = jobs;
                    }

                    jobs.Add(job);
                }
            }

            var triggerEventsByUseCaseId = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            foreach (var reaction in model.RecordsOfType(RecordTypes.Reaction))
            {
                var events = reaction.Ids(RecordFields.TriggeredBy)
                    .Where(id => model.ById.TryGetValue(id, out var target)
                        && target.Type is RecordTypes.DomainEvent or RecordTypes.IntegrationEvent)
                    .ToList();

                if (events.Count == 0)
                {
                    continue;
                }

                foreach (var target in reaction.EdgeIds(RecordFields.Runs))
                {
                    if (!triggerEventsByUseCaseId.TryGetValue(target, out var trigger))
                    {
                        trigger = new HashSet<string>(StringComparer.Ordinal);
                        triggerEventsByUseCaseId[target] = trigger;
                    }

                    trigger.UnionWith(events);
                }
            }

            var raisersByEvent = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

            foreach (var useCase in useCases)
            {
                foreach (var raised in useCase.Ids(RecordFields.Raises))
                {
                    if (!raisersByEvent.TryGetValue(raised, out var raisers))
                    {
                        raisers = [];
                        raisersByEvent[raised] = raisers;
                    }

                    raisers.Add(useCase);
                }
            }

            var producersByUseCaseId = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

            foreach (var useCase in useCases)
            {
                var producers = new List<Record>();
                var seen = new HashSet<Record>();

                void AddProducer(Record producer)
                {
                    if (producer.Id != useCase.Id && seen.Add(producer))
                    {
                        producers.Add(producer);
                    }
                }

                if (triggerEventsByUseCaseId.TryGetValue(useCase.Id, out var triggerEvents))
                {
                    foreach (var raised in triggerEvents)
                    {
                        if (raisersByEvent.TryGetValue(raised, out var raisers))
                        {
                            foreach (var producer in raisers)
                            {
                                AddProducer(producer);
                            }
                        }
                    }
                }

                foreach (var runner in model.UseCaseRunners[useCase.Id])
                {
                    AddProducer(runner);
                }

                producersByUseCaseId[useCase.Id] = producers;
            }

            var indirectByScenarioId = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (var scenario in model.RecordsOfType(RecordTypes.Scenario))
            {
                indirectByScenarioId[scenario.Id] = Identifiers.TrySplit(scenario.Id, out _, out var home, out _)
                    && home is not null
                    && model.UseCasesByName.TryGetValue(home, out var useCase)
                    && model.BackgroundRunIds.Contains(useCase.Id);
            }

            var refusalConstantToCode = new Dictionary<string, string>(StringComparer.Ordinal);

            void AddRefusalConstant(string? module, string code)
            {
                var dot = code.IndexOf('.', StringComparison.Ordinal);
                var key = dot >= 0 ? code[(dot + 1)..] : code;
                var constName = SyncNaming.ConstName(key);

                if (module is { Length: > 0 })
                {
                    var moduleClass = SyncNaming.ModulePascal(module) + "RefusalCodes";
                    refusalConstantToCode.TryAdd($"{moduleClass}.{constName}", code);
                }

                if (dot > 0)
                {
                    var prefixClass = SyncNaming.ModulePascal(code[..dot]) + "RefusalCodes";
                    refusalConstantToCode.TryAdd($"{prefixClass}.{constName}", code);
                }
            }

            foreach (var entry in model.RefusalSets)
            {
                if (entry.Code.Length > 0)
                {
                    AddRefusalConstant(entry.Module, entry.Code);
                }
            }

            foreach (var result in model.RecordsOfType(RecordTypes.Result))
            {
                if (RefusalCode.Of(result) is { Length: > 0 } code)
                {
                    AddRefusalConstant(result.Module, code);
                }
            }

            foreach (var rule in model.RecordsOfType(RecordTypes.Rule))
            {
                if (RefusalCode.Of(rule) is { Length: > 0 } code)
                {
                    AddRefusalConstant(rule.Module, code);
                }
            }

            var triggerHomesByName = new Dictionary<string, Record>(StringComparer.Ordinal);

            foreach (var type in new[] { RecordTypes.Reaction, RecordTypes.Job, RecordTypes.Process })
            {
                foreach (var record in model.RecordsOfType(type))
                {
                    if (Identifiers.TrySplit(record.Id, out _, out _, out var leaf) && leaf is not null)
                    {
                        triggerHomesByName.TryAdd(leaf, record);
                    }
                }
            }

            var aggregateMethodsByType = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            foreach (var aggMethod in model.Code.AggregateMethods)
            {
                if (aggMethod.Aggregate.Length == 0 || aggMethod.Method.Length == 0)
                {
                    continue;
                }

                if (!aggregateMethodsByType.TryGetValue(aggMethod.Aggregate, out var methods))
                {
                    methods = new HashSet<string>(StringComparer.Ordinal);
                    aggregateMethodsByType[aggMethod.Aggregate] = methods;
                }

                methods.Add(aggMethod.Method);
            }

            var implementersByRuleId = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            foreach (var element in model.Code.Elements)
            {
                if (element.Class.Length == 0)
                {
                    continue;
                }

                foreach (var mark in element.Marks)
                {
                    if (mark.Verb != MarkVerb.Implements || !mark.RecordId.StartsWith("rule/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!implementersByRuleId.TryGetValue(mark.RecordId, out var types))
                    {
                        types = new HashSet<string>(StringComparer.Ordinal);
                        implementersByRuleId[mark.RecordId] = types;
                    }

                    types.Add(element.Class);
                }
            }

            var domainImplementersByUseCaseId = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            void AddUseCaseDomainType(string useCaseId, string typeName)
            {
                if (!domainImplementersByUseCaseId.TryGetValue(useCaseId, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    domainImplementersByUseCaseId[useCaseId] = set;
                }

                set.Add(typeName);
            }

            foreach (var element in model.Code.Elements)
            {
                if (element.Class.Length == 0
                    || ArchitectureLayerResolver.FolderLayer(element.File) != ArchitectureLayer.Domain)
                {
                    continue;
                }

                foreach (var mark in element.Marks)
                {
                    if (mark.Verb != MarkVerb.Implements)
                    {
                        continue;
                    }

                    if (mark.RecordId.StartsWith("use-case/", StringComparison.Ordinal))
                    {
                        AddUseCaseDomainType(mark.RecordId, element.Class);
                    }
                    else if (mark.RecordId.StartsWith("rule/", StringComparison.Ordinal)
                        && model.ById.TryGetValue(mark.RecordId, out var ruleRecord))
                    {
                        foreach (var governed in ruleRecord.Ids(RecordFields.Governs))
                        {
                            if (governed.StartsWith("use-case/", StringComparison.Ordinal))
                            {
                                AddUseCaseDomainType(governed, element.Class);
                            }
                        }
                    }
                }
            }

            return new ProofIndex
            {
                UseCasesByHome = model.UseCasesByName,
                AggregatePascalNames = aggregatePascalNames,
                AggregateByUseCaseId = aggregateByUseCaseId,
                BackgroundUseCaseIds = model.BackgroundRunIds,
                IndirectByScenarioId = indirectByScenarioId,
                EndpointsByUseCaseId = endpointsByUseCaseId,
                ScreensByOfferedUseCaseId = screensByOfferedUseCaseId,
                JobsByRunsUseCaseId = jobsByRunsUseCaseId,
                TriggerEventsByUseCaseId = triggerEventsByUseCaseId,
                ProducersByUseCaseId = producersByUseCaseId,
                RefusalConstantToCode = refusalConstantToCode,
                TriggerHomesByName = triggerHomesByName,
                AggregateMethodsByType = aggregateMethodsByType,
                ImplementersByRuleId = implementersByRuleId,
                DomainImplementersByUseCaseId = domainImplementersByUseCaseId,
            };
        }

        /// <summary>The use case a home name names, or null when none holds it.</summary>
        /// <param name="home">The home name a scenario or result identifier carries.</param>
        /// <returns>The use case the home names, or null when none holds it.</returns>
        public Record? UseCaseOf(string home) =>
            UseCasesByHome.TryGetValue(home, out var useCase) ? useCase : null;

        /// <summary>The aggregate whose folder holds the use case's page, or null when none holds it.</summary>
        /// <param name="useCase">The use case record.</param>
        /// <returns>The holding aggregate, or null when none holds it.</returns>
        public Record? AggregateOf(Record useCase) =>
            AggregateByUseCaseId.TryGetValue(useCase.Id, out var aggregate) ? aggregate : null;

        /// <summary>Whether the use case runs in the background: a reaction or job runs it.</summary>
        /// <param name="useCase">The use case record.</param>
        /// <returns>True when a reaction or job runs the use case.</returns>
        public bool BackgroundOnly(Record useCase) => BackgroundUseCaseIds.Contains(useCase.Id);
    }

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
        BrowserConfirm(model, ProofIndex.Build(model), test, claim);

    /// <summary>
    ///     Confirms a browser test's claim against the pre-indexed lookups; see
    ///     <see cref="BrowserConfirm(ProjectModel, CodeBrowserTest, string)" /> for the rules.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The browser test.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the browser test confirms the claim.</returns>
    private static bool BrowserConfirm(ProjectModel model, ProofIndex index, CodeBrowserTest test, string claim)
    {
        if (RuleCatalog.Find(claim) is not null)
        {
            return true;
        }

        if (claim.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return Provisions.IsProvisionId(claim);
        }

        claim = BaseClaimOf(claim);

        if (!model.ById.TryGetValue(claim, out var claimed))
        {
            return false;
        }

        if (claimed.Type is RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
        {
            return (test.Texts.Count > 0 || test.Codes.Count > 0) && CitesTargetBrowser(test, claimed);
        }

        if (claimed.Type == RecordTypes.Rule)
        {
            var governed = claimed.Ids(RecordFields.Governs);

            return test.Proves.Any(other =>
            {
                var otherBase = BaseClaimOf(other);

                return otherBase != claim
                    && model.ById.TryGetValue(otherBase, out var scenario)
                    && scenario.Type == RecordTypes.Scenario
                    && Identifiers.TrySplit(otherBase, out _, out var home, out _)
                    && home is not null
                    && index.UseCaseOf(home) is { } useCase
                    && governed.Contains(useCase.Id, StringComparer.Ordinal)
                    && BrowserConfirm(model, index, test, otherBase);
            });
        }

        if (claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        if (!Identifiers.TrySplit(claim, out _, out var scenarioHome, out _) || scenarioHome is null
            || index.UseCaseOf(scenarioHome) is not { } scenarioUseCase)
        {
            return false;
        }

        var reached = index.ScreensByOfferedUseCaseId.TryGetValue(scenarioUseCase.Id, out var screens)
            && screens.Any(screen => test.Gotos.Any(target =>
                Readers.FrontendFactsRules.AddressMatches(screen.Field(RecordFields.Route)!, target)));

        if (!reached)
        {
            return false;
        }

        var resultId = claimed.Ids(RecordFields.Result) is { Count: > 0 } claimedIds ? claimedIds[0] : null;
        var result = resultId is not null && model.ById.TryGetValue(resultId, out var found) ? found : null;
        var isRefusal = result?.Field(RecordFields.Outcome) == "refusal";
        var expectedRefusal = isRefusal ? RefusalCode.Of(result!) : null;

        if (RequiresBrowserNetworkVerification(model)
            && !HasBrowserNetworkVerification(test, isRefusal, expectedRefusal))
        {
            return false;
        }

        if (isRefusal)
        {
            return expectedRefusal is { } code && test.Codes.Contains(code, StringComparer.Ordinal);
        }

        var sentences = new HashSet<string>(StringComparer.Ordinal);

        if (claimed.Field(RecordFields.Then) is { Length: > 0 } then && then.Trim() is { Length: > 0 } trimmedThen)
        {
            sentences.Add(trimmedThen);
        }

        if (result?.Field(RecordFields.Meaning) is { Length: > 0 } meaning && meaning.Trim() is { Length: > 0 } trimmedMeaning)
        {
            sentences.Add(trimmedMeaning);
        }

        return sentences.Count > 0 && test.Texts.Any(text => sentences.Contains(text.Trim()));
    }

    /// <summary>
    ///     Whether the project declares a browser scenario harness target or has generated
    ///     <c>scenarios.gen.ts</c> fixtures, requiring browser proofs to verify HTTP traffic.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <returns>True when network-aware browser confirmation applies.</returns>
    private static bool RequiresBrowserNetworkVerification(ProjectModel model)
    {
        if (model.Config.Sync.Any(target => string.Equals(target.Kind, "browser-scenario-harness", StringComparison.Ordinal)))
        {
            return true;
        }

        if (string.IsNullOrEmpty(model.Config.Root))
        {
            return false;
        }

        if (File.Exists(Path.Combine(model.Config.Root, "tests", "generated", "scenarios.generated.ts")))
        {
            return true;
        }

        return model.Config.Frontends.Any(frontend =>
            frontend.Path.Length > 0
            && File.Exists(Path.Combine(model.Config.Root, frontend.Path.Replace('/', Path.DirectorySeparatorChar), "tests", "generated", "scenarios.generated.ts")));
    }

    /// <summary>
    ///     Whether a browser test verifies real HTTP traffic using the generated
    ///     <c>scenarios.gen.ts</c> harness (<c>assertScenarioTraffic</c>, <c>liteSpecTraffic</c>,
    ///     <c>assertVerified</c>, <c>LiteSpecTrafficRecorder</c>, <c>createLiteSpecScenarioFixture</c>)
    ///     or explicit <c>x-litespec-use-case</c> and <c>x-litespec-refusals</c> checks.
    /// </summary>
    /// <param name="test">The browser test.</param>
    /// <param name="isRefusal">Whether the claimed scenario expects a refusal outcome.</param>
    /// <param name="expectedRefusal">The expected refusal code when <paramref name="isRefusal"/> is true.</param>
    /// <returns>True when the test carries network traffic verification.</returns>
    private static bool HasBrowserNetworkVerification(CodeBrowserTest test, bool isRefusal, string? expectedRefusal)
    {
        var hasHarnessToken = test.Texts.Any(text =>
            text.Contains("assertScenarioTraffic", StringComparison.Ordinal)
            || text.Contains("assertVerified", StringComparison.Ordinal)
            || text.Contains("liteSpecTraffic", StringComparison.Ordinal)
            || text.Contains("LiteSpecTrafficRecorder", StringComparison.Ordinal)
            || text.Contains("scenarios.gen", StringComparison.Ordinal));

        if (hasHarnessToken)
        {
            return true;
        }

        var hasUseCaseHeader = test.Texts.Any(text =>
            text.Contains(LiteSpecOpenApiExtensions.UseCase, StringComparison.Ordinal));
        var hasRefusalHeaderOrCheck = test.Texts.Any(text =>
            text.Contains(LiteSpecOpenApiExtensions.Refusals, StringComparison.Ordinal)
            || text.Contains("liteSpecRefusalsExtension", StringComparison.Ordinal));

        if (hasUseCaseHeader && (!isRefusal || hasRefusalHeaderOrCheck))
        {
            return true;
        }

        if (test.File.Length == 0 || !File.Exists(test.File))
        {
            return false;
        }

        string source;

        try
        {
            source = File.ReadAllText(test.File);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var slice = TestSliceOf(source, test.Line);

        if (source.Contains("scenarios.gen", StringComparison.Ordinal)
            && (slice.Contains("liteSpecTraffic", StringComparison.Ordinal)
                || slice.Contains("assertScenarioTraffic", StringComparison.Ordinal)
                || slice.Contains("assertVerified", StringComparison.Ordinal)
                || slice.Contains("LiteSpecTrafficRecorder", StringComparison.Ordinal)
                || slice.Contains("createLiteSpecScenarioFixture", StringComparison.Ordinal)
                || slice.Contains("ScenarioTest(", StringComparison.Ordinal)
                || slice.Contains("ScenarioTest.", StringComparison.Ordinal)))
        {
            return true;
        }

        var sliceHasUseCaseHeader = slice.Contains(LiteSpecOpenApiExtensions.UseCase, StringComparison.Ordinal)
            || slice.Contains("liteSpecUseCaseHeader", StringComparison.Ordinal);

        if (!sliceHasUseCaseHeader)
        {
            return false;
        }

        if (!isRefusal)
        {
            return true;
        }

        return slice.Contains(LiteSpecOpenApiExtensions.Refusals, StringComparison.Ordinal)
            || slice.Contains("liteSpecRefusalsExtension", StringComparison.Ordinal);
    }

    /// <summary>Extracts the text of the browser test starting at <paramref name="line"/> through the end of its call block or file.</summary>
    /// <param name="source">The full TypeScript test file source.</param>
    /// <param name="line">The 1-based line number of the test declaration.</param>
    /// <returns>The test slice, or the full source when <paramref name="line"/> is out of range.</returns>
    private static string TestSliceOf(string source, int line)
    {
        if (line <= 1)
        {
            return source;
        }

        var lines = source.Split('\n');

        if (line > lines.Length)
        {
            return source;
        }

        var start = line - 1;
        var end = lines.Length;

        for (var index = start + 1; index < lines.Length; index++)
        {
            var trimmed = lines[index].TrimStart();

            if (trimmed.StartsWith("test(", StringComparison.Ordinal)
                || trimmed.StartsWith("test.", StringComparison.Ordinal)
                || Regex.IsMatch(trimmed, @"^[A-Za-z_][A-Za-z0-9_]*ScenarioTest\("))
            {
                end = index;
                break;
            }
        }

        return string.Join('\n', lines[start..end]);
    }

    /// <summary>
    ///     Confirms a Vitest test's claim: the test holds at least one expect call, and the
    ///     claim confirms through its target: a screen with a route, a scenario whose use
    ///     case a screen offers or an endpoint serves, a rule through a scenario the same
    ///     test proves, or a requirement, decision, external system, or integration event
    ///     the test title or file cites.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The Vitest test fact.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the Vitest test confirms the claim.</returns>
    public static bool VitestConfirm(ProjectModel model, VitestTestFact test, string claim) =>
        VitestConfirm(model, ProofIndex.Build(model), test, claim);

    /// <summary>Confirms a Vitest test's claim against the pre-indexed lookups; see <see cref="VitestConfirm(ProjectModel, VitestTestFact, string)" /> for the rules.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The Vitest test fact.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the Vitest test confirms the claim.</returns>
    private static bool VitestConfirm(ProjectModel model, ProofIndex index, VitestTestFact test, string claim)
    {
        if (RuleCatalog.Find(claim) is not null)
        {
            return true;
        }

        if (claim.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return Provisions.IsProvisionId(claim);
        }

        claim = BaseClaimOf(claim);

        if (test.Expectations == 0 || !model.ById.TryGetValue(claim, out var claimed))
        {
            return false;
        }

        if (claimed.Type is RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
        {
            return CitesTargetVitest(test, claimed);
        }

        if (claimed.Type == RecordTypes.Screen)
        {
            return model.Screens.Any(screen => screen.ScreenId == claim)
                || model.Code.Elements
                    .Where(element => element.Kind == CodeKind.FrontendRoute)
                    .Any(element => element.Marks.Any(mark => mark.RecordId == claim));
        }

        if (claimed.Type == RecordTypes.Rule)
        {
            var governed = claimed.Ids(RecordFields.Governs);

            return test.Proves.Any(other =>
            {
                var otherBase = BaseClaimOf(other);

                return otherBase != claim
                    && model.ById.TryGetValue(otherBase, out var scenario)
                    && scenario.Type == RecordTypes.Scenario
                    && Identifiers.TrySplit(otherBase, out _, out var home, out _)
                    && home is not null
                    && index.UseCaseOf(home) is { } useCase
                    && governed.Contains(useCase.Id, StringComparer.Ordinal)
                    && VitestConfirm(model, index, test, otherBase);
            });
        }

        if (claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        if (!Identifiers.TrySplit(claim, out _, out var scenarioHome, out _) || scenarioHome is null
            || index.UseCaseOf(scenarioHome) is not { } scenarioUseCase)
        {
            return false;
        }

        return (index.ScreensByOfferedUseCaseId.TryGetValue(scenarioUseCase.Id, out var screens) && screens.Count > 0)
            || (index.EndpointsByUseCaseId.TryGetValue(scenarioUseCase.Id, out var endpoints) && endpoints.Count > 0)
            || (index.JobsByRunsUseCaseId.TryGetValue(scenarioUseCase.Id, out var jobs) && jobs.Count > 0);
    }

    /// <summary>
    ///     Whether a lifecycle transition scenario proves through a transitions test of an
    ///     aggregate that declares transitions: a TransitionsTests class, or a test file in a
    ///     Transitions home, for a use case whose aggregate declares transitions.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The use case the scenario belongs to.</param>
    /// <returns>True when the test proves a lifecycle transition scenario.</returns>
    private static bool IsTransitionScenario(ProofIndex index, CodeScenarioTest test, Record useCase)
    {
        if (index.AggregateOf(useCase) is not { } aggregate || aggregate.Transitions().Count == 0)
        {
            return false;
        }

        return test.Class.EndsWith("TransitionsTests", StringComparison.Ordinal)
            || test.File.Replace('\\', '/').Split('/').Any(segment =>
                segment.Equals("Transitions", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith("TransitionsTests.cs", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Whether a backend test cites the record it claims beyond its proves mark: a word of
    ///     the claimed record's leaf name appears in the test name, class, file, identifiers,
    ///     created or dispatched types, resolved services, static calls, routes, codes, or steps.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="claimed">The claimed record.</param>
    /// <returns>True when the test cites the claimed record; otherwise false.</returns>
    private static bool CitesTarget(CodeScenarioTest test, Record claimed) =>
        CitedBy(
            claimed,
            [
                test.Name,
                test.Class,
                Path.GetFileName(test.File),
                string.Join(" ", test.Identifiers),
                string.Join(" ", test.CreatedTypes),
                string.Join(" ", test.ResolvedServices),
                string.Join(" ", test.StaticCalls),
                string.Join(" ", test.DispatchedTypes),
                string.Join(" ", test.Routes),
                string.Join(" ", test.Codes),
                string.Join(" ", test.Steps.Select(step =>
                    $"{step.Receiver} {step.ReceiverType} {step.Method} {string.Join(" ", step.Arguments)}")),
            ]);

    /// <summary>Whether a browser test cites the record it claims beyond its proves mark.</summary>
    /// <param name="test">The browser test.</param>
    /// <param name="claimed">The claimed record.</param>
    /// <returns>True when the browser test cites the claimed record; otherwise false.</returns>
    private static bool CitesTargetBrowser(CodeBrowserTest test, Record claimed) =>
        CitedBy(
            claimed,
            [
                test.Title,
                Path.GetFileName(test.File),
                string.Join(" ", test.Texts),
                string.Join(" ", test.Codes),
                string.Join(" ", test.Gotos),
            ]);

    /// <summary>Whether a Vitest test cites the record it claims beyond its proves mark.</summary>
    /// <param name="test">The Vitest test fact.</param>
    /// <param name="claimed">The claimed record.</param>
    /// <returns>True when the Vitest test cites the claimed record; otherwise false.</returns>
    private static bool CitesTargetVitest(VitestTestFact test, Record claimed) =>
        CitedBy(claimed, [test.Title, Path.GetFileName(test.File)]);

    /// <summary>
    ///     Whether any word of the claimed record's leaf name, at least three letters long,
    ///     appears in the citation corpus, ignoring case.
    /// </summary>
    /// <param name="claimed">The claimed record.</param>
    /// <param name="corpus">The texts the claiming test carries.</param>
    /// <returns>True when a leaf word of the claimed record appears in the corpus; otherwise false.</returns>
    private static bool CitedBy(Record claimed, IReadOnlyList<string> corpus)
    {
        var leaf = Identifiers.TrySplit(claimed.Id, out _, out var home, out var name)
            ? name ?? home ?? claimed.Id
            : claimed.Id;
        var haystack = string.Join(" ", corpus).ToLowerInvariant();

        return leaf
            .Split('-', '_', '.')
            .Select(word => word.ToLowerInvariant())
            .Where(word => word.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .Any(word => haystack.Contains(word, StringComparison.Ordinal));
    }

    /// <summary>Whether the claim is indirect: a scenario of a background-only use case.</summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the claim is indirect.</returns>
    private static bool Indirect(ProofIndex index, string claim) =>
        index.IndirectByScenarioId.TryGetValue(BaseClaimOf(claim), out var indirect) && indirect;

    /// <summary>
    ///     Confirms a proves claim. A steps test proves through the public boundary: a
    ///     when step of the use case's steps class or generated-client operation plus a
    ///     then step, asserting the refusal code for a refusal. A refusal also confirms
    ///     from the HTTP status the project's refusal table maps to its code, or from a
    ///     client code the project's refusal map translates to it. An integration test
    ///     proves by sending the message it claims or requesting the use case's own
    ///     endpoint, plus a non-trivial assertion. No test constructs a handler or a repository
    ///     directly, at any boundary. A Domain unit test instead proves a pure domain rule
    ///     or refusal through the aggregate act itself, asserting the expected state,
    ///     refusal code, or domain event. A background scenario proves one hop out when
    ///     the test sets its trigger off through a mediator or host boundary and asserts
    ///     the observable effect, with no steps in between. A rule claim confirms through a scenario the same test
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
        Confirm(model, ProofIndex.Build(model), test, claim);

    /// <summary>
    ///     Confirms a proves claim against the pre-indexed lookups; see
    ///     <see cref="Confirm(ProjectModel, CodeScenarioTest, string)" /> for the rules.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the test confirms the claim.</returns>
    private static bool Confirm(ProjectModel model, ProofIndex index, CodeScenarioTest test, string claim)
    {
        if (RuleCatalog.Find(claim) is not null)
        {
            return true;
        }

        if (claim.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return Provisions.IsProvisionId(claim);
        }

        if (!model.ById.TryGetValue(claim, out var claimed))
        {
            return false;
        }

        if (claimed.Type == RecordTypes.Rule)
        {
            return ConfirmRule(model, index, test, claimed);
        }

        if (claimed.Type is RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
        {
            return (test.HasNonTrivialAssertion || test.Steps.Any(step => step.Phase == "then"))
                && CitesTarget(test, claimed);
        }

        if (claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        if (!Identifiers.TrySplit(claim, out _, out var home, out _)
            || home is null)
        {
            return false;
        }

        // No test constructs a handler or a repository directly, at any boundary.
        if (ConstructsHandlerOrRepository(test))
        {
            return false;
        }

        var refusal = RefusalOf(model, claimed);

        if (index.UseCaseOf(home) is not { } useCase)
        {
            // A scenario declared under a reaction, job, or process confirms only when
            // the test really triggers it (a dispatch, a drain, or a job execution) and
            // asserts the expected outcome, under the dead-letter and duplicate gates.
            if (index.TriggerHomesByName.ContainsKey(home))
            {
                return TriggerHomeProof(model, index, test, claimed, home, refusal);
            }

            return false;
        }

        // Constructing the aggregate itself reaches inside every boundary except the
        // Domain unit boundary, where the aggregate act is the public boundary a pure
        // domain rule or refusal is proved through.
        if (ConstructsAggregate(test, index) && (test.Steps.Count > 0 || !IsDomainBoundary(test)))
        {
            return false;
        }

        if (test.Steps.Count > 0)
        {
            if (index.BackgroundOnly(useCase))
            {
                // The trigger may arrive through an entry the model does not link to the reaction, such as a
                // processor webhook, so any when step sets it off; the assertion is what ties the proof to it.
                // A dead-letter or duplicate scenario still needs its drain or redelivery evidence.
                var setOff = Triggers(model, index, test, useCase) || test.Steps.Any(step => step.Phase == "when");
                var asserted = refusal is null ? AssertsEffect(model, test) : Asserts(model, index, test, refusal) || AssertsEffect(model, test);

                return setOff && asserted && BackgroundBranchAllows(test, claimed, setOff);
            }

            // The use case runs in a when step; or it runs in a given step and a later when step observes what it
            // changed; or a when step drives a use case whose fact or effect runs it. Each needs a then step.
            var driven = test.Steps.Any(step => step.Phase == "when" && Reaches(model, index, step, home, useCase))
                || InlineDrives(index, test, home, useCase);
            var observed = !driven && ObservedLater(model, index, test, home, useCase);
            var downstream = !driven && !observed && Triggers(model, index, test, useCase) && AssertsEffect(model, test);

            if (!driven && !observed && !downstream)
            {
                return false;
            }

            if (!test.Steps.Any(step => step.Phase == "then"))
            {
                return false;
            }

            if (refusal is not null)
            {
                return Asserts(model, index, test, refusal);
            }

            // A success scenario whose result declares fields needs an assertion past
            // the status: a non-status assertion, or a then step asserting an effect.
            return !ResultDeclaresFields(model, claimed, useCase)
                || test.HasNonStatusAssertion
                || AssertsEffect(model, test);
        }

        // A Domain unit test proves a pure domain rule or refusal through the aggregate
        // act itself, with no steps, message, or endpoint in between.
        if (IsDomainBoundary(test) && DomainProof(model, index, test, claimed, useCase, refusal))
        {
            return true;
        }

        // A background scenario proves one hop out: the test sets the trigger off through
        // a mediator or host boundary and asserts the observable effect.
        if (index.BackgroundOnly(useCase) && BackgroundProof(index, test, claimed, useCase))
        {
            return true;
        }

        var pascal = Naming.Pascal(home);

        // An integration test sends the message it proves through, or requests the use
        // case's own endpoint. A message merely constructed or pinned with typeof, and
        // a route merely named by an unused constant, prove nothing.
        var sendsMessage = Dispatched(test, pascal + "Command") || Dispatched(test, pascal + "Query");
        var requestsEndpoint = index.EndpointsByUseCaseId.TryGetValue(useCase.Id, out var ownEndpoints)
            && ownEndpoints.Any(endpoint => test.RequestedRoutes.Any(route => RouteMatches(endpoint.Route, route)));

        if (!sendsMessage && !requestsEndpoint)
        {
            return false;
        }

        if (!test.HasNonTrivialAssertion)
        {
            return false;
        }

        if (refusal is null)
        {
            // A status-only assertion proves no success whose result declares fields.
            return !ResultDeclaresFields(model, claimed, useCase) || test.HasNonStatusAssertion;
        }

        return Asserts(model, index, test, refusal);
    }

    /// <summary>Whether the test builds the message type, plainly or namespace-qualified.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="want">The message type name the test must build.</param>
    /// <returns>True when the test builds the message type.</returns>
    private static bool Builds(CodeScenarioTest test, string want) =>
        test.CreatedTypes.Any(type =>
            type == want || type.EndsWith("." + want, StringComparison.Ordinal));

    /// <summary>Whether the test actually sends the message type, plainly or namespace-qualified.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="want">The message type name the test must send.</param>
    /// <returns>True when the test dispatches the message type.</returns>
    private static bool Dispatched(CodeScenarioTest test, string want) =>
        test.DispatchedTypes.Any(type =>
            type == want || type.EndsWith("." + want, StringComparison.Ordinal));

    /// <summary>
    ///     Whether the test reaches past the public boundary: it constructs a handler,
    ///     an aggregate, or a repository directly instead of driving the use case through
    ///     its steps, its message, or its endpoint.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <returns>True when the test constructs a handler, an aggregate, or a repository directly.</returns>
    private static bool ConstructsInside(CodeScenarioTest test, ProofIndex index) =>
        ConstructsHandlerOrRepository(test) || ConstructsAggregate(test, index);

    /// <summary>
    ///     Whether the test constructs a handler or a repository directly. No boundary
    ///     allows it: a handler or repository is never the public boundary a test drives,
    ///     not even in a Domain unit test.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when the test constructs a handler or a repository directly.</returns>
    private static bool ConstructsHandlerOrRepository(CodeScenarioTest test) =>
        test.CreatedTypes.Any(type =>
            type.EndsWith("Handler", StringComparison.Ordinal)
            || type.EndsWith("Repository", StringComparison.Ordinal));

    /// <summary>
    ///     Whether the test constructs an aggregate root directly, by its plain type
    ///     name. A namespace-qualified or nested type that merely ends with the
    ///     aggregate's name does not count.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <returns>True when the test constructs an aggregate root directly.</returns>
    private static bool ConstructsAggregate(CodeScenarioTest test, ProofIndex index)
    {
        if (test.CreatedTypes.Count == 0)
        {
            return false;
        }

        return test.CreatedTypes.Any(type => index.AggregatePascalNames.Contains(type));
    }

    /// <summary>
    ///     Whether the test sits at the Domain verification boundary: a <c>[Property]</c> or
    ///     <c>[Simulation]</c> test, or a test whose folder, project, or namespace carries a
    ///     Domain segment. At this boundary the aggregate act is the public boundary; everywhere
    ///     else the message, the endpoint, or the steps are.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when the test sits at the Domain boundary.</returns>
    private static bool IsDomainBoundary(CodeScenarioTest test)
    {
        if (test.VerificationKind is "Property" or "Simulation")
        {
            return true;
        }

        static bool HasDomainSegment(string value) =>
            value.Split('/', '\\', '.').Any(part => string.Equals(part, "Domain", StringComparison.OrdinalIgnoreCase));

        return HasDomainSegment(test.File) || HasDomainSegment(test.Name);
    }

    /// <summary>Whether a test sits under a formal Z3 Theorems boundary or carries <c>[Theorem]</c>.</summary>
    /// <param name="test">The test to classify.</param>
    /// <returns>True when the test is a theorem or sits in a Theorems folder or namespace.</returns>
    private static bool IsTheoremBoundary(CodeScenarioTest test)
    {
        if (string.Equals(test.VerificationKind, "Theorem", StringComparison.Ordinal))
        {
            return true;
        }

        static bool HasTheoremSegment(string value) =>
            value.Split('/', '\\', '.').Any(part => string.Equals(part, "Theorems", StringComparison.OrdinalIgnoreCase));

        return HasTheoremSegment(test.File) || HasTheoremSegment(test.Name);
    }

    /// <summary>
    ///     Whether a Domain unit test confirms the scenario through the aggregate act:
    ///     no steps, a call onto the scenario use case's aggregate or construction of it,
    ///     a non-trivial assertion, and the refusal code asserted when the scenario ends
    ///     in a refusal. A scenario carrying an examples table under a declared
    ///     calculation-examples sync confirms only through the synced examples data.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="scenario">The scenario record the test claims.</param>
    /// <param name="useCase">The use case the scenario belongs to.</param>
    /// <param name="refusal">The refusal result the scenario ends in, or null for a success.</param>
    /// <returns>True when the Domain unit test confirms the scenario.</returns>
    private static bool DomainProof(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record scenario, Record useCase, Record? refusal)
    {
        if (test.Steps.Count > 0 || !test.HasNonTrivialAssertion)
        {
            return false;
        }

        var carriesExamples = scenario.Raw.ValueKind == JsonValueKind.Object
            && scenario.Raw.TryGetProperty(RecordFields.Examples, out var examples)
            && examples.ValueKind == JsonValueKind.Array
            && examples.GetArrayLength() > 0;

        // A calculation scenario confirms through a [Property]/[Theorem] proof or
        // through synced calculation-examples data.
        if (carriesExamples)
        {
            return (test.UsesSyncedExamples || test.VerificationKind is "Property" or "Theorem")
                && (refusal is null || Asserts(model, index, test, refusal));
        }

        var invokesTarget = InvokesAggregate(index, test, index.AggregateOf(useCase))
            || (index.DomainImplementersByUseCaseId.TryGetValue(useCase.Id, out var domainTypes)
                && domainTypes.Any(type =>
                    test.Identifiers.Contains(type)
                    || test.CreatedTypes.Contains(type, StringComparer.Ordinal)
                    || test.StaticCalls.Any(call => call.StartsWith(type + ".", StringComparison.Ordinal))));

        if (!invokesTarget)
        {
            return false;
        }

        // A lifecycle transition scenario confirms through a [Property]/[Simulation]
        // proof or through synced aggregate-transitions data.
        if (IsTransitionScenario(index, test, useCase))
        {
            return (test.UsesSyncedTransitions || test.VerificationKind is "Property" or "Simulation")
                && (refusal is null || Asserts(model, index, test, refusal));
        }

        return refusal is null || Asserts(model, index, test, refusal);
    }

    /// <summary>
    ///     Whether the test invokes the aggregate act: a static call on the aggregate
    ///     type, or construction of the aggregate itself. With no aggregate named, any
    ///     aggregate of the model counts.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="aggregate">The aggregate whose act the test must invoke, or null for any aggregate.</param>
    /// <returns>True when the test calls onto or constructs the aggregate.</returns>
    private static bool InvokesAggregate(ProofIndex index, CodeScenarioTest test, Record? aggregate)
    {
        IEnumerable<string> candidates;

        if (aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var leaf)
            && leaf is not null)
        {
            candidates = [Naming.Pascal(leaf)];
        }
        else
        {
            candidates = index.AggregatePascalNames;
        }

        return candidates.Any(pascal =>
            test.StaticCalls.Any(call =>
                call.StartsWith(pascal + ".", StringComparison.Ordinal)
                || call.StartsWith(pascal + "Factory.", StringComparison.Ordinal)
                || call.StartsWith(pascal + "Builder.", StringComparison.Ordinal))
            || test.CreatedTypes.Contains(pascal, StringComparer.Ordinal)
            || (index.AggregateMethodsByType.TryGetValue(pascal, out var methods)
                && methods.Any(method => test.Identifiers.Contains(method))));
    }

    /// <summary>
    ///     Whether a background scenario confirms one hop out, with no steps: the test
    ///     sets the trigger off, asserts the observable effect with a non-trivial
    ///     assertion, and meets the dead-letter and duplicate gates its scenario names.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="scenario">The scenario record the test claims.</param>
    /// <param name="useCase">The background use case the scenario belongs to.</param>
    /// <returns>True when the test sets the background use case off and asserts its effect.</returns>
    private static bool BackgroundProof(ProofIndex index, CodeScenarioTest test, Record scenario, Record useCase) =>
        test.HasNonTrivialAssertion
        && BackgroundBranchAllows(test, scenario, SetsOffBackground(index, test, useCase));

    /// <summary>
    ///     Whether a scenario declared under a reaction, job, or process confirms: a
    ///     non-trivial assertion, a real trigger execution (a dispatch, an outbox drain,
    ///     or a job execution), the dead-letter and duplicate gates its name or then
    ///     text sets, and the refusal code asserted when it ends in a refusal.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="scenario">The scenario record the test claims.</param>
    /// <param name="home">The trigger home name the scenario sits under.</param>
    /// <param name="refusal">The refusal result the scenario ends in, or null for a success.</param>
    /// <returns>True when the trigger-home scenario confirms.</returns>
    private static bool TriggerHomeProof(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record scenario, string home, Record? refusal)
    {
        if (!test.HasNonTrivialAssertion)
        {
            return false;
        }

        var pascal = Naming.Pascal(home);
        var executed = test.UsesOutboxDrain
            || test.UsesEnvelopeRedelivery
            || test.UsesRecurringJobDriver
            || test.DispatchedTypes.Count > 0
            || test.RequestedRoutes.Count > 0
            || JobExecution(test)
            || (MentionsType(test, pascal) && ResolvesBoundary(test))
            || (MentionsType(test, pascal + "Job") && ResolvesBoundary(test));

        return BackgroundBranchAllows(test, scenario, executed)
            && (refusal is null || Asserts(model, index, test, refusal));
    }

    /// <summary>
    ///     Whether the test meets the evidence gate its scenario's name and then text
    ///     set: a dead-letter scenario needs a drain asserting the dead letter, a
    ///     duplicate-delivery scenario needs a redelivery or a drain replay, and any
    ///     other background scenario needs a real trigger, dispatch, drain, or job
    ///     execution (a pre-drain invariant needs the execution but no drain).
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="scenario">The scenario record the test claims.</param>
    /// <param name="execution">Whether the test triggers the background work at all.</param>
    /// <returns>True when the test meets the gate its scenario names.</returns>
    private static bool BackgroundBranchAllows(CodeScenarioTest test, Record scenario, bool execution)
    {
        var executed = execution || test.UsesOutboxDrain || JobExecution(test);
        var text = ScenarioText(scenario);

        if (ContainsAny(text, "dead-letter", "dead_letter", "deadletter"))
        {
            return executed && test.UsesOutboxDrain && test.AssertsDeadLetter;
        }

        if (ContainsAny(text, "duplicate", "redeliver", "twice"))
        {
            return executed && (test.UsesEnvelopeRedelivery || test.UsesOutboxDrain);
        }

        return executed;
    }

    /// <summary>Whether the test runs a job: it calls a job execution method by name.</summary>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when the test executes a job.</returns>
    private static bool JobExecution(CodeScenarioTest test)
    {
        static bool IsJobMethod(string method) =>
            method is "RunJob" or "CreateBatch" or "ExecuteAsync" or "RunAsync";

        return test.Identifiers.Any(IsJobMethod)
            || test.StaticCalls.Any(call => IsJobMethod(call[(call.LastIndexOf('.') + 1)..]));
    }

    /// <summary>The lowered name, title, and then text of a scenario, for the token gates.</summary>
    /// <param name="scenario">The scenario record.</param>
    /// <returns>The lowered scenario text the token gates search.</returns>
    private static string ScenarioText(Record scenario) =>
        $"{scenario.Id}|{scenario.Title}|{scenario.Field(RecordFields.Then) ?? ""}".ToLowerInvariant();

    /// <summary>Whether the lowered text contains any token.</summary>
    /// <param name="text">The lowered text to search.</param>
    /// <param name="tokens">The tokens to look for.</param>
    /// <returns>True when any token appears in the text.</returns>
    private static bool ContainsAny(string text, params string[] tokens) =>
        tokens.Any(token => text.Contains(token, StringComparison.Ordinal));

    /// <summary>
    ///     Whether the test sets a background use case off one hop upstream: it dispatches
    ///     a trigger event through a mediator or host boundary, sends a producer message
    ///     whose event or effect runs the use case, or executes the job that runs it
    ///     through its host.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The background use case the scenario belongs to.</param>
    /// <returns>True when the test sets the background use case off.</returns>
    private static bool SetsOffBackground(ProofIndex index, CodeScenarioTest test, Record useCase)
    {
        var triggerNames = TriggerEvents(index, useCase)
            .Select(id => Identifiers.TrySplit(id, out _, out _, out var leaf) && leaf is not null ? Naming.Pascal(leaf) : null)
            .OfType<string>()
            .ToList();

        // The test dispatches the trigger event itself: it constructs or calls onto the
        // event type, or it names the event while resolving a mediator or host boundary.
        if (triggerNames.Any(name =>
            test.CreatedTypes.Any(type => TypeNameMatches(type, name))
            || test.StaticCalls.Any(call => call.StartsWith(name + ".", StringComparison.Ordinal))
            || (MentionsType(test, name) && ResolvesBoundary(test))))
        {
            return true;
        }

        // The test sends a producer message one hop upstream, whose event or effect runs
        // the use case, as an integration test sends the message it proves through. A
        // producer message merely constructed counts only beside a resolved boundary.
        foreach (var producer in ProducersOf(index, useCase))
        {
            if (Identifiers.TrySplit(producer.Id, out _, out _, out var name)
                && name is not null)
            {
                var command = Naming.Pascal(name) + "Command";
                var query = Naming.Pascal(name) + "Query";

                if (Dispatched(test, command) || Dispatched(test, query)
                    || ((Builds(test, command) || Builds(test, query)) && ResolvesBoundary(test)))
                {
                    return true;
                }
            }
        }

        // The test executes the job that runs the use case through its host: it resolves
        // the job host, calls onto the job type, or names the job beside a boundary.
        foreach (var job in index.JobsByRunsUseCaseId.GetValueOrDefault(useCase.Id) ?? [])
        {
            if (Identifiers.TrySplit(job.Id, out _, out _, out var name)
                && name is not null)
            {
                var pascal = Naming.Pascal(name);

                if (ResolvesJob(test, pascal)
                    || test.StaticCalls.Any(call => call.StartsWith(pascal + ".", StringComparison.Ordinal))
                    || ((MentionsType(test, pascal) || MentionsType(test, pascal + "Job")) && ResolvesBoundary(test)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The producer use cases that set a background use case off one hop upstream.</summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="useCase">The background use case the producers run.</param>
    /// <returns>The use cases that raise a trigger event of a running reaction or run the use case themselves.</returns>
    private static List<Record> ProducersOf(ProofIndex index, Record useCase) =>
        index.ProducersByUseCaseId.GetValueOrDefault(useCase.Id) ?? [];

    /// <summary>Whether the test names a type or calls onto it anywhere it was read.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="pascal">The PascalCase type name the test must name.</param>
    /// <returns>True when the test names the type or calls onto it.</returns>
    private static bool MentionsType(CodeScenarioTest test, string pascal) =>
        test.CreatedTypes.Any(type => TypeNameMatches(type, pascal))
        || test.Identifiers.Any(identifier => TypeNameMatches(identifier, pascal))
        || test.StaticCalls.Any(call => call.StartsWith(pascal + ".", StringComparison.Ordinal));

    /// <summary>
    ///     Whether a type name as read is the named type: the same name, namespace-free,
    ///     or the named event carrying its event suffix, such as a domain event type.
    /// </summary>
    /// <param name="type">The type name as read.</param>
    /// <param name="pascal">The PascalCase name the type must carry.</param>
    /// <returns>True when the type name carries the named type.</returns>
    private static bool TypeNameMatches(string type, string pascal)
    {
        var leaf = type[(type.LastIndexOf('.') + 1)..];

        return leaf == pascal
            || leaf == pascal + "DomainEvent"
            || leaf == pascal + "ModuleEvent"
            || leaf == pascal + "IntegrationEvent"
            || leaf == pascal + "Event";
    }

    /// <summary>Whether the test resolves a mediator, publisher, dispatcher, bus, or host service from the host.</summary>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when the test resolves a boundary service.</returns>
    private static bool ResolvesBoundary(CodeScenarioTest test) =>
        test.ResolvedServices.Any(IsBoundaryService);

    /// <summary>Whether a resolved service type is a mediator, publisher, dispatcher, bus, or host.</summary>
    /// <param name="service">The resolved service type name.</param>
    /// <returns>True when the service carries a trigger across the boundary.</returns>
    private static bool IsBoundaryService(string service)
    {
        var leaf = service[(service.LastIndexOf('.') + 1)..];

        return leaf.Contains("Mediator", StringComparison.OrdinalIgnoreCase)
            || leaf.Contains("Publisher", StringComparison.OrdinalIgnoreCase)
            || leaf.Contains("Dispatcher", StringComparison.OrdinalIgnoreCase)
            || leaf.Contains("Host", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith("Bus", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the test resolves the host service of the named job.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="pascal">The PascalCase name of the job.</param>
    /// <returns>True when a resolved service's stem names the job.</returns>
    private static bool ResolvesJob(CodeScenarioTest test, string pascal) =>
        test.ResolvedServices.Any(service => JobStem(service) == pascal);

    /// <summary>The job a host service type serves: without its interface prefix and host suffixes.</summary>
    /// <param name="service">The service type name.</param>
    /// <returns>The job name the service serves.</returns>
    private static string JobStem(string service)
    {
        var stem = service[(service.LastIndexOf('.') + 1)..];

        if (stem.StartsWith('I') && stem.Length > 1 && char.IsUpper(stem[1]))
        {
            stem = stem[1..];
        }

        foreach (var suffix in new[] { "JobHost", "Host", "Runner", "Job" })
        {
            if (stem.EndsWith(suffix, StringComparison.Ordinal) && stem.Length > suffix.Length)
            {
                return stem[..^suffix.Length];
            }
        }

        return stem;
    }

    /// <summary>
    ///     Whether a path a test requests is the endpoint's route: the same segments, where a route
    ///     parameter matches any segment and an interpolation hole matches only a parameter. A route mapped
    ///     inside a group may omit the group's prefix, so the path may carry leading segments the route lacks.
    /// </summary>
    /// <param name="template">The endpoint's route template.</param>
    /// <param name="path">The path the test requests.</param>
    /// <returns>True when the path is the endpoint's route.</returns>
    private static bool RouteMatches(string template, string path)
    {
        static string[] Segments(string value) => value.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        var route = Segments(template);
        var requested = Segments(path);

        if (route.Length == 0 || requested.Length < route.Length)
        {
            return false;
        }

        var offset = requested.Length - route.Length;

        for (var index = 0; index < route.Length; index++)
        {
            if (!SegmentMatches(route[index], requested[offset + index]))
            {
                return false;
            }
        }

        // A route of parameters alone says nothing about which endpoint was asked.
        return route.Any(segment => !(segment.StartsWith('{') && segment.EndsWith('}')));
    }

    /// <summary>
    ///     Whether a requested segment fills a template segment: a parameter matches any non-empty text, also
    ///     inside a segment, so <c>{gateId}:close</c> matches <c>{}:close</c> and <c>8f3a:close</c>.
    /// </summary>
    /// <param name="wanted">The template segment.</param>
    /// <param name="given">The requested segment.</param>
    /// <returns>True when the requested segment fills the template segment.</returns>
    private static bool SegmentMatches(string wanted, string given)
    {
        if (!wanted.Contains('{', StringComparison.Ordinal))
        {
            return string.Equals(wanted, given, StringComparison.OrdinalIgnoreCase);
        }

        var pattern = "^" + string.Concat(Regex.Split(wanted, @"(\{[^}]*\})")
            .Where(part => part.Length > 0)
            .Select(part => part.StartsWith('{') && part.EndsWith('}') ? ".+?" : Regex.Escape(part))) + "$";

        return given.Length > 0 && Regex.IsMatch(given, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>
    ///     Confirms a rule claim through the test's own scenarios: the test proves the
    ///     rule only when it also proves a scenario of a use case the rule governs. A
    ///     rule that declares a refusal code confirms only when the test asserts that
    ///     code; a happy-path scenario alone never confirms a refusal rule.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when the test confirms the rule claim.</returns>
    private static bool ConfirmRule(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record rule)
    {
        if (test.Steps.Count == 0
            && test.HasNonTrivialAssertion
            && IsTheoremBoundary(test))
        {
            return true;
        }

        if (RefusalCode.Of(rule) is { Length: > 0 } code && !RuleCodeAsserted(model, index, test, code))
        {
            return false;
        }

        var governed = rule.Ids(RecordFields.Governs);

        if (governed.Count == 0)
        {
            return false;
        }

        foreach (var claim in test.Claims)
        {
            if (!model.ById.TryGetValue(claim, out var claimed)
                || claimed.Type != RecordTypes.Scenario
                || !Identifiers.TrySplit(claim, out _, out var home, out _)
                || home is null
                || index.UseCaseOf(home) is not { } useCase
                || !Confirm(model, index, test, claim))
            {
                continue;
            }

            if (governed.Contains(useCase.Id, StringComparer.Ordinal))
            {
                return true;
            }

            if (index.AggregateOf(useCase) is { } holder
                && governed.Contains(holder.Id, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return ConfirmRuleFact(model, index, test, rule);
    }

    /// <summary>
    ///     Confirms a rule claim from an integration fact: the test carries no steps,
    ///     resolves a service from the host, calls the message type of a governed use
    ///     case or calls onto the governed aggregate, and asserts afterwards. An inline
    ///     Scenario.RunAsync test instead carries its dispatch or requested route in an
    ///     inline when step, with no steps class receiver to reach through.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when an integration fact confirms the rule claim.</returns>
    private static bool ConfirmRuleFact(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record rule)
    {
        if (!test.HasNonTrivialAssertion || ConstructsHandlerOrRepository(test))
        {
            return false;
        }

        // An inline Scenario.RunAsync test carries Given, When, and Then steps on the
        // harness receiver instead of a steps class, so no step reaches through a
        // steps class: the dispatch and route the inline when step performs are the
        // evidence, judged below. A steps test otherwise confirms through its
        // scenarios, never as a fact.
        var inlineSteps = test.Steps.Count > 0 && test.Steps.All(step => IsInlineLikeStep(step));

        if (test.Steps.Count > 0 && !inlineSteps)
        {
            return false;
        }

        // A Domain unit fact proves a pure domain rule through the governed aggregate's
        // act, with no host service resolved.
        if (test.Steps.Count == 0 && IsDomainBoundary(test) && ConfirmDomainRuleFact(model, index, test, rule))
        {
            return true;
        }

        if ((test.ResolvedServices.Count == 0
                && test.DispatchedTypes.Count == 0
                && !(inlineSteps && test.RequestedRoutes.Count > 0))
            || ConstructsInside(test, index))
        {
            return false;
        }

        foreach (var governed in rule.Ids(RecordFields.Governs))
        {
            if (!model.ById.TryGetValue(governed, out var target))
            {
                continue;
            }

            if (target.Type == RecordTypes.UseCase
                && Identifiers.TrySplit(governed, out _, out _, out var operation)
                && operation is not null
                && (Dispatched(test, Naming.Pascal(operation) + "Command")
                    || Dispatched(test, Naming.Pascal(operation) + "Query")
                    || (test.ResolvedServices.Count > 0
                        && (Builds(test, Naming.Pascal(operation) + "Command")
                            || Builds(test, Naming.Pascal(operation) + "Query")))
                    || (inlineSteps
                        && index.EndpointsByUseCaseId.TryGetValue(governed, out var governedEndpoints)
                        && governedEndpoints.Any(endpoint => test.RequestedRoutes.Any(route => RouteMatches(endpoint.Route, route))))))
            {
                return true;
            }

            if (target.Type == RecordTypes.Aggregate
                && Identifiers.TrySplit(governed, out _, out _, out var aggregate)
                && aggregate is not null
                && CallsAggregate(test, Naming.Pascal(aggregate)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Confirms a rule claim from a Domain unit fact: the test invokes the act of the
    ///     governed aggregate (or of the aggregate holding a governed use case, or of any
    ///     aggregate for a governed module) and asserts afterwards, claiming the rule's
    ///     refusal code when the rule names one. Handler and repository construction
    ///     already refused the test before this path.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when a Domain unit fact confirms the rule claim.</returns>
    private static bool ConfirmDomainRuleFact(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record rule)
    {
        if (RefusalCode.Of(rule) is { } code && !AssertsCode(model, index, test, code))
        {
            return false;
        }

        foreach (var governed in rule.Ids(RecordFields.Governs))
        {
            if (!model.ById.TryGetValue(governed, out var target))
            {
                continue;
            }

            if (target.Type == RecordTypes.Aggregate
                && (InvokesAggregate(index, test, target)
                    || (test.UsesStateMachine
                        && Identifiers.TrySplit(target.Id, out _, out _, out var aggLeaf)
                        && aggLeaf is not null
                        && MentionsType(test, Naming.Pascal(aggLeaf)))))
            {
                return true;
            }

            if (target.Type == RecordTypes.UseCase && InvokesAggregate(index, test, index.AggregateOf(target)))
            {
                return true;
            }

            if (target.Type == RecordTypes.Module && InvokesAggregate(index, test, null))
            {
                return true;
            }
        }

        if (index.ImplementersByRuleId.TryGetValue(rule.Id, out var implementers)
            && implementers.Any(type =>
                test.Identifiers.Contains(type)
                || test.CreatedTypes.Contains(type, StringComparer.Ordinal)
                || test.StaticCalls.Any(call => call.StartsWith(type + ".", StringComparison.Ordinal))))
        {
            return true;
        }

        if (string.Equals(rule.Field(RecordFields.Kind), "calculation", StringComparison.Ordinal)
            && (test.StaticCalls.Count > 0 || test.CreatedTypes.Count > 0))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Whether the test calls onto the aggregate: a static call on its type, or work
    ///     through a resolved store whose stem names it, such as a repository or ledger.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="pascal">The aggregate's PascalCase name.</param>
    /// <returns>True when the test calls onto the aggregate.</returns>
    private static bool CallsAggregate(CodeScenarioTest test, string pascal)
    {
        if (test.StaticCalls.Any(call => call.StartsWith(pascal + ".", StringComparison.Ordinal)))
        {
            return true;
        }

        return test.ResolvedServices.Any(service => ServiceStem(service) == pascal);
    }

    /// <summary>The aggregate a store type serves: without its interface prefix and store suffixes.</summary>
    /// <param name="service">The store type name.</param>
    /// <returns>The aggregate a store type serves.</returns>
    private static string ServiceStem(string service)
    {
        var stem = service;

        if (stem.StartsWith('I') && stem.Length > 1 && char.IsUpper(stem[1]))
        {
            stem = stem[1..];
        }

        var cut = true;

        while (cut)
        {
            cut = false;

            foreach (var suffix in new[] { "Repository", "Ledger", "Store" })
            {
                if (stem.EndsWith(suffix, StringComparison.Ordinal) && stem.Length > suffix.Length)
                {
                    stem = stem[..^suffix.Length];
                    cut = true;
                    break;
                }
            }
        }

        return stem;
    }

    /// <summary>The refusal result a scenario ends in, or null when it ends in a success.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="scenario">The scenario record.</param>
    /// <returns>The linked result record when its outcome is refusal; otherwise null.</returns>
    private static Record? RefusalOf(ProjectModel model, Record scenario)
    {
        var resultId = scenario.Ids(RecordFields.Result) is { Count: > 0 } scenarioIds ? scenarioIds[0] : null;

        return resultId is not null
            && model.ById.TryGetValue(resultId, out var result)
            && result.Field(RecordFields.Outcome) == "refusal"
                ? result
                : null;
    }

    /// <summary>
    ///     Whether an inline harness step drives the use case without a steps class to
    ///     reach through: the test carries an inline when step, and it dispatched the
    ///     use case message or requested the use case endpoint route itself.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="home">The use case home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the inline when step drives the use case.</returns>
    private static bool InlineDrives(ProofIndex index, CodeScenarioTest test, string home, Record useCase) =>
        test.Steps.Any(step => step.Phase == "when" && IsInlineLikeStep(step))
        && SentOrRequested(index, test, home, useCase);

    /// <summary>
    ///     Whether the test sends the use case message or requests its endpoint
    ///     route itself, with no steps class to reach through.
    /// </summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="home">The use case home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the test dispatched the message or requested the route.</returns>
    private static bool SentOrRequested(ProofIndex index, CodeScenarioTest test, string home, Record useCase)
    {
        var pascal = Naming.Pascal(home);

        return Dispatched(test, pascal + "Command") || Dispatched(test, pascal + "Query")
            || (index.EndpointsByUseCaseId.TryGetValue(useCase.Id, out var endpoints)
                && endpoints.Any(endpoint => test.RequestedRoutes.Any(route => RouteMatches(endpoint.Route, route))));
    }

    /// <summary>
    ///     Whether a step runs on an inline harness receiver with no steps class: its
    ///     receiver type resolved to none, or it calls a harness phase method such as
    ///     <c>s.When(...)</c> in a <c>Scenario.RunAsync</c> lambda, whose receiver the
    ///     reader resolves to the containing test type.
    /// </summary>
    /// <param name="step">The scenario step.</param>
    /// <returns>True when the step carries no steps class receiver.</returns>
    private static bool IsInlineStep(ScenarioStep step) =>
        string.IsNullOrEmpty(step.ReceiverType)
        || step.Method is "Given" or "When" or "Then";

    /// <summary>The closed scenario step driver suffixes recognized by proof confirmation.</summary>
    private static readonly string[] StepClassSuffixes = ["Steps", "HttpDriver", "FlowSteps"];

    /// <summary>Whether a type name ends with a recognized scenario step driver suffix.</summary>
    /// <param name="typeName">The type name to check.</param>
    /// <returns>True when the type ends with Steps, HttpDriver, or FlowSteps.</returns>
    private static bool IsStepDriverType(string typeName) =>
        StepClassSuffixes.Any(suffix => typeName.EndsWith(suffix, StringComparison.Ordinal));

    /// <summary>Strips a recognized step driver suffix from a configured step class name.</summary>
    /// <param name="name">The configured step class name.</param>
    /// <returns>The stem without its Steps, HttpDriver, or FlowSteps suffix.</returns>
    private static string StripStepSuffix(string name)
    {
        foreach (var suffix in StepClassSuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                return name[..^suffix.Length];
            }
        }

        return name;
    }

    /// <summary>
    ///     Whether a step runs without a steps class to reach through: an inline
    ///     harness step, or a step invoked on a typed field receiver such as a
    ///     mediator or HTTP client field, whose receiver type is no steps class.
    ///     A step is not refused for its typed field receiver alone when no steps
    ///     class stands behind it; the dispatch and route the test performs are
    ///     the evidence instead.
    /// </summary>
    /// <param name="step">The scenario step.</param>
    /// <returns>True when the step carries no steps class receiver.</returns>
    private static bool IsInlineLikeStep(ScenarioStep step) =>
        IsInlineStep(step)
        || (step.ReceiverType is { Length: > 0 } type
            && !IsStepDriverType(type));

    /// <summary>
    ///     Whether one step reaches the use case: it belongs to the use case's steps or driver class, it calls the use
    ///     case's generated-client operation, it requests the use case's endpoint route itself, or it looks its
    ///     argument up in its class's probe table and requests the route found there.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="step">The scenario step.</param>
    /// <param name="home">The use case's home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the step reaches the use case.</returns>
    private static bool Reaches(ProjectModel model, ProofIndex index, ScenarioStep step, string home, Record useCase)
    {
        var pascal = Naming.Pascal(home);
        var routes = new List<string>();

        foreach (var stepsClass in StepClassesOf(step))
        {
            if (StepClassSuffixes.Any(suffix => stepsClass == pascal + suffix))
            {
                return true;
            }

            if (model.StepCalls.TryGetValue($"{stepsClass}.{step.Method}", out var called) && called.Contains(pascal))
            {
                return true;
            }

            if (model.StepFacts.TryGetValue($"{stepsClass}.{step.Method}", out var facts))
            {
                routes.AddRange(facts.Routes);
            }

            if (model.ProbeRoutes.TryGetValue(stepsClass, out var table))
            {
                routes.AddRange(step.Arguments.Select(argument => table.GetValueOrDefault(argument)).OfType<string>());
            }
        }

        return routes.Count > 0
            && index.EndpointsByUseCaseId.TryGetValue(useCase.Id, out var endpoints)
            && endpoints.Any(endpoint => routes.Any(route => RouteMatches(endpoint.Route, route)));
    }

    /// <summary>
    ///     The candidate step or driver classes a step runs on: the declared type of its receiver when known,
    ///     else the receiver's PascalCased name paired with each closed driver suffix (Steps, HttpDriver, FlowSteps),
    ///     since a scenario base class may declare the property instead of the scenario class.
    /// </summary>
    /// <param name="step">The scenario step.</param>
    /// <returns>The candidate step driver class names.</returns>
    private static IReadOnlyList<string> StepClassesOf(ScenarioStep step)
    {
        if (step.ReceiverType is { Length: > 0 } type)
        {
            return [type];
        }

        if (step.Receiver.Length == 0)
        {
            return [];
        }

        var stem = char.ToUpperInvariant(step.Receiver[0]) + step.Receiver[1..];

        return [stem + "Steps", stem + "HttpDriver", stem + "FlowSteps"];
    }

    /// <summary>
    ///     Whether a given step runs the use case and a later when step, followed by a then step, observes what
    ///     it changed: a listing window is changed in a given, and a refused order shows the window holds.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="home">The use case's home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when a later step observes what a given step changed.</returns>
    private static bool ObservedLater(ProjectModel model, ProofIndex index, CodeScenarioTest test, string home, Record useCase)
    {
        var cause = -1;

        for (var position = 0; position < test.Steps.Count; position++)
        {
            var step = test.Steps[position];

            if (cause < 0)
            {
                if (step.Phase == "given"
                    && (Reaches(model, index, step, home, useCase)
                        || (IsInlineLikeStep(step) && SentOrRequested(index, test, home, useCase))))
                {
                    cause = position;
                }

                continue;
            }

            if (step.Phase == "when")
            {
                return test.Steps.Skip(position + 1).Any(later => later.Phase == "then");
            }
        }

        return false;
    }

    /// <summary>The events that set a background use case off: the triggeredBy of each reaction running it.</summary>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The events that set a background use case off.</returns>
    private static HashSet<string> TriggerEvents(ProofIndex index, Record useCase) =>
        index.TriggerEventsByUseCaseId.GetValueOrDefault(useCase.Id) ?? new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    ///     Whether a when step sets the use case off from upstream: it drives a declared producer, a use case
    ///     that raises an event a reaction running the use case reacts to or whose own effects run it, or it
    ///     is a step of a declared job trigger.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when a when step sets the use case off from upstream.</returns>
    private static bool Triggers(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record useCase)
    {
        foreach (var producer in ProducersOf(index, useCase))
        {
            if (Identifiers.TrySplit(producer.Id, out _, out _, out var name)
                && name is not null
                && test.Steps.Any(step => step.Phase == "when"
                    && (Reaches(model, index, step, name, producer)
                        || (IsInlineLikeStep(step) && SentOrRequested(index, test, name, producer)))))
            {
                return true;
            }
        }

        var jobs = index.JobsByRunsUseCaseId.TryGetValue(useCase.Id, out var runningJobs) && runningJobs.Count > 0;

        return jobs && test.Steps.Any(step =>
            step.Phase == "when"
            && model.Config.JobTriggerSteps.Any(trigger =>
                string.Equals(step.ReceiverType, trigger, StringComparison.Ordinal)
                || string.Equals(step.Receiver, StripStepSuffix(trigger), StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    ///     Whether a then step asserts an effect rather than only the outcome of a request: a step of a class
    ///     named in <c>proof.outcomeOnlySteps</c> states that a call succeeded or was refused, which a job or
    ///     a reaction does not answer, so it proves nothing about what the use case did.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when a then step asserts an effect.</returns>
    private static bool AssertsEffect(ProjectModel model, CodeScenarioTest test) =>
        test.Steps.Any(step =>
            step.Phase == "then"
            && !model.Config.OutcomeOnlySteps.Any(only =>
                string.Equals(step.ReceiverType, only, StringComparison.Ordinal)
                || string.Equals(step.Receiver, StripStepSuffix(only), StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    ///     Whether the test asserts a refusal code directly: the exact code, a client
    ///     code the project's refusal map translates to it, or the HTTP status the
    ///     project's refusal table maps to it, written in an assertion of the test.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="code">The refusal code the test must assert.</param>
    /// <returns>True when the test asserts the refusal code.</returns>
    private static bool AssertsCode(ProjectModel model, ProofIndex index, CodeScenarioTest test, string code)
    {
        if (AssertedPositively(model, index, test, test.AssertedCodes, code))
        {
            return true;
        }

        return model.Config.RefusalStatuses.TryGetValue(code, out var status)
            && test.Statuses.Contains(status);
    }

    /// <summary>
    ///     Whether the test asserts a rule's refusal code, in the test or inside a then
    ///     step it runs: the exact code, a synced constant, a typed exception, a client
    ///     alias, or the mapped HTTP status, never a negated-only mention.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="code">The refusal code the rule declares.</param>
    /// <returns>True when the test asserts the rule's refusal code.</returns>
    private static bool RuleCodeAsserted(ProjectModel model, ProofIndex index, CodeScenarioTest test, string code)
    {
        var (codes, statuses) = AssertedFacts(model, test);

        if (AssertedPositively(model, index, test, codes, code))
        {
            return true;
        }

        return model.Config.RefusalStatuses.TryGetValue(code, out var status)
            && statuses.Contains(status);
    }

    /// <summary>The refusal codes and HTTP statuses a test asserts, in itself and inside its then steps.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <returns>The asserted codes and statuses.</returns>
    private static (HashSet<string> Codes, HashSet<int> Statuses) AssertedFacts(ProjectModel model, CodeScenarioTest test)
    {
        var thenFacts = test.Steps
            .Where(step => step.Phase == "then")
            .SelectMany(step => StepClassesOf(step).Select(stepsClass => model.StepFacts.GetValueOrDefault($"{stepsClass}.{step.Method}")))
            .OfType<StepFacts>()
            .ToList();
        var codes = test.AssertedCodes.Concat(thenFacts.SelectMany(facts => facts.Codes)).ToHashSet(StringComparer.Ordinal);
        var statuses = test.Statuses.Concat(thenFacts.SelectMany(facts => facts.Statuses)).ToHashSet();

        return (codes, statuses);
    }

    /// <summary>
    ///     Whether an asserted token positively resolves to the code. A code that
    ///     appears only inside negated assertions never counts as asserted, even when
    ///     the reader also collected the negated token among the asserted codes.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="codes">The codes, constant names, and exception names asserted.</param>
    /// <param name="code">The refusal code the test must assert.</param>
    /// <returns>True when the test positively asserts the refusal code.</returns>
    private static bool AssertedPositively(ProjectModel model, ProofIndex index, CodeScenarioTest test, IReadOnlyCollection<string> codes, string code) =>
        !IsCodeNegated(test, code) && MatchesAssertedCode(model, index, codes, code);

    /// <summary>Whether the test names the code only inside negated assertions.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="code">The refusal code to look up among the negated codes.</param>
    /// <returns>True when a negated code resolves to the refusal code.</returns>
    private static bool IsCodeNegated(CodeScenarioTest test, string code) =>
        test.NegatedCodes.Any(negated =>
            string.Equals(negated, code, StringComparison.Ordinal)
            || code.EndsWith("." + negated, StringComparison.Ordinal)
            || negated.EndsWith("." + code, StringComparison.Ordinal));

    /// <summary>
    ///     Whether the test asserts the refusal: the exact code, a synced refusal-code
    ///     constant, a typed domain exception carrying that code, a client code the
    ///     project's refusal map translates to it, or the HTTP status the project's
    ///     refusal table maps to it, written in the test or asserted inside a then step
    ///     it runs.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="refusal">The refusal result.</param>
    /// <returns>True when the test asserts the refusal.</returns>
    private static bool Asserts(ProjectModel model, ProofIndex index, CodeScenarioTest test, Record refusal)
    {
        if (RefusalCode.Of(refusal) is not { } code)
        {
            return false;
        }

        var (codes, statuses) = AssertedFacts(model, test);

        if (AssertedPositively(model, index, test, codes, code))
        {
            return true;
        }

        return model.Config.RefusalStatuses.TryGetValue(code, out var status)
            && statuses.Contains(status);
    }

    /// <summary>
    ///     Reports a placeholder probe: a scenario probe whose final step expects a
    ///     refusal or an error status that contradicts the refusal the scenario
    ///     declares, such as a scaffold probe expecting status 404 and a placeholder
    ///     refusal on a scenario whose declared refusal maps to 409. A probe expecting
    ///     the declared refusal at its mapped status reports nothing, and a status is
    ///     judged only when the refusal table maps the declared code.
    /// </summary>
    /// <param name="model">The project model holding every scenario and its declared results.</param>
    private static void CheckPlaceholderProbes(ProjectModel model)
    {
        foreach (var scenario in model.RecordsOfType(RecordTypes.Scenario))
        {
            if (scenario.Raw.ValueKind != JsonValueKind.Object
                || !scenario.Raw.TryGetProperty("probe", out var probe)
                || probe.ValueKind != JsonValueKind.Object
                || ExpectOf(probe) is not { } expect)
            {
                continue;
            }

            if (model.Problems.Any(finding =>
                    finding.Code == "placeholder-probe-mismatch" && finding.Subject == scenario.Id))
            {
                continue;
            }

            var probeRefusal = TextOf(expect, "refusal");
            var status = StatusOfExpect(expect);
            var declared = RefusalOf(model, scenario) is { } refusal ? RefusalCode.Of(refusal) : null;

            if (probeRefusal is { Length: > 0 })
            {
                if (declared is not { Length: > 0 })
                {
                    model.Problems.Add(new Finding(
                        "placeholder-probe-mismatch",
                        $"Probe '{scenario.Id}' expects refusal '{probeRefusal}' but the scenario declares no refusal result.",
                        scenario.File,
                        scenario.Line,
                        scenario.Id));
                    continue;
                }

                if (!RefusalMatches(model, probeRefusal, declared))
                {
                    model.Problems.Add(new Finding(
                        "placeholder-probe-mismatch",
                        $"Probe '{scenario.Id}' expects refusal '{probeRefusal}' but the scenario declares refusal '{declared}'.",
                        scenario.File,
                        scenario.Line,
                        scenario.Id));
                    continue;
                }
            }

            if (status is >= 400
                && declared is { Length: > 0 }
                && model.Config.RefusalStatuses.TryGetValue(declared, out var mapped)
                && status != mapped)
            {
                model.Problems.Add(new Finding(
                    "placeholder-probe-mismatch",
                    $"Probe '{scenario.Id}' expects HTTP status {status} but the declared refusal '{declared}' maps to {mapped}.",
                    scenario.File,
                    scenario.Line,
                    scenario.Id));
            }
        }
    }

    /// <summary>
    ///     The expected-response object a probe states: the final step expect of a
    ///     steps probe, else the probe expect of a one-step probe, or null when the
    ///     probe states none.
    /// </summary>
    /// <param name="probe">The scenario probe JSON object.</param>
    /// <returns>The final expect object, or null.</returns>
    private static JsonElement? ExpectOf(JsonElement probe)
    {
        if (probe.TryGetProperty("steps", out var steps)
            && steps.ValueKind == JsonValueKind.Array
            && steps.GetArrayLength() > 0)
        {
            var final = steps[steps.GetArrayLength() - 1];

            return final.ValueKind == JsonValueKind.Object
                && final.TryGetProperty("expect", out var finalExpect)
                && finalExpect.ValueKind == JsonValueKind.Object
                    ? finalExpect
                    : null;
        }

        return probe.TryGetProperty("expect", out var expect) && expect.ValueKind == JsonValueKind.Object
            ? expect
            : null;
    }

    /// <summary>The HTTP status an expect object states, or null when it states none.</summary>
    /// <param name="expect">The probe expect JSON object.</param>
    /// <returns>The expected status, or null.</returns>
    private static int? StatusOfExpect(JsonElement expect)
    {
        if (!expect.TryGetProperty("status", out var status))
        {
            return null;
        }

        if (status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var number))
        {
            return number;
        }

        return status.ValueKind == JsonValueKind.String
            && int.TryParse(status.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
    }

    /// <summary>
    ///     Whether a probe refusal names the declared refusal code: exactly, by its
    ///     short name, or through a client alias the project refusal map translates.
    /// </summary>
    /// <param name="model">The project model whose refusal aliases are read.</param>
    /// <param name="probeRefusal">The refusal the probe expects.</param>
    /// <param name="declared">The refusal code the scenario declares.</param>
    /// <returns>True when the probe refusal names the declared code.</returns>
    private static bool RefusalMatches(ProjectModel model, string probeRefusal, string declared) =>
        string.Equals(probeRefusal, declared, StringComparison.Ordinal)
        || declared.EndsWith("." + probeRefusal, StringComparison.Ordinal)
        || probeRefusal.EndsWith("." + declared, StringComparison.Ordinal)
        || (model.Config.RefusalAliases.TryGetValue(probeRefusal, out var alias)
            && (string.Equals(alias, declared, StringComparison.Ordinal)
                || declared.EndsWith("." + alias, StringComparison.Ordinal)));

    /// <summary>
    ///     Whether the scenario's result declares fields a test can assert past the
    ///     status: the result record carries a fields list, or the use case declares
    ///     output fields. A result declaring no fields proves its success by status.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="scenario">The scenario record.</param>
    /// <param name="useCase">The use case the scenario belongs to.</param>
    /// <returns>True when the scenario result declares fields.</returns>
    private static bool ResultDeclaresFields(ProjectModel model, Record scenario, Record useCase)
    {
        var resultId = scenario.Ids(RecordFields.Result) is { Count: > 0 } resultIds ? resultIds[0] : null;

        if (resultId is not null
            && model.ById.TryGetValue(resultId, out var result)
            && DeclaresFields(result.Raw))
        {
            return true;
        }

        return useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && DeclaresFields(outputs);
    }

    /// <summary>Whether a JSON value declares a non-empty fields list anywhere inside it.</summary>
    /// <param name="value">The JSON value to search.</param>
    /// <returns>True when a non-empty fields array appears inside the value.</returns>
    private static bool DeclaresFields(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (value.TryGetProperty(RecordFields.Fields, out var fields)
                && fields.ValueKind == JsonValueKind.Array
                && fields.GetArrayLength() > 0)
            {
                return true;
            }

            return value.EnumerateObject().Any(property => DeclaresFields(property.Value));
        }

        return value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().Any(DeclaresFields);
    }

    /// <summary>Whether any asserted code matches the expected refusal code directly, via a synced refusal-code constant, via a domain exception type, or via a configured alias.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="index">The pre-indexed lookups built once from the model.</param>
    /// <param name="assertedCodes">The codes, constant names, and exception names asserted by the test.</param>
    /// <param name="code">The refusal code the test must assert.</param>
    /// <returns>True when any asserted token resolves to the expected refusal code.</returns>
    private static bool MatchesAssertedCode(
        ProjectModel model,
        ProofIndex index,
        IReadOnlyCollection<string> assertedCodes,
        string code)
    {
        var genericSuffix = code.Contains('.', StringComparison.Ordinal) ? null : "." + code;

        bool MatchesCode(string candidate) =>
            string.Equals(candidate, code, StringComparison.Ordinal)
            || (genericSuffix is not null && candidate.EndsWith(genericSuffix, StringComparison.Ordinal));

        foreach (var asserted in assertedCodes)
        {
            if (MatchesCode(asserted))
            {
                return true;
            }

            if (index.RefusalConstantToCode.TryGetValue(asserted, out var constantCode)
                && MatchesCode(constantCode))
            {
                return true;
            }

            if (model.RefusalCodes.TryGetValue(asserted, out var exceptionCodes)
                && exceptionCodes.Any(MatchesCode))
            {
                return true;
            }

            if (model.Config.RefusalAliases.TryGetValue(asserted, out var declared)
                && MatchesCode(declared))
            {
                return true;
            }
        }

        return false;
    }
}

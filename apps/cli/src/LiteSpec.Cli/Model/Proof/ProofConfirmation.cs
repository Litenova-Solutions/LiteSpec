using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Proof;

/// <summary>
///     Confirms what a test proves: whether a backend or browser test's claim on a
///     scenario, a rule, or a self-confirming record holds through the public
///     boundary the test drives.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
static class ProofConfirmation
{
    /// <summary>Computes the proves links of every backend and browser test.</summary>
    /// <param name="model">The project model.</param>
    public static void Compute(ProjectModel model)
    {
        foreach (var test in model.Tests)
        {
            var passing = model.TestRun is not null
                && model.TestRun.OutcomeByMethod.TryGetValue(test.Name, out var outcome)
                    ? outcome == "Passed"
                    : (bool?)null;

            foreach (var claim in test.Claims)
            {
                model.Proves.Add(new ProvesLink(
                    test.Name, claim, Confirm(model, test, claim), passing, Indirect(model, claim)));
            }
        }

        foreach (var test in model.BrowserTests)
        {
            var passing = model.TestRun?.PassingOfTitle(test.Title);

            foreach (var claim in test.Proves)
            {
                model.Proves.Add(new ProvesLink(
                    test.Title, claim, BrowserConfirm(model, test, claim), passing, Indirect(model, claim)));
            }
        }

        // A result file proves a scenario directly when a test case names it in a
        // litespec.proves property, for runners whose steps carry no mark.
        if (model.TestRun is not null)
        {
            var proved = model.TestRun.OutcomeByScenario
                .OrderBy(entry => entry.Key, StringComparer.Ordinal);

            foreach (var (claim, outcome) in proved)
            {
                if (!model.ById.TryGetValue(claim, out var claimed) || claimed.Type != RecordTypes.Scenario)
                {
                    continue;
                }

                model.Proves.Add(new ProvesLink(
                    claim, claim, true, outcome == "Passed", Indirect(model, claim)));
            }
        }

        ComputeExercised(model);
    }

    /// <summary>
    ///     A flow step is exercised when a passing test proved a scenario of a
    ///     use case that serves the step.
    /// </summary>
    /// <param name="model">The project model.</param>
    private static void ComputeExercised(ProjectModel model)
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
                || ModelBuilder.UseCaseOf(model, home) is not { } useCase)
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
    public static bool BrowserConfirm(ProjectModel model, CodeBrowserTest test, string claim)
    {
        if (claim.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return Provisions.IsProvisionId(claim)
                && (model.Provisions.Count == 0 || model.Provisions.Contains(claim));
        }

        if (!model.ById.TryGetValue(claim, out var claimed))
        {
            return false;
        }

        if (claimed.Type is RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
        {
            return test.Texts.Count > 0 || test.Codes.Count > 0;
        }

        if (claimed.Type == RecordTypes.Rule)
        {
            var governed = claimed.Ids(RecordFields.Governs);

            return test.Proves.Any(other =>
                other != claim
                && model.ById.TryGetValue(other, out var scenario)
                && scenario.Type == RecordTypes.Scenario
                && Identifiers.TrySplit(other, out _, out var home, out _)
                && home is not null
                && ModelBuilder.UseCaseOf(model, home) is { } useCase
                && governed.Contains(useCase.Id, StringComparer.Ordinal)
                && BrowserConfirm(model, test, other));
        }

        if (claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        if (!Identifiers.TrySplit(claim, out _, out var scenarioHome, out _) || scenarioHome is null
            || ModelBuilder.UseCaseOf(model, scenarioHome) is not { } scenarioUseCase)
        {
            return false;
        }

        var reached = model.Records
            .Where(record => record.Type == RecordTypes.Screen
                && record.Field(RecordFields.Route) is { } address
                && record.Ids(RecordFields.Offers).Contains(scenarioUseCase.Id, StringComparer.Ordinal))
            .Any(screen => test.Gotos.Any(target =>
                Readers.FrontendFactsRules.AddressMatches(screen.Field(RecordFields.Route)!, target)));

        if (!reached)
        {
            return false;
        }

        var resultId = claimed.Ids(RecordFields.Result) is { Count: > 0 } claimedIds ? claimedIds[0] : null;
        var result = resultId is not null && model.ById.TryGetValue(resultId, out var found) ? found : null;

        if (result?.Field(RecordFields.Outcome) == "refusal")
        {
            return RefusalCode.Of(result) is { } code && test.Codes.Contains(code, StringComparer.Ordinal);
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

    /// <summary>Whether the claim is indirect: a scenario of a background-only use case.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="claim">The record the test claims to prove.</param>
    /// <returns>True when the claim is indirect.</returns>
    private static bool Indirect(ProjectModel model, string claim)
    {
        if (!model.ById.TryGetValue(claim, out var claimed) || claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        return Identifiers.TrySplit(claim, out _, out var home, out _)
            && home is not null
            && ModelBuilder.UseCaseOf(model, home) is { } useCase
            && UseCaseQueries.BackgroundOnly(model, useCase);
    }

    /// <summary>
    ///     Confirms a proves claim. A steps test proves through the public boundary: a
    ///     when step of the use case's steps class or generated-client operation plus a
    ///     then step, asserting the refusal code for a refusal. A refusal also confirms
    ///     from the HTTP status the project's refusal table maps to its code, or from a
    ///     client code the project's refusal map translates to it. An integration test
    ///     proves by constructing the message it sends or requesting the use case's own
    ///     endpoint, plus an assertion. No test constructs a handler or a repository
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
    public static bool Confirm(ProjectModel model, CodeScenarioTest test, string claim)
    {
        if (claim.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return Provisions.IsProvisionId(claim)
                && (model.Provisions.Count == 0 || model.Provisions.Contains(claim));
        }

        if (!model.ById.TryGetValue(claim, out var claimed))
        {
            return false;
        }

        if (claimed.Type == RecordTypes.Rule)
        {
            return ConfirmRule(model, test, claimed);
        }

        if (claimed.Type is RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent)
        {
            return test.HasAssertion || test.Steps.Any(step => step.Phase == "then");
        }

        if (claimed.Type != RecordTypes.Scenario)
        {
            return false;
        }

        if (!Identifiers.TrySplit(claim, out _, out var home, out _)
            || home is null
            || ModelBuilder.UseCaseOf(model, home) is not { } useCase)
        {
            return false;
        }

        // No test constructs a handler or a repository directly, at any boundary.
        if (ConstructsHandlerOrRepository(test))
        {
            return false;
        }

        // Constructing the aggregate itself reaches inside every boundary except the
        // Domain unit boundary, where the aggregate act is the public boundary a pure
        // domain rule or refusal is proved through.
        if (ConstructsAggregate(test, model) && (test.Steps.Count > 0 || !IsDomainBoundary(test)))
        {
            return false;
        }

        var refusal = RefusalOf(model, claimed);

        if (test.Steps.Count > 0)
        {
            if (UseCaseQueries.BackgroundOnly(model, useCase))
            {
                // The trigger may arrive through an entry the model does not link to the reaction, such as a
                // processor webhook, so any when step sets it off; the assertion is what ties the proof to it.
                var setOff = Triggers(model, test, useCase) || test.Steps.Any(step => step.Phase == "when");
                var asserted = refusal is null ? AssertsEffect(model, test) : Asserts(model, test, refusal) || AssertsEffect(model, test);

                return setOff && asserted;
            }

            // The use case runs in a when step; or it runs in a given step and a later when step observes what it
            // changed; or a when step drives a use case whose fact or effect runs it. Each needs a then step.
            var driven = test.Steps.Any(step => step.Phase == "when" && Reaches(model, step, home, useCase));
            var observed = !driven && ObservedLater(model, test, home, useCase);
            var downstream = !driven && !observed && Triggers(model, test, useCase) && AssertsEffect(model, test);

            if (!driven && !observed && !downstream)
            {
                return false;
            }

            if (!test.Steps.Any(step => step.Phase == "then"))
            {
                return false;
            }

            return refusal is null || Asserts(model, test, refusal);
        }

        // A Domain unit test proves a pure domain rule or refusal through the aggregate
        // act itself, with no steps, message, or endpoint in between.
        if (IsDomainBoundary(test) && DomainProof(model, test, useCase, refusal))
        {
            return true;
        }

        // A background scenario proves one hop out: the test sets the trigger off through
        // a mediator or host boundary and asserts the observable effect.
        if (UseCaseQueries.BackgroundOnly(model, useCase) && BackgroundProof(model, test, useCase))
        {
            return true;
        }

        var pascal = Naming.Pascal(home);

        // An integration test constructs the message it sends, or requests the use case's own endpoint.
        var sendsMessage = Builds(test, pascal + "Command") || Builds(test, pascal + "Query");
        var requestsEndpoint = model.Code.Endpoints
            .Where(endpoint => endpoint.UseCaseId == useCase.Id && endpoint.Route.Length > 0)
            .Any(endpoint => test.Routes.Any(route => RouteMatches(endpoint.Route, route)));

        if (!sendsMessage && !requestsEndpoint)
        {
            return false;
        }

        if (!test.HasAssertion)
        {
            return false;
        }

        if (refusal is null)
        {
            return true;
        }

        return Asserts(model, test, refusal);
    }

    /// <summary>Whether the test builds the message type, plainly or namespace-qualified.</summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="want">The message type name the test must build.</param>
    /// <returns>True when the test builds the message type.</returns>
    private static bool Builds(CodeScenarioTest test, string want) =>
        test.CreatedTypes.Any(type =>
            type == want || type.EndsWith("." + want, StringComparison.Ordinal));

    /// <summary>
    ///     Whether the test reaches past the public boundary: it constructs a handler,
    ///     an aggregate, or a repository directly instead of driving the use case through
    ///     its steps, its message, or its endpoint.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <param name="model">The project model.</param>
    /// <returns>True when the test constructs a handler, an aggregate, or a repository directly.</returns>
    private static bool ConstructsInside(CodeScenarioTest test, ProjectModel model) =>
        ConstructsHandlerOrRepository(test) || ConstructsAggregate(test, model);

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
    /// <param name="model">The project model.</param>
    /// <returns>True when the test constructs an aggregate root directly.</returns>
    private static bool ConstructsAggregate(CodeScenarioTest test, ProjectModel model)
    {
        if (test.CreatedTypes.Count == 0)
        {
            return false;
        }

        return model.Records.Any(record =>
            record.Type == RecordTypes.Aggregate
            && Identifiers.TrySplit(record.Id, out _, out _, out var aggregate)
            && aggregate is not null
            && test.CreatedTypes.Contains(Naming.Pascal(aggregate), StringComparer.Ordinal));
    }

    /// <summary>
    ///     Whether the test sits at the Domain unit boundary: its folder or namespace
    ///     carries a Domain segment, or it is a host-free unit test in a class that
    ///     names the Domain boundary. At this boundary the aggregate act is the public
    ///     boundary; everywhere else the message, the endpoint, or the steps are.
    /// </summary>
    /// <param name="test">The scenario test.</param>
    /// <returns>True when the test sits at the Domain unit boundary.</returns>
    private static bool IsDomainBoundary(CodeScenarioTest test)
    {
        static bool HasDomainSegment(string value) =>
            value.Split('/', '\\', '.').Any(part => string.Equals(part, "Domain", StringComparison.OrdinalIgnoreCase));

        if (HasDomainSegment(test.File) || HasDomainSegment(test.Name))
        {
            return true;
        }

        return test.Steps.Count == 0
            && test.ResolvedServices.Count == 0
            && test.Class.Contains("Domain", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Whether a Domain unit test confirms the scenario through the aggregate act:
    ///     no steps, a call onto the scenario use case's aggregate or construction of it,
    ///     an assertion, and the refusal code asserted when the scenario ends in a refusal.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The use case the scenario belongs to.</param>
    /// <param name="refusal">The refusal result the scenario ends in, or null for a success.</param>
    /// <returns>True when the Domain unit test confirms the scenario.</returns>
    private static bool DomainProof(ProjectModel model, CodeScenarioTest test, Record useCase, Record? refusal)
    {
        if (test.Steps.Count > 0
            || !test.HasAssertion
            || !InvokesAggregate(model, test, UseCaseQueries.AggregateOf(model, useCase)))
        {
            return false;
        }

        return refusal is null || Asserts(model, test, refusal);
    }

    /// <summary>
    ///     Whether the test invokes the aggregate act: a static call on the aggregate
    ///     type, or construction of the aggregate itself. With no aggregate named, any
    ///     aggregate of the model counts.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="aggregate">The aggregate whose act the test must invoke, or null for any aggregate.</param>
    /// <returns>True when the test calls onto or constructs the aggregate.</returns>
    private static bool InvokesAggregate(ProjectModel model, CodeScenarioTest test, Record? aggregate)
    {
        var candidates = new List<string>();

        if (aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var leaf)
            && leaf is not null)
        {
            candidates.Add(Naming.Pascal(leaf));
        }
        else
        {
            foreach (var record in model.Records.Where(record => record.Type == RecordTypes.Aggregate))
            {
                if (Identifiers.TrySplit(record.Id, out _, out _, out var name) && name is not null)
                {
                    candidates.Add(Naming.Pascal(name));
                }
            }
        }

        return candidates.Any(pascal =>
            test.StaticCalls.Any(call => call.StartsWith(pascal + ".", StringComparison.Ordinal))
            || test.CreatedTypes.Contains(pascal, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Whether a background scenario confirms one hop out, with no steps: the test
    ///     sets the trigger off and asserts the observable effect, which is the assertion
    ///     the steps path reads from its then step.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The background use case the scenario belongs to.</param>
    /// <returns>True when the test sets the background use case off and asserts its effect.</returns>
    private static bool BackgroundProof(ProjectModel model, CodeScenarioTest test, Record useCase) =>
        test.HasAssertion && SetsOffBackground(model, test, useCase);

    /// <summary>
    ///     Whether the test sets a background use case off one hop upstream: it dispatches
    ///     a trigger event through a mediator or host boundary, sends a producer message
    ///     whose event or effect runs the use case, or executes the job that runs it
    ///     through its host.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The background use case the scenario belongs to.</param>
    /// <returns>True when the test sets the background use case off.</returns>
    private static bool SetsOffBackground(ProjectModel model, CodeScenarioTest test, Record useCase)
    {
        var triggerNames = TriggerEvents(model, useCase)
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
        // the use case, as an integration test sends the message it proves through.
        foreach (var producer in ProducersOf(model, useCase))
        {
            if (Identifiers.TrySplit(producer.Id, out _, out _, out var name)
                && name is not null
                && (Builds(test, Naming.Pascal(name) + "Command") || Builds(test, Naming.Pascal(name) + "Query")))
            {
                return true;
            }
        }

        // The test executes the job that runs the use case through its host.
        foreach (var job in model.Records.Where(record => record.Type == RecordTypes.Job
                     && record.EdgeIds(RecordFields.Runs).Contains(useCase.Id, StringComparer.Ordinal)))
        {
            if (Identifiers.TrySplit(job.Id, out _, out _, out var name)
                && name is not null
                && (MentionsType(test, Naming.Pascal(name)) || ResolvesJob(test, Naming.Pascal(name))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The producer use cases that set a background use case off one hop upstream.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="useCase">The background use case the producers run.</param>
    /// <returns>The use cases that raise a trigger event of a running reaction or run the use case themselves.</returns>
    private static List<Record> ProducersOf(ProjectModel model, Record useCase)
    {
        var trigger = TriggerEvents(model, useCase);

        return model.Records
            .Where(record => record.Type == RecordTypes.UseCase
                && record.Id != useCase.Id
                && (record.Ids(RecordFields.Raises).Any(trigger.Contains)
                    || record.EdgeIds(RecordFields.Runs).Contains(useCase.Id, StringComparer.Ordinal)))
            .ToList();
    }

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
    ///     rule only when it also proves a scenario of a use case the rule governs.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when the test confirms the rule claim.</returns>
    private static bool ConfirmRule(ProjectModel model, CodeScenarioTest test, Record rule)
    {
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
                || ModelBuilder.UseCaseOf(model, home) is not { } useCase
                || !Confirm(model, test, claim))
            {
                continue;
            }

            if (governed.Contains(useCase.Id, StringComparer.Ordinal))
            {
                return true;
            }

            if (UseCaseQueries.AggregateOf(model, useCase) is { } holder
                && governed.Contains(holder.Id, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return ConfirmRuleFact(model, test, rule);
    }

    /// <summary>
    ///     Confirms a rule claim from an integration fact: the test carries no steps,
    ///     resolves a service from the host, calls the message type of a governed use
    ///     case or calls onto the governed aggregate, and asserts afterwards.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when an integration fact confirms the rule claim.</returns>
    private static bool ConfirmRuleFact(ProjectModel model, CodeScenarioTest test, Record rule)
    {
        if (test.Steps.Count > 0
            || !test.HasAssertion
            || ConstructsHandlerOrRepository(test))
        {
            return false;
        }

        // A Domain unit fact proves a pure domain rule through the governed aggregate's
        // act, with no host service resolved.
        if (IsDomainBoundary(test) && ConfirmDomainRuleFact(model, test, rule))
        {
            return true;
        }

        if (test.ResolvedServices.Count == 0 || ConstructsInside(test, model))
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
                && (Builds(test, Naming.Pascal(operation) + "Command")
                    || Builds(test, Naming.Pascal(operation) + "Query")))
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
    /// <param name="test">The scenario test.</param>
    /// <param name="rule">The rule record.</param>
    /// <returns>True when a Domain unit fact confirms the rule claim.</returns>
    private static bool ConfirmDomainRuleFact(ProjectModel model, CodeScenarioTest test, Record rule)
    {
        if (RefusalCode.Of(rule) is { } code && !AssertsCode(model, test, code))
        {
            return false;
        }

        foreach (var governed in rule.Ids(RecordFields.Governs))
        {
            if (!model.ById.TryGetValue(governed, out var target))
            {
                continue;
            }

            if (target.Type == RecordTypes.Aggregate && InvokesAggregate(model, test, target))
            {
                return true;
            }

            if (target.Type == RecordTypes.UseCase && InvokesAggregate(model, test, UseCaseQueries.AggregateOf(model, target)))
            {
                return true;
            }

            if (target.Type == RecordTypes.Module && InvokesAggregate(model, test, null))
            {
                return true;
            }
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
    ///     Whether one step reaches the use case: it belongs to the use case's steps class, it calls the use
    ///     case's generated-client operation, it requests the use case's endpoint route itself, or it looks its
    ///     argument up in its class's probe table and requests the route found there.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="step">The scenario step.</param>
    /// <param name="home">The use case's home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the step reaches the use case.</returns>
    private static bool Reaches(ProjectModel model, ScenarioStep step, string home, Record useCase)
    {
        var pascal = Naming.Pascal(home);
        var stepsClass = StepsClassOf(step);

        if (stepsClass == pascal + "Steps")
        {
            return true;
        }

        if (model.StepCalls.TryGetValue($"{stepsClass}.{step.Method}", out var called) && called.Contains(pascal))
        {
            return true;
        }

        var routes = new List<string>();

        if (model.StepFacts.TryGetValue($"{stepsClass}.{step.Method}", out var facts))
        {
            routes.AddRange(facts.Routes);
        }

        if (model.ProbeRoutes.TryGetValue(stepsClass, out var table))
        {
            routes.AddRange(step.Arguments.Select(argument => table.GetValueOrDefault(argument)).OfType<string>());
        }

        return routes.Count > 0
            && model.Code.Endpoints
                .Where(endpoint => endpoint.UseCaseId == useCase.Id && endpoint.Route.Length > 0)
                .Any(endpoint => routes.Any(route => RouteMatches(endpoint.Route, route)));
    }

    /// <summary>
    ///     The steps class a step runs on: the declared type of its receiver, else the receiver's name with the
    ///     Steps suffix, since a scenario base class may declare the property instead of the scenario class.
    /// </summary>
    /// <param name="step">The scenario step.</param>
    /// <returns>The steps class a step runs on.</returns>
    private static string StepsClassOf(ScenarioStep step) =>
        step.ReceiverType is { Length: > 0 } type ? type : step.Receiver.Length > 0 ? char.ToUpperInvariant(step.Receiver[0]) + step.Receiver[1..] + "Steps" : "";

    /// <summary>
    ///     Whether a given step runs the use case and a later when step, followed by a then step, observes what
    ///     it changed: a listing window is changed in a given, and a refused order shows the window holds.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="home">The use case's home name.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when a later step observes what a given step changed.</returns>
    private static bool ObservedLater(ProjectModel model, CodeScenarioTest test, string home, Record useCase)
    {
        var cause = -1;

        for (var index = 0; index < test.Steps.Count; index++)
        {
            var step = test.Steps[index];

            if (cause < 0)
            {
                if (step.Phase == "given" && Reaches(model, step, home, useCase))
                {
                    cause = index;
                }

                continue;
            }

            if (step.Phase == "when")
            {
                return test.Steps.Skip(index + 1).Any(later => later.Phase == "then");
            }
        }

        return false;
    }

    /// <summary>The events that set a background use case off: the triggeredBy of each reaction running it.</summary>
    /// <param name="model">The project model.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The events that set a background use case off.</returns>
    private static HashSet<string> TriggerEvents(ProjectModel model, Record useCase)
    {
        var trigger = new HashSet<string>(StringComparer.Ordinal);

        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            if (!reaction.EdgeIds(RecordFields.Runs).Contains(useCase.Id, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var id in reaction.Ids(RecordFields.TriggeredBy))
            {
                if (model.ById.TryGetValue(id, out var target)
                    && target.Type is RecordTypes.DomainEvent or RecordTypes.IntegrationEvent)
                {
                    trigger.Add(id);
                }
            }
        }

        return trigger;
    }

    /// <summary>
    ///     Whether a when step sets the use case off from upstream: it drives a declared producer, a use case
    ///     that raises an event a reaction running the use case reacts to or whose own effects run it, or it
    ///     is a step of a declared job trigger.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when a when step sets the use case off from upstream.</returns>
    private static bool Triggers(ProjectModel model, CodeScenarioTest test, Record useCase)
    {
        foreach (var producer in ProducersOf(model, useCase))
        {
            if (Identifiers.TrySplit(producer.Id, out _, out _, out var name)
                && name is not null
                && test.Steps.Any(step => step.Phase == "when" && Reaches(model, step, name, producer)))
            {
                return true;
            }
        }

        var jobs = model.Records.Any(record => record.Type == RecordTypes.Job
            && record.EdgeIds(RecordFields.Runs).Contains(useCase.Id, StringComparer.Ordinal));

        return jobs && test.Steps.Any(step =>
            step.Phase == "when"
            && model.Config.JobTriggerSteps.Any(trigger =>
                string.Equals(step.ReceiverType, trigger, StringComparison.Ordinal)
                || string.Equals(step.Receiver, trigger.EndsWith("Steps", StringComparison.Ordinal) ? trigger[..^"Steps".Length] : trigger, StringComparison.OrdinalIgnoreCase)));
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
                || string.Equals(step.Receiver, only.EndsWith("Steps", StringComparison.Ordinal) ? only[..^"Steps".Length] : only, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    ///     Whether the test asserts a refusal code directly: the exact code, a client
    ///     code the project's refusal map translates to it, or the HTTP status the
    ///     project's refusal table maps to it, written in an assertion of the test.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="code">The refusal code the test must assert.</param>
    /// <returns>True when the test asserts the refusal code.</returns>
    private static bool AssertsCode(ProjectModel model, CodeScenarioTest test, string code)
    {
        if (test.AssertedCodes.Contains(code, StringComparer.Ordinal))
        {
            return true;
        }

        if (test.AssertedCodes.Any(asserted =>
            model.Config.RefusalAliases.TryGetValue(asserted, out var declared)
            && declared == code))
        {
            return true;
        }

        return model.Config.RefusalStatuses.TryGetValue(code, out var status)
            && test.Statuses.Contains(status);
    }

    /// <summary>
    ///     Whether the test asserts the refusal: the exact code, a client code the
    ///     project's refusal map translates to it, or the HTTP status the project's
    ///     refusal table maps to it, written in the test or asserted inside a then step
    ///     it runs.
    /// </summary>
    /// <param name="model">The project model.</param>
    /// <param name="test">The scenario test.</param>
    /// <param name="refusal">The refusal result.</param>
    /// <returns>True when the test asserts the refusal.</returns>
    private static bool Asserts(ProjectModel model, CodeScenarioTest test, Record refusal)
    {
        if (RefusalCode.Of(refusal) is not { } code)
        {
            return false;
        }

        var thenFacts = test.Steps
            .Where(step => step.Phase == "then")
            .Select(step => model.StepFacts.GetValueOrDefault($"{StepsClassOf(step)}.{step.Method}"))
            .OfType<StepFacts>()
            .ToList();
        var codes = test.AssertedCodes.Concat(thenFacts.SelectMany(facts => facts.Codes)).ToHashSet(StringComparer.Ordinal);
        var statuses = test.Statuses.Concat(thenFacts.SelectMany(facts => facts.Statuses)).ToHashSet();

        if (codes.Contains(code))
        {
            return true;
        }

        if (codes.Any(asserted =>
            model.Config.RefusalAliases.TryGetValue(asserted, out var declared)
            && declared == code))
        {
            return true;
        }

        return model.Config.RefusalStatuses.TryGetValue(code, out var status)
            && statuses.Contains(status);
    }
}

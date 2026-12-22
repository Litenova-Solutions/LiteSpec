using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>The proof checks: every use case has a success result and, at the large size, a scenario, every written refusal is thrown, and every claimed proof is reached and steady.</summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
/// <follows>litespec/core/use-cases#end-every-use-case-in-named-results</follows>
/// <follows>litespec/core/model#report-unverified-use-cases</follows>
internal static class ProofChecks
{
    /// <summary>
    ///     Whether a refusal code matches a template the project composes at run time and its key is a literal in
    ///     the code, the way a commit answers a lost uniqueness key from the key's scope.
    /// </summary>
    /// <param name="model">The loaded project model that holds the refusal templates and the scanned code literals.</param>
    /// <param name="code">The refusal code under test.</param>
    /// <returns>True when a composed refusal template matches the code and its key appears as a code literal; otherwise false.</returns>
    private static bool IsComposedFromLiteral(ProjectModel model, string code) =>
        model.Config.RefusalComposed.Any(template => RefusalTemplate.TryMatch(template, code, out var key) && model.Code.KeyLiterals.Contains(key));

    /// <summary>Reports use-case-success-missing, use-case-scenario-missing, use-case-unimplemented, reference-unknown, refusal-unimplemented, proves-unreached and then-assertion-vague.</summary>
    /// <param name="model">The loaded project model that holds every record, each test and the proof links.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var results = model.RecordsOfType(RecordTypes.Result);
        var thrown = model.Code.Literals.Select(literal => literal.Value).ToHashSet(StringComparer.Ordinal);

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (!Identifiers.TrySplit(useCase.Id, out _, out _, out var name))
            {
                continue;
            }

            var homed = model.RecordsByHome[name];

            if (!homed.Any(record => record.Type == RecordTypes.Result && record.Field(RecordFields.Outcome) == "success"))
            {
                findings.Add(new Finding("use-case-success-missing", $"Use case '{useCase.Id}' has no success result.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }

            if (model.Config.Size == "large"
                && !homed.Any(record => record.Type == RecordTypes.Scenario))
            {
                findings.Add(new Finding("use-case-scenario-missing", $"Use case '{useCase.Id}' has no scenario.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }

            if (model.Completion.TryGetValue(useCase.Id, out var completion) && completion.Stage is "unfulfilled" or "specified")
            {
                findings.Add(new Finding("use-case-unimplemented", $"Use case '{useCase.Id}' has no handler, reaction or job.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }
            else
            {
                CheckUseCaseFolderPresent(model, useCase, findings);
            }
        }

        foreach (var scenario in model.RecordsOfType(RecordTypes.Scenario))
        {
            var resultIds = scenario.Ids(RecordFields.Result);
            var resultId = resultIds.Count > 0 ? resultIds[0] : null;

            if (resultId is null)
            {
                continue;
            }

            if (!model.ById.TryGetValue(resultId, out var result) || result.Type != RecordTypes.Result)
            {
                continue;
            }

            if (!ResultBelongsToScenario(model, scenario, result))
            {
                findings.Add(new Finding("reference-unknown", $"Scenario '{scenario.Id}' ends in '{resultId}' outside its use case.", scenario.File, scenario.Line, SubjectOf(scenario)));
            }
        }

        // A derived generic refusal is enforced by the access pipeline and input
        // validation, never thrown by handler code, so only written refusals count.
        foreach (var result in results.Where(left => !left.Derived && left.Field(RecordFields.Outcome) == "refusal"))
        {
            if (RefusalCode.Of(result) is { } code && !thrown.Contains(code) && !IsComposedFromLiteral(model, code))
            {
                findings.Add(new Finding("refusal-unimplemented", $"Result '{result.Id}' names refusal '{result.Field(RecordFields.Refusal)}', which no code throws.", result.File, result.Line, SubjectOf(result)));
            }
        }

        var provesByClaim = model.Proves
            .GroupBy(link => (link.Scenario, link.Claim))
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var test in model.Tests)
        {
            if (GeneratedCode.IsGeneratedFileName(test.File))
            {
                continue;
            }

            foreach (var claim in test.Claims)
            {
                // Only scenario and rule proofs confirm through the test's steps,
                // messages and effects; a quality requirement, a technical decision,
                // an external system, an integration event, or a provision stands
                // proven by its passing run instead.
                if (!IsBehaviorClaim(claim))
                {
                    continue;
                }

                if (provesByClaim.TryGetValue((test.Name, claim), out var link) && !link.Confirmed)
                {
                    findings.Add(new Finding("proves-unreached", $"Scenario '{test.Name}' claims '{claim}' but carries no step, message or effect that proves it.", test.File, test.Line, claim));
                }

                if (!test.HasNonStatusAssertion
                    && provesByClaim.TryGetValue((test.Name, claim), out var confirmed)
                    && confirmed.Confirmed
                    && IsSuccessScenario(model, claim))
                {
                    findings.Add(new Finding("then-assertion-vague", $"Scenario '{claim}' is proved by test '{test.Name}' but the test asserts only an HTTP status code or a trivial check without asserting a result field, query state, or staged outbox event.", test.File, test.Line, claim));
                }
            }
        }

        ProbeContractChecks.Run(model, findings);
    }

    /// <summary>Whether the claimed record is a scenario ending in a success result.</summary>
    /// <param name="model">The loaded project model that resolves the scenario and its ending result.</param>
    /// <param name="claim">The record identifier the test claims to prove.</param>
    /// <returns>True when the claim is a scenario whose first named result has outcome success; otherwise false.</returns>
    private static bool IsSuccessScenario(ProjectModel model, string claim)
    {
        if (!model.ById.TryGetValue(claim, out var scenario) || scenario.Type != RecordTypes.Scenario)
        {
            return false;
        }

        var resultIds = scenario.Ids(RecordFields.Result);

        return resultIds.Count > 0
            && model.ById.TryGetValue(resultIds[0], out var result)
            && result.Type == RecordTypes.Result
            && result.Field(RecordFields.Outcome) == "success";
    }

    /// <summary>Reports a use case holding scenarios whose Application UseCases folder is missing: its record promises behavior its module folder does not hold. Only a project following LiteSpec's code layout states the folder; a project with its own layout keeps no such folder by design. A use case the completion already reports stays with that finding, so one gap draws one finding.</summary>
    /// <param name="model">The loaded project model that holds every use case record.</param>
    /// <param name="useCase">The use case record whose Application folder is wanted.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCaseFolderPresent(ProjectModel model, Record useCase, List<Finding> findings)
    {
        if (model.Config.Layers.Implementation != LayerPractice.LiteSpec)
        {
            return;
        }

        if (!Identifiers.TrySplit(useCase.Id, out _, out _, out var name)
            || name is null
            || !model.RecordsByHome[name].Any(record => record.Type == RecordTypes.Scenario))
        {
            return;
        }

        var path = PlacementPath.PathOf(useCase);

        if (path.Module is null || path.Name is null)
        {
            return;
        }

        var folder = path.Aggregate is null
            ? Path.Combine("Application", "UseCases", "Module", Naming.Pascal(path.Name))
            : Path.Combine("Application", "UseCases", PlacementPath.ExpectedAggregateFolder(model, path.Module, path.Aggregate), Naming.Pascal(path.Name));

        foreach (var directory in ModuleDirectories(model, path.Module))
        {
            try
            {
                if (Directory.Exists(Path.Combine(directory, folder)))
                {
                    return;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }
        }

        findings.Add(new Finding("use-case-unimplemented", $"Use case '{useCase.Id}' has scenarios but no '{folder.Replace(Path.DirectorySeparatorChar, '/')}/' folder.", useCase.File, useCase.Line, SubjectOf(useCase)));
    }

    /// <summary>The module folders spelling the module: one folder per matching module project, or the matching folder under the single modules project.</summary>
    /// <param name="model">The loaded project model that holds the module roots.</param>
    /// <param name="module">The module name the record states.</param>
    /// <returns>The module folders as written on disk.</returns>
    private static List<string> ModuleDirectories(ProjectModel model, string module)
    {
        var directories = new List<string>();

        foreach (var modules in model.Config.ModulesRoots)
        {
            if (modules.Length == 0 || !Directory.Exists(modules))
            {
                continue;
            }

            if (SourceRoots.IsSingleModulesProject(modules))
            {
                try
                {
                    directories.AddRange(Directory.EnumerateDirectories(modules)
                        .Where(child => PlacementPath.SameName(Path.GetFileName(child), module)));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }
            else if (!SourceRoots.IsContractsProject(modules)
                && SourceRoots.ModuleNameOf(modules) is { } own
                && PlacementPath.SameName(own, module))
            {
                directories.Add(modules);
            }
        }

        return directories;
    }

    /// <summary>
    ///     Whether the scenario ends where it may: a reaction or job scenario in a result of
    ///     the use case its holder runs, any other scenario in a result of its own
    ///     use case, written or derived, both named result/.&lt;use-case&gt;.&lt;name&gt;.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the scenario page and its holder.</param>
    /// <param name="scenario">The scenario record whose ending result is tested.</param>
    /// <param name="result">The result record the scenario names as its ending.</param>
    /// <returns>True when the result belongs to the use case the scenario proves; otherwise false.</returns>
    private static bool ResultBelongsToScenario(ProjectModel model, Record scenario, Record result)
    {
        if (scenario.PageId is not null
            && model.ById.TryGetValue(scenario.PageId, out var page)
            && page.Type is RecordTypes.Reaction or RecordTypes.Job
            && page.EdgeIds(RecordFields.Runs) is { Count: > 0 } runIds
            && runIds[0] is { } runs
            && model.ById.TryGetValue(runs, out var target)
            && target.Type == RecordTypes.UseCase
            && Identifiers.TrySplit(runs, out _, out _, out var operation))
        {
            return Identifiers.TrySplit(result.Id, out _, out var home, out _)
                && home == operation;
        }

        var scenarioHome = Identifiers.TrySplit(scenario.Id, out _, out var left, out _) ? left : null;

        var resultHome = Identifiers.TrySplit(result.Id, out _, out var right, out _) ? right : null;

        return scenarioHome is not null && scenarioHome == resultHome;
    }

    /// <summary>Reports a flow step served by records that no code implements. A step with no servers is owned by the step check, so one defect draws one finding.</summary>
    /// <param name="model">The loaded project model that holds every record and each computed implements link.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunStepUnimplemented(ProjectModel model, List<Finding> findings)
    {
        var implemented = model.Implements.Where(link => link.ProvesImplementation).Select(link => link.To).ToHashSet(StringComparer.Ordinal);
        var serversByStep = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (!RecordTypes.StepServingTypes.Contains(record.Type, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var step in record.Ids(RecordFields.Serves))
            {
                if (!serversByStep.TryGetValue(step, out var servers))
                {
                    servers = [];
                    serversByStep[step] = servers;
                }

                servers.Add(record.Id);
            }
        }

        foreach (var flow in model.RecordsOfType(RecordTypes.Flow))
        {
            foreach (var step in flow.StepIds().Order(StringComparer.Ordinal))
            {
                if (serversByStep.TryGetValue(step, out var servers) && servers.All(server => !implemented.Contains(server)))
                {
                    findings.Add(new Finding("step-implementation-missing", $"Flow step '{step}' is served by use cases, reactions, or jobs that no code implements.", flow.File, flow.Line, step));
                }
            }
        }
    }

    /// <summary>Reports a use case holding scenarios with no passing proof, listing each uncovered scenario identifier in the finding so the proof gap is actionable without opening the records. When no test run was read at all, one summary finding names the missing results instead of one finding per use case.</summary>
    /// <param name="model">The loaded project model that holds every record and each computed proof status.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunUnverified(ProjectModel model, List<Finding> findings)
    {
        var unverified = new List<Record>();

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (!Identifiers.TrySplit(useCase.Id, out _, out _, out var name) || name is null)
            {
                continue;
            }

            if (!model.RecordsByHome[name].Any(record => record.Type == RecordTypes.Scenario))
            {
                continue;
            }

            if (model.Completion.TryGetValue(useCase.Id, out var completion) && completion.Stage != "verified")
            {
                unverified.Add(useCase);
            }
        }

        if (model.TestRun is null)
        {
            if (unverified.Count > 0)
            {
                findings.Add(new Finding(
                    "test-results-missing",
                    $"No test results were found in '{model.Config.TestResultsDir}', so {unverified.Count} use case(s) holding scenarios cannot be shown verified.",
                    ConsumerRoot.ProjectFile(model.Config.Root),
                    1,
                    null));
            }

            return;
        }

        foreach (var useCase in unverified)
        {
            var uncovered = UncoveredScenariosOf(model, useCase);
            var detail = uncovered.Count > 0
                ? $": {string.Join(", ", uncovered)}"
                : "";

            findings.Add(new Finding(
                "use-case-unverified",
                $"Use case '{useCase.Id}' has scenarios with no passing proof{detail}.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));
        }
    }

    /// <summary>The scenarios of one use case that no passing proof covers: the scenarios homed under the use case with no confirmed passing proves link, or with a failing one, in identifier order. When every scenario reads covered but the use case still stands unverified, every homed scenario is listed, so the finding always names the gap it reports.</summary>
    /// <param name="model">The loaded project model that holds every record and each computed proves link.</param>
    /// <param name="useCase">The unverified use case whose scenarios are judged.</param>
    /// <returns>The uncovered scenario identifiers, in identifier order.</returns>
    private static List<string> UncoveredScenariosOf(ProjectModel model, Record useCase)
    {
        if (!Identifiers.TrySplit(useCase.Id, out _, out _, out var name) || name is null)
        {
            return [];
        }

        var scenarios = model.RecordsByHome[name]
            .Where(record => record.Type == RecordTypes.Scenario)
            .Select(record => record.Id)
            .Order(StringComparer.Ordinal)
            .ToList();

        var uncovered = scenarios
            .Where(scenario => !IsCovered(model, scenario))
            .ToList();

        return uncovered.Count > 0 ? uncovered : scenarios;
    }

    /// <summary>Whether one scenario carries a passing proof: a confirmed proves link that passed, and no proves link that failed.</summary>
    /// <param name="model">The loaded project model that holds each computed proves link.</param>
    /// <param name="scenarioId">The scenario identifier under test.</param>
    /// <returns>True when a confirmed passing link covers the scenario and no link failed it; otherwise false.</returns>
    private static bool IsCovered(ProjectModel model, string scenarioId)
    {
        var passing = false;

        foreach (var link in model.Proves.Where(link => string.Equals(link.Claim, scenarioId, StringComparison.Ordinal)))
        {
            if (link.Passing == false)
            {
                return false;
            }

            if (link.Confirmed && link.Passing == true)
            {
                passing = true;
            }
        }

        return passing;
    }

    /// <summary>Reports a test that both passed and failed within the runs read.</summary>
    /// <param name="model">The loaded project model that holds each test, each browser test and the read test runs.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunProofInvalid(ProjectModel model, List<Finding> findings)
    {
        if (model.TestRun is null)
        {
            return;
        }

        var testsByName = new Dictionary<string, CodeScenarioTest>(StringComparer.Ordinal);

        foreach (var candidate in model.Tests)
        {
            testsByName.TryAdd(candidate.Name, candidate);
        }

        var browserTestsByTitle = new Dictionary<string, CodeBrowserTest>(StringComparer.Ordinal);

        foreach (var candidate in model.BrowserTests)
        {
            browserTestsByTitle.TryAdd(candidate.Title, candidate);
        }

        foreach (var name in model.TestRun.Flaky.Order(StringComparer.Ordinal))
        {
            testsByName.TryGetValue(name, out var test);

            if (test is not null)
            {
                var subject = test.Claims
                    .Where(claim => model.ById.ContainsKey(claim))
                    .Order(StringComparer.Ordinal)
                    .FirstOrDefault();

                findings.Add(new Finding("proof-invalid", $"Test '{name}' passed and failed within the runs read.", test.File, test.Line, subject));
                continue;
            }

            browserTestsByTitle.TryGetValue(name, out var browser);

            if (browser is not null)
            {
                var subject = browser.Proves
                    .Where(claim => model.ById.ContainsKey(claim))
                    .Order(StringComparer.Ordinal)
                    .FirstOrDefault();

                findings.Add(new Finding("proof-invalid", $"Test '{name}' passed and failed within the runs read.", browser.File, browser.Line, subject));
            }
        }
    }
}

using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>
///     Contract-to-Primitive verification checks: ensures calculations are proved by <c>[Theorem]</c> or
///     PCG64 <c>[Property]</c>, concurrency rules and <c>competesWith</c> scenarios use
///     <c>IsolationMode.ClonedDatabase</c> with <c>Verify.RaceAsync</c>, and stateful aggregate invariants
///     are proved by <c>[Property]</c> or <c>[Simulation]</c> rather than single example tests.
/// </summary>
internal static class PrimitiveFitChecks
{
    /// <summary>Minimum generated property cases required to satisfy a calculation contract.</summary>
    private const int MinimumCalculationPropertyRuns = 100;

    /// <summary>Runs the Contract-to-Primitive verification checks over all claimed tests.</summary>
    /// <param name="model">The loaded project model holding records, scanned tests, and execution reports.</param>
    /// <param name="findings">The list receiving any raised findings.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (model.Tests.Count == 0)
        {
            return;
        }

        var testsByClaim = new Dictionary<string, List<CodeScenarioTest>>(StringComparer.Ordinal);
        foreach (var test in model.Tests)
        {
            foreach (var rawClaim in test.Claims)
            {
                var claim = Identifiers.TrySplitFacet(rawClaim, MarkVerb.Proves, out var bare, out _) ? bare : rawClaim;
                if (!testsByClaim.TryGetValue(claim, out var list))
                {
                    list = [];
                    testsByClaim[claim] = list;
                }

                list.Add(test);
            }
        }

        var statefulAggregates = CollectStatefulAggregates(model);

        foreach (var rule in model.RecordsOfType(RecordTypes.Rule))
        {
            if (!testsByClaim.TryGetValue(rule.Id, out var claimingTests) || claimingTests.Count == 0)
            {
                continue;
            }

            var kind = rule.Field(RecordFields.Kind);
            if (string.Equals(kind, "calculation", StringComparison.Ordinal))
            {
                CheckCalculationRule(model, rule, claimingTests, findings);
            }
            else if (kind is "atomicity" or "reservation")
            {
                CheckConcurrencyTarget(model, rule, claimingTests, findings);
            }
            else if (string.Equals(kind, "invariant", StringComparison.Ordinal)
                && GovernsStatefulAggregate(rule, statefulAggregates))
            {
                CheckStatefulInvariantRule(model, rule, claimingTests, findings);
            }
        }

        foreach (var scenario in model.RecordsOfType(RecordTypes.Scenario))
        {
            if (scenario.Ids(RecordFields.CompetesWith).Count == 0)
            {
                continue;
            }

            if (!testsByClaim.TryGetValue(scenario.Id, out var claimingTests) || claimingTests.Count == 0)
            {
                continue;
            }

            CheckConcurrencyTarget(model, scenario, claimingTests, findings);
        }
    }

    /// <summary>Verifies that a claimed calculation rule has a formal <c>[Theorem]</c>, a PCG64 <c>[Property]</c>, or a scenario examples table.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="rule">The calculation rule record.</param>
    /// <param name="claimingTests">Tests claiming to prove this rule.</param>
    /// <param name="findings">The findings collection.</param>
    private static void CheckCalculationRule(
        ProjectModel model,
        Record rule,
        List<CodeScenarioTest> claimingTests,
        List<Finding> findings)
    {
        var satisfied = claimingTests.Any(test =>
        {
            var (kind, _, runs) = EffectiveMetadata(model, test);
            return string.Equals(kind, "Theorem", StringComparison.Ordinal)
                || (string.Equals(kind, "Property", StringComparison.Ordinal) && runs >= MinimumCalculationPropertyRuns);
        });

        if (satisfied || HasSyncedExamplesTable(model, rule))
        {
            return;
        }

        findings.Add(new Finding(
            "calculation-proof-weak",
            $"Calculation rule '{rule.Id}' is claimed only by example [Test] method(s); prove it with a Z3 [Theorem] or PCG64 [Property] (Cases >= {MinimumCalculationPropertyRuns}).",
            rule.File,
            rule.Line,
            SubjectOf(rule)));
    }

    /// <summary>Verifies that a claimed concurrency rule or <c>competesWith</c> scenario uses <c>IsolationMode.ClonedDatabase</c> and <c>Verify.RaceAsync</c>.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="record">The atomicity/reservation rule or competing scenario record.</param>
    /// <param name="claimingTests">Tests claiming to prove this contract.</param>
    /// <param name="findings">The findings collection.</param>
    private static void CheckConcurrencyTarget(
        ProjectModel model,
        Record record,
        List<CodeScenarioTest> claimingTests,
        List<Finding> findings)
    {
        var hasRealRace = claimingTests.Any(test =>
        {
            var (_, isolation, _) = EffectiveMetadata(model, test);
            return test.UsesVerifyRace
                && string.Equals(isolation, "ClonedDatabase", StringComparison.Ordinal);
        });

        if (hasRealRace)
        {
            return;
        }

        findings.Add(new Finding(
            "concurrency-proof-sequential",
            $"Concurrency contract '{record.Id}' is claimed without IsolationMode.ClonedDatabase and Verify.RaceAsync.",
            record.File,
            record.Line,
            SubjectOf(record)));
    }

    /// <summary>Verifies that a claimed stateful aggregate invariant rule is proved by at least one <c>[Property]</c> or <c>[Simulation]</c>.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="rule">The invariant rule record.</param>
    /// <param name="claimingTests">Tests claiming to prove this rule.</param>
    /// <param name="findings">The findings collection.</param>
    private static void CheckStatefulInvariantRule(
        ProjectModel model,
        Record rule,
        List<CodeScenarioTest> claimingTests,
        List<Finding> findings)
    {
        var hasUniversalProof = claimingTests.Any(test =>
        {
            var (kind, _, _) = EffectiveMetadata(model, test);
            return kind is "Property" or "Simulation" or "Theorem";
        });

        if (hasUniversalProof)
        {
            return;
        }

        findings.Add(new Finding(
            "invariant-proof-example-only",
            $"Stateful invariant rule '{rule.Id}' is claimed only by example [Test] method(s); prove it with a PCG64 [Property] or StateMachine<TState> [Simulation].",
            rule.File,
            rule.Line,
            SubjectOf(rule)));
    }

    /// <summary>Resolves effective verification metadata, preferring runtime LiteVerify JSON report entries when available.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="test">The scanned test metadata.</param>
    /// <returns>The effective kind, isolation mode, and run count.</returns>
    private static (string Kind, string IsolationMode, int Runs) EffectiveMetadata(ProjectModel model, CodeScenarioTest test)
    {
        if (model.TestRun is not null
            && model.TestRun.LiteVerifyByMethod.TryGetValue(test.Name, out var report))
        {
            var kind = report.Kind.Length > 0 ? report.Kind : test.VerificationKind;
            var isolation = report.IsolationMode.Length > 0 ? report.IsolationMode : test.IsolationMode;
            var runs = report.Runs > 0 ? report.Runs : test.DeclaredRuns;
            return (kind, isolation, runs);
        }

        return (test.VerificationKind, test.IsolationMode, test.DeclaredRuns);
    }

    /// <summary>Collects aggregate record identifiers that declare lifecycle states.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <returns>Aggregate IDs declaring a non-empty <c>states</c> list directly or on a part.</returns>
    private static HashSet<string> CollectStatefulAggregates(ProjectModel model)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
        {
            if (aggregate.Raw.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (aggregate.Raw.TryGetProperty("states", out var rootStates)
                && rootStates.ValueKind == JsonValueKind.Array
                && rootStates.GetArrayLength() > 0)
            {
                result.Add(aggregate.Id);
                continue;
            }

            if (aggregate.Raw.TryGetProperty("parts", out var parts)
                && parts.ValueKind == JsonValueKind.Array)
            {
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.ValueKind == JsonValueKind.Object
                        && part.TryGetProperty("states", out var partStates)
                        && partStates.ValueKind == JsonValueKind.Array
                        && partStates.GetArrayLength() > 0)
                    {
                        result.Add(aggregate.Id);
                        break;
                    }
                }
            }
        }

        return result;
    }

    /// <summary>Determines whether <paramref name="rule" /> governs at least one stateful aggregate.</summary>
    /// <param name="rule">The rule record.</param>
    /// <param name="statefulAggregates">Stateful aggregate identifiers.</param>
    /// <returns>True when any governed target is a stateful aggregate.</returns>
    private static bool GovernsStatefulAggregate(Record rule, HashSet<string> statefulAggregates) =>
        rule.Ids(RecordFields.Governs).Any(id => statefulAggregates.Contains(id));

    /// <summary>Determines whether any scenario belonging to a use case governed by <paramref name="rule" /> declares an examples table.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="rule">The calculation rule record.</param>
    /// <returns>True when a governed scenario carries a non-empty examples array.</returns>
    private static bool HasSyncedExamplesTable(ProjectModel model, Record rule)
    {
        foreach (var target in rule.Ids(RecordFields.Governs))
        {
            if (!model.ById.TryGetValue(target, out var governed) || governed.Type != RecordTypes.UseCase)
            {
                continue;
            }

            if (!Identifiers.TrySplit(governed.Id, out _, out _, out var home) || home is null)
            {
                continue;
            }

            foreach (var scenario in model.RecordsByHome[home].Where(r => r.Type == RecordTypes.Scenario))
            {
                if (scenario.Raw.ValueKind == JsonValueKind.Object
                    && scenario.Raw.TryGetProperty(RecordFields.Examples, out var examples)
                    && examples.ValueKind == JsonValueKind.Array
                    && examples.GetArrayLength() > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

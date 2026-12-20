using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>
/// Proves the consumer pass inside <c>litespec check</c> against the fixture
/// consumer, asserting the expected diagnostics. Each test owns its own folder
/// because tests run in parallel.
/// </summary>
public sealed class ConsumerValidatorTests
{
    /// <summary>One <c>check</c> finding line: its path, line, level, code and message.</summary>
    internal static readonly Regex FindingLine = new(
        @"^(?<path>.+?):(?<line>\d+) \[(?<level>G|S|R)( unchanged)?\] \[(?<code>[a-z0-9-]+)\] (?<message>.*)$",
        RegexOptions.Compiled);

    /// <summary>
    ///     The finding codes the consumer pass reports: the project, page, glossary and
    ///     frontend codes, the record code it shares with the model pass, and the
    ///     controlled UI codes it carries in.
    /// </summary>
    internal static readonly HashSet<string> ConsumerCodes = new(StringComparer.Ordinal)
    {
        "project-invalid", "project-path-invalid", "release-drift", "stack-invalid", "extension-invalid",
        "stage-deferral-invalid", "page-invalid", "page-section-missing", "page-heading-invalid",
        "page-example-invalid", "glossary-invalid", "frontend-invalid", "record-invalid",
        "ui-frontend-invalid", "ui-design-contract-invalid",
        "ui-stylesheet-invalid", "ui-import-invalid", "ui-dependency-invalid",
        "ui-catalog-invalid", "ui-route-suite-missing",
    };

    /// <summary>The consumer pass finding lines of one <c>check</c> run.</summary>
    /// <param name="result">The completed check run.</param>
    /// <returns>The finding lines the consumer pass reports.</returns>
    internal static List<string> Problems(CliResult result)
    {
        var problems = new List<string>();

        foreach (var line in result.Output.Split('\n'))
        {
            var match = FindingLine.Match(line.TrimEnd('\r'));

            if (!match.Success || !ConsumerCodes.Contains(match.Groups["code"].Value))
            {
                continue;
            }

            // record-invalid is shared: the model pass phrases its own record
            // findings as "Record '...'", so only the schema messages belong here.
            if (match.Groups["code"].Value == "record-invalid"
                && IsModelRecordMessage(match.Groups["message"].Value))
            {
                continue;
            }

            problems.Add(match.Value);
        }

        return problems;
    }

    /// <summary>Whether a record-invalid message is phrased by the model pass.</summary>
    /// <param name="message">The finding message to judge.</param>
    /// <returns>True when the message opens with a model record subject.</returns>
    internal static bool IsModelRecordMessage(string message) =>
        message.StartsWith("Record '", StringComparison.Ordinal)
        || message.StartsWith("Screen '", StringComparison.Ordinal)
        || message.StartsWith("Term '", StringComparison.Ordinal)
        || message.StartsWith("Exception '", StringComparison.Ordinal);

    /// <summary>Asserts a clean consumer pass: no consumer problem. The exit code belongs to the whole check, so it is not asserted here.</summary>
    /// <param name="result">The completed check run.</param>
    internal static void AssertClean(CliResult result)
    {
        var problems = Problems(result);
        Assert.True(problems.Count == 0, result.Output);
    }

    /// <summary>Asserts a failing run: exit 1 with some consumer problem carrying the expectation. Blocking findings fail the run, so the exit follows.</summary>
    /// <param name="result">The completed check run.</param>
    /// <param name="expected">The text one problem line must contain.</param>
    internal static void AssertProblem(CliResult result, string expected)
    {
        var problems = Problems(result);
        Assert.Equal(1, result.Status);
        Assert.Contains(problems, problem => problem.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>Asserts a review consumer problem: listed by <c>check --review</c> with exit zero, absent from <c>check</c>.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    /// <param name="expected">The text one problem line must contain.</param>
    internal static void AssertReview(string root, string expected)
    {
        var reviewed = RunReview(root);
        Assert.Equal(0, reviewed.Status);
        var listed = Problems(reviewed);
        Assert.Contains(listed, problem => problem.Contains(expected, StringComparison.Ordinal));
        Assert.All(Problems(RunConsumer(root)), problem => Assert.DoesNotContain(expected, problem));
    }

    /// <summary>Asserts no consumer problem names the diagnostic.</summary>
    /// <param name="result">The completed check run.</param>
    /// <param name="absent">The diagnostic text no problem line may contain.</param>
    internal static void AssertAbsent(CliResult result, string absent)
    {
        var problems = Problems(result);
        Assert.All(problems, problem => Assert.DoesNotContain(absent, problem));
    }

    internal static CliResult RunConsumer(string root, params string[] extra)
    {
        string[] args = ["check", "--root", root, ..extra];
        return TestCli.Run(args);
    }

    internal static CliResult RunReview(string root, params string[] extra)
    {
        string[] args = ["check", "--review", "--root", root, ..extra];
        return TestCli.Run(args);
    }

    internal static CliResult RunConsumer(string root, TempFolder home, params string[] extra)
    {
        string[] args = ["check", "--root", root, ..extra];
        return TestCli.Run(args, environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
    }

    internal static JsonObject PathsOf(JsonObject project) => (JsonObject)project["paths"]!;

    /// <summary>The fixture use case carrying each access shape under test.</summary>
    internal const string AccessUseCasePath = ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml";

    /// <summary>The access block of the fixture use case as written.</summary>
    internal const string BaseAccess = """"access":{"grant":"permission/cancel-order","tenant":"own"}"""";

    /// <summary>The inputs array of the fixture use case as written.</summary>
    internal const string BaseInput = """"inputs":[{"name":"orderId","meaning":"The order the customer cancels.","type":"id","identifies":"aggregate/orders.order-claim","required":true,"origin":"caller","classification":"internal"}]"""";

    /// <summary>The fixture use case as written, with its access block and input array replaced per case.</summary>
    internal const string BaseUseCase = """{"type":"use-case","id":"use-case/orders.cancel-order","title":"Cancel order","kind":"command","summary":"A customer cancels an order claim before shipment.","access":{"grant":"permission/cancel-order","tenant":"own"},"via":["entry-point/web"],"http":{"method":"POST","route":"/orders/{orderId}/cancel"},"inputs":[{"name":"orderId","meaning":"The order the customer cancels.","type":"id","identifies":"aggregate/orders.order-claim","required":true,"origin":"caller","classification":"internal"}],"writes":["aggregate/orders.order-claim"],"idempotency":{"mode":"key","key":"{orderId}","scope":"tenant","replay":"returns-first-result"},"audit":{"level":"required","category":"monetary-action","targetKind":"aggregate/orders.order-claim","target":"orderId"},"raises":["domain-event/order-claim.order-canceled"],"fulfills":["requirement/pricing.flat-fee"],"steps":[{"statement":"The customer sends the order identifier.","cites":["aggregate/orders.order-claim"]},{"statement":"Orders checks the cancel rule against the shipment.","cites":["rule/order-claim.cancel-before-shipment-only"]},{"statement":"Orders refuses the cancel with `orders.cancel-refused` when the shipment already left.","cites":["result/cancel-order.cancel-refused","rule/order-claim.cancel-before-shipment-only"]},{"statement":"Orders cancels the claim and raises the canceled event.","cites":["result/cancel-order.order-canceled","domain-event/order-claim.order-canceled","aggregate/orders.order-claim"]}],"results":[{"id":"result/cancel-order.order-canceled","title":"Order canceled","outcome":"success","meaning":"The order claim was canceled."},{"id":"result/cancel-order.cancel-refused","title":"Cancel refused","outcome":"refusal","refusal":"refusal/orders.cancel-refused","message":"The shipment already left, so the cancel is refused."}]}""";

    /// <summary>The fixture use case with its access block replaced, and its inputs array replaced when one is given.</summary>
    /// <param name="access">The access block JSON with its property name.</param>
    /// <param name="input">The inputs array JSON with its property name, or null to keep the fixture inputs.</param>
    /// <returns>The use case fields JSON carrying the access block.</returns>
    internal static string UseCaseWith(string access, string? input = null)
    {
        var fields = BaseUseCase.Replace(BaseAccess, access, StringComparison.Ordinal);

        return input is null ? fields : fields.Replace(BaseInput, input, StringComparison.Ordinal);
    }

    internal const string GlossaryFile = ".litespec/glossary.yaml";

    /// <summary>Appends a scenario entry ending in the result id to the use case page.</summary>
    /// <param name="meta">The use-case page fields to append the scenario to.</param>
    /// <param name="result">The result id the appended scenario ends in.</param>
    internal static void ScenarioResult(JsonObject meta, string result)
    {
        var entry = (JsonObject)ConsumerFixture.Meta("""{"id":"scenario/cancel-order.canceling-after-shipment-is-refused","title":"Canceling After Shipment Is Refused","given":"The shipment already left the shop.","when":"The customer asks to cancel the claim.","then":"The cancel is refused.","result":"result/cancel-order.forbidden"}""");
        entry["result"] = result;
        ((JsonArray)(meta["scenarios"] ??= new JsonArray())).Add(entry);
    }

    /// <summary>Turns the pricing requirement into a quality requirement missing the named fields.</summary>
    /// <param name="meta">The requirement record fields to mutate.</param>
    /// <param name="missing">The scenario fields to omit from the record.</param>
    internal static void QualityRecord(JsonObject meta, string[] missing)
    {
        var record = meta;
        record["kind"] = "quality";
        record.Remove("values");
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["stimulus"] = "Ten thousand shoppers check out in the last hour of the sale.",
            ["environment"] = "Normal operation, one application instance down.",
            ["response"] = "Each order is stored and acknowledged.",
            ["measure"] = "Share of orders acknowledged within two seconds: at least 99 percent.",
        };

        foreach (var (name, value) in fields)
        {
            if (!missing.Contains(name, StringComparer.Ordinal))
            {
                record[name] = value;
            }
        }
    }

    internal const string BriefPage = ".litespec/product.yaml";

    internal const string RequirementPage = ".litespec/intent/problems/slow-delivery/features/pricing/pricing.yaml";

    internal const string RequirementExplanation = ".litespec/intent/problems/slow-delivery/features/pricing/pricing.md";

    internal const string DecisionPage = ".litespec/intent/decisions/0001-launch/0001-launch.yaml";

    internal const string DecisionExplanation = ".litespec/intent/decisions/0001-launch/0001-launch.md";

    internal const string ActorPage = ".litespec/intent/actors/customer/customer.yaml";

    internal const string TutorialPage = ".litespec/implementation/first-run.md";

    internal const string HowToPage = ".litespec/implementation/add-a-pack.md";

    internal const string CommandPage = ".litespec/implementation/fixture-up.md";

    internal const string ReferencePage = ".litespec/implementation/ports.md";

    internal const string ConfigurationPage = ".litespec/implementation/configuration.md";

    internal const string UseCasePage = ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml";

    internal const string RulePage = ".litespec/behavior/modules/orders/aggregates/order-claims/rules/cancel-before-shipment-only/cancel-before-shipment-only.yaml";

    internal const string RuleExplanation = ".litespec/behavior/modules/orders/aggregates/order-claims/rules/cancel-before-shipment-only/cancel-before-shipment-only.md";

    internal const string AggregateExplanation = ".litespec/behavior/modules/orders/aggregates/order-claims/aggregate.md";

    internal const string ModuleExplanation = ".litespec/behavior/modules/orders/module.md";

    internal static string ReplaceFirst(string raw, string oldValue, string newValue)
    {
        var index = raw.IndexOf(oldValue, StringComparison.Ordinal);
        return string.Concat(raw.AsSpan(0, index), newValue, raw.AsSpan(index + oldValue.Length));
    }

    internal static string WithoutSection(string raw, string name)
    {
        return ReplaceFirst(raw, $"## {name}", "## Notes");
    }

    /// <summary>Makes the page a query with an immediate output group.</summary>
    /// <param name="meta">The page record fields to mutate.</param>
    internal static void AsQuery(JsonObject meta)
    {
        meta["kind"] = "query";
        meta["outputs"] = ConsumerFixture.Meta("""{"include":{"rows":{"fields":[{"name":"claims","meaning":"One row per order claim."}],"classification":"internal","reads":["aggregate/orders.order-claim"],"freshness":{"mode":"immediate"}}}}""");
    }

    /// <summary>Drops every refusal result from the page's records, leaving successes.</summary>
    /// <param name="meta">The page record fields to mutate.</param>
    internal static void DropRefusals(JsonObject meta)
    {
        if (meta["results"] is not JsonArray records)
        {
            return;
        }

        for (var index = records.Count - 1; index >= 0; index--)
        {
            if (records[index] is JsonObject entry
                && (string?)entry["outcome"] == "refusal")
            {
                records.RemoveAt(index);
            }
        }
    }

    internal static TempFolder HomeWithDotnetScopedExtension() =>
        ConsumerFixture.CreateHome(manifest =>
        {
            var extensions = (JsonObject)manifest["extensions"]!;
            extensions["fixture-scoped"] = new JsonObject { ["path"] = "docs/packs/dotnet/fixture.md" };
        });

    internal static TempFolder HomeRequiringDotnetForSvelte() =>
        ConsumerFixture.CreateHome(manifest =>
        {
            var svelte = (JsonObject)((JsonObject)manifest["stacks"]!)["svelte"]!;
            svelte["requires"] = new JsonArray("dotnet");
        });

    internal static TempFolder HomePairingSvelteWith(params string[] backends) =>
        ConsumerFixture.CreateHome(manifest =>
        {
            var svelte = (JsonObject)((JsonObject)manifest["stacks"]!)["svelte"]!;
            var pairs = new JsonArray();
            foreach (var backend in backends)
            {
                pairs.Add(backend);
            }

            svelte["pairsWith"] = pairs;
        });

    /// <summary>Fixture validates as written.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "fixture validates as written")]
    public void FixtureValidatesAsWritten()
    {
        using var folder = ConsumerFixture.Create();
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Size outside the allowed sizes.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "size outside the allowed sizes")]
    public void SizeOutsideTheAllowedSizes()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["size"] = "colossal");
        AssertProblem(RunConsumer(folder.Path), "/size");
    }

    /// <summary>Selected extensions outside its array form.</summary>
    /// <proves>litespec/core/scope#record-selected-extensions</proves>
    [Fact(DisplayName = "selected extensions outside its array form")]
    public void SelectedExtensionsOutsideItsArrayForm()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["selectedExtensions"] = "outbox");
        AssertProblem(RunConsumer(folder.Path), "/selectedExtensions");
    }

    /// <summary>Reviewed version behind the installed release.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "reviewed version behind the installed release")]
    public void ReviewedVersionBehindTheInstalledRelease()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["reviewedLiteSpecVersion"] = "0.0.0");
        var result = RunConsumer(folder.Path);
        AssertProblem(result, "does not match the installed LiteSpec tool release");
        AssertProblem(result, "dotnet tool update LiteSpec.Cli --version 0.0.0");
    }

    /// <summary>A dev-feed build of the installed release validates and is not drift.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "reviewed dev-feed build of the installed release")]
    public void ReviewedDevFeedBuildOfTheInstalledRelease()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["reviewedLiteSpecVersion"] = ConsumerFixture.ManifestVersion + "-dev.20261125215523");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Known extension with its criterion.</summary>
    /// <proves>litespec/core/scope#record-selected-extensions</proves>
    [Fact(DisplayName = "known extension with its criterion")]
    public void KnownExtensionWithItsCriterion()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["selectedExtensions"] = new JsonArray(
                new JsonObject
                {
                    ["id"] = ConsumerFixture.KnownExtension,
                    ["criterion"] = "The suite needs one.",
                });
        });
        AssertClean(RunConsumer(folder.Path));
    }
}

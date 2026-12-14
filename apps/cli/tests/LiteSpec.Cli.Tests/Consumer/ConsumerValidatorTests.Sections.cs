using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Consumer validator cases for the required sections of each page style.</summary>
public sealed partial class ConsumerValidatorTests
{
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
}

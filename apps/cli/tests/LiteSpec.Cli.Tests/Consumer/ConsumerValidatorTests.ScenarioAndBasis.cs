using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Consumer validator cases for quality scenarios and decision bases.</summary>
public sealed partial class ConsumerValidatorTests
{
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
}

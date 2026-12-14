using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Consumer validator cases for the allowed shapes of records on a parent page.</summary>
public sealed partial class ConsumerValidatorTests
{
    /// <summary>Appends a scenario entry ending in the result id to the use case page.</summary>
    /// <param name="meta">The use-case page fields to append the scenario to.</param>
    /// <param name="result">The result id the appended scenario ends in.</param>
    internal static void ScenarioResult(JsonObject meta, string result)
    {
        var entry = (JsonObject)ConsumerFixture.Meta("""{"id":"scenario/cancel-order.canceling-after-shipment-is-refused","title":"Canceling After Shipment Is Refused","given":"The shipment already left the shop.","when":"The customer asks to cancel the claim.","then":"The cancel is refused.","result":"result/cancel-order.forbidden"}""");
        entry["result"] = result;
        ((JsonArray)(meta["scenarios"] ??= new JsonArray())).Add(entry);
    }
}

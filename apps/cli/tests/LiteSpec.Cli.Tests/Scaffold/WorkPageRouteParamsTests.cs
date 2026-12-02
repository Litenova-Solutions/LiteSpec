using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Scaffold.Screens;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves a WorkPage starting route reads its route parameters through the query options and the load file.</summary>
public sealed class WorkPageRouteParamsTests
{
    /// <summary>A decision screen on a parameterized route threads the address parameter through the query options and the load.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WorkPageThreadsItsRouteParametersThroughTheQuery()
    {
        using var temp = TestCli.Temp("work-params");
        var model = OrderModel(temp.Path);
        var screen = model.ById["screen/test-app.order-decision"];

        var slots = WorkPageStartingRoute.WorkStartingSlots.From(screen, model);
        var svelte = WorkPageStartingRoute.RenderPage(slots);
        var load = WorkPageStartingRoute.RenderLoad(slots);

        Assert.Contains("import { page } from \"$app/state\";", svelte, StringComparison.Ordinal);
        Assert.Contains("readOrderQueryOptions({ orderId: data.orderId })", svelte, StringComparison.Ordinal);
        Assert.Contains("const orderId = params.orderId ?? \"\";", load, StringComparison.Ordinal);
        Assert.Contains("readOrderQueryOptions({ orderId })", load, StringComparison.Ordinal);
        Assert.Contains("return { orderId };", load, StringComparison.Ordinal);
    }

    /// <summary>One project model holding the entry point, the order query, and the decision screen.</summary>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The model with the order records.</returns>
    static ProjectModel OrderModel(string root)
    {
        if (!File.Exists(Path.Combine(root, ".litespec/project.yaml")))
        {
            Directory.CreateDirectory(Path.Combine(root, ".litespec"));
            File.WriteAllText(
                Path.Combine(root, ".litespec/project.yaml"),
                """
                {
                  "owners": ["test-team"],
                  "frontends": [
                      { "name": "web", "path": "apps/web", "platform": "svelte" }
                    ], "paths": {
                  }
                }
                """);
        }

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(
            "entry-point",
            "entry-point/test-app",
            """{"kind":"browser","languages":["en"]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-order",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"outputs":{"order":{"name":"order","items":{"fields":[{"name":"orderId"},{"name":"reader"}]},"unique":["orderId"]}}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.approve-order",
            """{"kind":"command","via":["entry-point/test-app"]}""",
            root));
        model.Records.Add(SpecialScreen(
            "screen/test-app.order-decision",
            "/orders/{orderId}/decision",
            "WorkPage",
            """{"query":"use-case/test.read-order","context":{"fields":["reader"]},"decision":[{"name":"Approve","offers":["use-case/test.approve-order"]}]}""",
            ["use-case/test.approve-order"],
            ["screen/test-app.order-record"],
            root));
        model.Records.Add(SpecialScreen(
            "screen/test-app.order-record",
            "/orders/{orderId}",
            "RecordPage",
            """{"query":"use-case/test.read-order"}""",
            ["use-case/test.approve-order"],
            [],
            root));

        return model;
    }

    /// <summary>One screen record with the slots the starting route reads.</summary>
    /// <param name="id">The screen record id.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="pageType">The page type the screen follows.</param>
    /// <param name="slotsJson">The slots object.</param>
    /// <param name="offers">The offered use cases.</param>
    /// <param name="leadsTo">The screens the screen leads to.</param>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The screen record.</returns>
    static Record SpecialScreen(
        string id,
        string route,
        string pageType,
        string slotsJson,
        IReadOnlyList<string> offers,
        IReadOnlyList<string> leadsTo,
        string root) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = id,
            File = "screen.md",
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/test-app\",\"route\":" + JsonSerializer.Serialize(route)
                + ",\"offers\":" + JsonSerializer.Serialize(offers)
                + ",\"serves\":[],\"leadsTo\":" + JsonSerializer.Serialize(leadsTo)
                + ",\"job\":\"The reader decides the order.\""
                + ",\"pageType\":" + JsonSerializer.Serialize(pageType)
                + ",\"slots\":" + slotsJson
                + ",\"states\":[{\"name\":\"Ready\",\"shows\":\"The screen shows its ready state.\"}]}"),
        };

    /// <summary>One record with parsed raw fields.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="fields">The raw record fields.</param>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The record.</returns>
    static Record Rec(string type, string id, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = Path.Combine(root, $"{type}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}

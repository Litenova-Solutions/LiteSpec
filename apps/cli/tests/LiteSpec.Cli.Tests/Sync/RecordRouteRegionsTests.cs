using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> renders every region a record screen fills from its slots.</summary>
public sealed partial class RecordRouteRegionsTests
{
    /// <summary>A record screen with commands, sections, a document and an aside renders each region with dictionary labels and no string literal titles.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordWithRegionsRendersEachRegionFromTheDictionary()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        var screen = model.ById["screen/test-app.order-record"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains("screen.commands.approveOrder", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.commands.refundOrder", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.sections.order.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.sections.order.placedOn", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.sections.order.note", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.document.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.document.openLabel", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("document={record?.invoice ? {", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("  } : undefined}\n", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("}} : undefined}}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.aside.audit.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.aside.audit.note", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("value: record?.placedOn, as: \"date\"", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("value: record?.note }", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("record?.invoice ?", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("href: record.invoice,", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains(": undefined", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("\"#\"", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("title: \"", rendered.Svelte, StringComparison.Ordinal);
        AssertNoPrefixCollision(CollectKeys(rendered.Svelte));
    }

    /// <summary>A command offered by a leads-to screen renders a link, and one whose inputs the route supplies renders an in-place run that refetches the query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LinkedCommandRendersHrefAndSuppliedCommandRendersOnSelect()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        var screen = model.ById["screen/test-app.order-record"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains(
            "{ label: screen.commands.approveOrder, href: `/orders/${page.params.orderId}/review` }",
            rendered.Svelte,
            StringComparison.Ordinal);
        Assert.Contains(
            "{ label: screen.commands.refundOrder, onSelect: () => void refundOrderCommand({ order: data.orderId }).then(() => order.refetch()) }",
            rendered.Svelte,
            StringComparison.Ordinal);
    }

    /// <summary>A command neither linked nor supplied fails loudly naming the screen and the command.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnwiredCommandFailsLoudNamingScreenAndCommand()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        var screen = model.ById["screen/test-app.order-cancel"];

        var failure = Assert.Throws<InvalidOperationException>(() => RecordSlots.From(screen, model));

        Assert.Contains("screen/test-app.order-cancel", failure.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/test.cancel-order", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A record screen with modes, tabs and lines renders the active mode from the state, the address-backed tabs and the mapped line rows.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordWithModesTabsAndLinesRendersEachRegion()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        var screen = model.ById["screen/test-app.order-detail"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains("screen.modes[\"Submitted\"].label", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.modes[\"Submitted\"].approveOrder", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("activeMode={record?.state?.label}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.tabs[\"overview\"].label", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("`/orders/${page.params.orderId}?tab=overview`", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("activeTab={page.url.searchParams.get(\"tab\") ?? undefined}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.tabs[\"overview\"].order.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.lines.receiptLines.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.lines.receiptLines.columns.description", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("value: item.spentOn, as: \"date\"", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("import { page } from \"$app/state\";", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("title: \"", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A section field drawing through a product cell component renders its import, its record snippet and the cell prop.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SectionCellFieldRendersImportSnippetAndCellProp()
    {
        using var temp = TestCli.Temp("record-cell");
        var model = RegionModel(temp.Path);
        var screen = model.ById["screen/test-app.order-flags"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains("NoteMark,", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("from \"#lib/modules/test/index.ts\";", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("{#snippet NoteMarkCell()}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("<NoteMark record={record} />", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("{ key: \"note\", label: screen.sections.order.note, value: record?.note, cell: NoteMarkCell }", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("as: \"cell:NoteMark\"", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A lines column drawing through a product cell component fails loudly naming the screen and the slot.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LinesCellColumnFailsLoudNamingScreenAndSlot()
    {
        using var temp = TestCli.Temp("record-cell-lines");
        var model = RegionModel(temp.Path);
        model.Records.Add(RegionScreen(
            "screen/test-app.order-lines-cell",
            "/orders/{orderId}/cells",
            [],
            ["use-case/test.read-order"],
            """{"query":"use-case/test.read-order","title":"orderId","lines":[{"field":"receiptLines","columns":[{"field":"description","as":"cell:NoteMark"}]}]}""",
            temp.Path));

        var screen = model.ById["screen/test-app.order-lines-cell"];

        var failure = Assert.Throws<InvalidOperationException>(() => RecordSlots.From(screen, model));

        Assert.Contains("screen/test-app.order-lines-cell", failure.Message, StringComparison.Ordinal);
        Assert.Contains("'lines'", failure.Message, StringComparison.Ordinal);
        Assert.Contains("NoteMark", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A record screen with metrics, exports and a line row target calls each beside query and links each row to the opened screen route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordWithMetricsExportsAndLineLinksRendersEachRegion()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-invoice",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"invoiceId","type":"id","origin":"caller"}],"outputs":[{"name":"invoiceId"},{"name":"customer"},{"name":"copies","type":"list","items":{"fields":[{"name":"copyId"},{"name":"state"}]}}]}""",
            temp.Path));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.count-lines",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"customer","type":"id","origin":"caller"}],"outputs":[{"name":"count"}]}""",
            temp.Path));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.count-address",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"invoiceId","type":"id","origin":"caller"}],"outputs":[{"name":"total"}]}""",
            temp.Path));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-receipt",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"customer","type":"id","origin":"caller"}],"outputs":[{"name":"receipt"}]}""",
            temp.Path));
        model.Records.Add(RegionScreen(
            "screen/test-app.receipt-copy",
            "/copies/{copyId}",
            [],
            ["use-case/test.read-invoice"],
            """{"query":"use-case/test.read-invoice","title":"invoiceId"}""",
            temp.Path));
        model.Records.Add(RegionScreen(
            "screen/test-app.invoice-full",
            "/invoices/{invoiceId}",
            [],
            ["use-case/test.read-invoice", "use-case/test.count-lines", "use-case/test.count-address", "use-case/test.read-receipt"],
            """{"query":"use-case/test.read-invoice","title":"invoiceId","metrics":[{"query":"use-case/test.count-lines","field":"count","label":"Lines"},{"query":"use-case/test.count-address","field":"total","label":"Address"}],"exports":["use-case/test.read-receipt"],"lines":[{"field":"copies","columns":[{"field":"copyId"},{"field":"state"}],"rowOpens":"screen/test-app.receipt-copy"}]}""",
            temp.Path));

        var screen = model.ById["screen/test-app.invoice-full"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains("countLinesQueryOptions({ customer: record?.customer ?? \"\" })", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("countAddressQueryOptions({ invoiceId: data.invoiceId })", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.metrics.count", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.metrics.total", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("value: String(countLinesCount.data?.count ?? \"\")", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("value: String(countAddressTotal.data?.total ?? \"\")", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("screen.exports.readReceipt", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("readReceiptDownload({ customer: record?.customer ?? \"\" })", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("href: `/copies/${item.copyId}`", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("countLinesQueryOptions,", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("countAddressQueryOptions,", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("readReceiptDownload,", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("countAddressQueryOptions({ invoiceId })", rendered.TypeScript, StringComparison.Ordinal);
        Assert.DoesNotContain("countLinesQueryOptions({ customer", rendered.TypeScript, StringComparison.Ordinal);
        AssertNoPrefixCollision(CollectKeys(rendered.Svelte));
    }

    /// <summary>A record metric whose input maps to another field sends the mapped field value, a line with row inputs links through the mapped item field, and a metric over a list shows its count.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordWithMappedInputsAndCountRendersMappedValues()
    {
        using var temp = TestCli.Temp("record-regions");
        var model = RegionModel(temp.Path);
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-return",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"returnId","type":"id","origin":"caller"}],"outputs":[{"name":"returnId"},{"name":"periodStart"},{"name":"boxes","type":"list","items":{"fields":[{"name":"code"},{"name":"state"}]}}]}""",
            temp.Path));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.count-lines",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"from","type":"id","origin":"caller"}],"outputs":[{"name":"count"}]}""",
            temp.Path));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.list-waiting",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"inputs":[{"name":"returnId","type":"id","origin":"caller"}],"outputs":[{"name":"waiting","type":"list","items":{"fields":[{"name":"code"},{"name":"state"}]}}]}""",
            temp.Path));
        model.Records.Add(RegionScreen(
            "screen/test-app.return-box",
            "/boxes/{box}",
            [],
            ["use-case/test.read-return"],
            """{"query":"use-case/test.read-return","title":"returnId"}""",
            temp.Path));
        model.Records.Add(RegionScreen(
            "screen/test-app.tax-return",
            "/returns/{returnId}",
            [],
            ["use-case/test.read-return", "use-case/test.count-lines", "use-case/test.list-waiting"],
            """{"query":"use-case/test.read-return","title":"returnId","metrics":[{"query":"use-case/test.count-lines","field":"count","label":"Lines","inputs":{"from":"periodStart"}},{"query":"use-case/test.list-waiting","field":"waiting","label":"Waiting"}],"lines":[{"field":"boxes","columns":[{"field":"code"},{"field":"state"}],"rowOpens":"screen/test-app.return-box","rowInputs":{"box":"code"}}]}""",
            temp.Path));

        var screen = model.ById["screen/test-app.tax-return"];

        var rendered = RecordPageRouteRenderer.Render(
            RecordSlots.From(screen, model), RecordPageType(), Frontend());

        Assert.Contains("countLinesQueryOptions({ from: record?.periodStart ?? \"\" })", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("String(countLinesCount.data?.count ?? \"\")", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("String(listWaitingWaiting.data?.waiting?.length ?? 0)", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("href: `/boxes/${item.code}`", rendered.Svelte, StringComparison.Ordinal);
        AssertNoPrefixCollision(CollectKeys(rendered.Svelte));
    }

    /// <summary>The RecordPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition RecordPageType() =>
        new(
            "RecordPage", true, true, "medium", 3, "What is this item, and what can I do with it now?",
            [
                new("query", "detailQuery", true, null, null, null, null, null, []),
                new("title", "field", true, null, null, null, "query", null, []),
                new("state", "field", false, null, null, null, "query", null, []),
                new("metrics", "metrics", false, null, 4, null, null, null, []),
                new("commands", "commands", false, null, 4, null, null, null, []),
                new("exports", "exports", false, null, 3, null, null, null, []),
                new("modes", "modes", false, null, null, null, null, null, []),
                new("document", "field", false, null, null, null, "query", null, []),
                new("tabs", "tabs", false, null, null, null, "query", null, ["sections"]),
                new("sections", "fieldGroups", false, null, 2, null, "query", null, ["tabs"]),
                new("lines", "lines", false, null, 2, null, "query", null, []),
                new("aside", "fieldGroups", false, null, 1, null, "query", null, []),
            ],
            null);

    /// <summary>One frontend the renderer reads, rooted at the working directory.</summary>
    /// <returns>The frontend paths.</returns>
    static FrontendInfo Frontend() =>
        new("web", ".", "src/routes", "src/lib/modules", "src/lib/app");

    /// <summary>Every dictionary key the rendered text reads through the screen value.</summary>
    /// <param name="text">The rendered route text.</param>
    /// <returns>The screen keys in read order without repeats.</returns>
    static List<string> CollectKeys(string text)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in ScreenKey().Matches(text))
        {
            if (seen.Add(match.Value))
            {
                keys.Add(match.Value);
            }
        }

        return keys;
    }

    /// <summary>Asserts that no collected key is both a leaf and the parent of another key.</summary>
    /// <param name="keys">The collected screen keys.</param>
    static void AssertNoPrefixCollision(IReadOnlyList<string> keys)
    {
        foreach (var first in keys)
        {
            foreach (var second in keys)
            {
                if (first == second)
                {
                    continue;
                }

                if (second.StartsWith(first, StringComparison.Ordinal)
                    && second.Length > first.Length
                    && (second[first.Length] == '.' || second[first.Length] == '['))
                {
                    Assert.Fail($"Key '{first}' is both a leaf and the parent of '{second}'.");
                }
            }
        }
    }

    /// <summary>One project model holding the entry point, the order query and commands, and the order screens.</summary>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The model with the record region screens.</returns>
    static ProjectModel RegionModel(string root)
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
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.order"],"outputs":{"order":{"name":"order","items":{"fields":[{"name":"orderId","type":"id"},{"name":"state","type":"text"},{"name":"placedOn","type":"date-time"},{"name":"note","type":"text"},{"name":"invoice","type":"text"}]}},"receiptLines":{"name":"receiptLines","items":{"fields":[{"name":"description","type":"text"},{"name":"spentOn","type":"date-time"}]}},"unique":["orderId"]}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.approve-order",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"order","type":"id","origin":"caller"}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.refund-order",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"order","type":"id","origin":"caller"}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.cancel-order",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"order","type":"id","origin":"caller"},{"name":"reason","type":"text","origin":"caller"}]}""",
            root));
        model.Records.Add(RegionScreen(
            "screen/test-app.order-record",
            "/orders/{orderId}",
            ["screen/test-app.order-review"],
            ["use-case/test.read-order", "use-case/test.approve-order", "use-case/test.refund-order"],
            """{"query":"use-case/test.read-order","title":"orderId","state":"state","commands":["use-case/test.approve-order","use-case/test.refund-order"],"sections":[{"title":"Order","fields":["placedOn","note"]}],"document":"invoice","aside":[{"title":"Audit","fields":["note"]}]}""",
            root));
        model.Records.Add(RegionScreen(
            "screen/test-app.order-review",
            "/orders/{orderId}/review",
            [],
            ["use-case/test.approve-order"],
            """{"query":"use-case/test.read-order","title":"orderId"}""",
            root));
        model.Records.Add(RegionScreen(
            "screen/test-app.order-cancel",
            "/orders/{orderId}",
            [],
            ["use-case/test.cancel-order"],
            """{"query":"use-case/test.read-order","title":"orderId","commands":["use-case/test.cancel-order"]}""",
            root));
        model.Records.Add(RegionScreen(
            "screen/test-app.order-flags",
            "/orders/{orderId}/flags",
            [],
            ["use-case/test.read-order"],
            """{"query":"use-case/test.read-order","title":"orderId","sections":[{"title":"Order","fields":[{"field":"note","as":"cell:NoteMark"}]}]}""",
            root));
        model.Records.Add(RegionScreen(
            "screen/test-app.order-detail",
            "/orders/{orderId}",
            ["screen/test-app.order-review"],
            ["use-case/test.read-order", "use-case/test.approve-order"],
            """{"query":"use-case/test.read-order","title":"orderId","state":"state","modes":[{"name":"Submitted","label":"Submitted","offers":["use-case/test.approve-order"]}],"tabs":[{"name":"overview","label":"Overview","sections":[{"title":"Order","fields":["placedOn"]}]}],"lines":[{"field":"receiptLines","columns":[{"field":"description"},{"field":"spentOn","as":"date"}]}]}""",
            root));

        return model;
    }

    /// <summary>One record screen with the slots the route renders.</summary>
    /// <param name="id">The screen record id.</param>
    /// <param name="route">The screen route, with its address parameters in braces.</param>
    /// <param name="leadsTo">The screens the screen reaches in one step.</param>
    /// <param name="offers">The use cases the screen offers.</param>
    /// <param name="slotsJson">The slots object.</param>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The screen record.</returns>
    static Record RegionScreen(
        string id,
        string route,
        IReadOnlyList<string> leadsTo,
        IReadOnlyList<string> offers,
        string slotsJson,
        string root) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = id,
            File = "screen.md",
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/test-app\","
                + "\"route\":" + JsonSerializer.Serialize(route) + ","
                + "\"offers\":" + JsonSerializer.Serialize(offers) + ","
                + "\"serves\":[],"
                + "\"leadsTo\":" + JsonSerializer.Serialize(leadsTo) + ","
                + "\"job\":\"The reader checks the order, then acts.\""
                + ",\"pageType\":\"RecordPage\""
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

    /// <summary>Matches one screen dictionary read with its dotted and bracket segments.</summary>
    /// <returns>The screen key pattern.</returns>
    [GeneratedRegex(@"screen(?:\.[A-Za-z_][A-Za-z0-9_]*|\[""[^""]+""\]|\['[^']+'\])+")]
    private static partial Regex ScreenKey();
}

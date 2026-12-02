using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Details;
using LiteSpec.Cli.Book.Outline;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the book carries each screen's page regions in display order, from the page type catalog or the screen's own custom layout.</summary>
public sealed class BookScreenRegionsTests
{
    const string CatalogYaml = """
        pageTypes:
          ListPage:
            standard: true
            generated: true
            width: wide
            maxSections: 3
            job: Which items are there, and which one do I open?
            regions:
              query:   { holds: listQuery, required: true }
              columns: { holds: outputFields, of: query, required: true, max: 8 }
              empty:   { holds: sentence, required: true }
        """;

    static IReadOnlyDictionary<string, PageTypeDefinition> Catalog() => PageTypeCatalog.Parse(CatalogYaml);

    /// <summary>A screen carries its page type regions in the catalog order, with what each holds and whether it is required.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ScreenCarriesItsPageTypeRegionsInCatalogOrder()
    {
        var record = Screen("screen/shop.list", "ListPage", """{"slots": {"query": "use-case/shop.list"}}""");

        var regions = BookScreenDetail.RegionsOf(record, Catalog());

        Assert.NotNull(regions);
        Assert.Equal(["query", "columns", "empty"], Names(regions));
        Assert.Equal(["listQuery", "outputFields", "sentence"], Holds(regions));
        Assert.Equal([true, true, true], Required(regions));
    }

    /// <summary>A screen of a custom layout carries the regions it states itself, in the order it states them.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void CustomScreenCarriesItsOwnRegionsInStatedOrder()
    {
        var record = Screen(
            "screen/shop.board",
            "custom",
            """{"why": "The team tracks crates on a board no page type covers.", "custom": {"width": "wide", "regions": [{"name": "board", "holds": "drawing"}, {"name": "note", "holds": "sentence"}]}}""");

        var regions = BookScreenDetail.RegionsOf(record, Catalog());

        Assert.NotNull(regions);
        Assert.Equal(["board", "note"], Names(regions));
        Assert.Equal(["drawing", "sentence"], Holds(regions));
    }

    /// <summary>A screen whose page type names nothing the catalog holds carries no regions.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void UnknownPageTypeCarriesNoRegions()
    {
        var record = Screen("screen/shop.ledger", "LedgerPage", """{"slots": {}}""");

        Assert.Null(BookScreenDetail.RegionsOf(record, Catalog()));
    }

    /// <summary>A screen with no custom layout and a record with no page type carry no regions.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void MissingLayoutCarriesNoRegions()
    {
        var custom = Screen("screen/shop.board", "custom", """{"why": "No layout stated."}""");
        var bare = Screen("screen/shop.old", null, """{"slots": {}}""");

        Assert.Null(BookScreenDetail.RegionsOf(custom, Catalog()));
        Assert.Null(BookScreenDetail.RegionsOf(bare, Catalog()));
    }

    /// <summary>The built details carry regions for screens and for nothing else.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void DetailsCarryRegionsForScreensOnly()
    {
        var model = NewModel(
            Screen("screen/shop.list", "ListPage", """{"slots": {"query": "use-case/shop.list"}}"""),
            UseCase("use-case/shop.list"));

        var details = BookRecordDetails.Build(model, BookOutline.Build(model), LayerClaims.All, Catalog());

        var screen = details["screen/shop.list"];
        Assert.NotNull(screen["regions"]);
        Assert.Equal(["query", "columns", "empty"], Names((JsonArray)screen["regions"]!));
        Assert.False(details["use-case/shop.list"].AsObject().ContainsKey("regions"));
    }

    static JsonObject Screen(string id, string? pageType, string fieldsJson)
    {
        var fields = (JsonObject)JsonNode.Parse(fieldsJson)!;
        if (pageType is not null)
        {
            fields["pageType"] = pageType;
        }

        return new JsonObject
        {
            ["type"] = "screen",
            ["id"] = id,
            ["title"] = id,
            ["owner"] = "Ada",
            ["status"] = "draft",
            ["effectiveStatus"] = "draft",
            ["decider"] = null,
            ["decideBy"] = null,
            ["file"] = ".litespec/test.yaml",
            ["line"] = 3,
            ["fields"] = fields,
            ["links"] = new JsonObject(),
        };
    }

    static JsonObject UseCase(string id) =>
        new()
        {
            ["type"] = "use-case",
            ["id"] = id,
            ["title"] = id,
            ["owner"] = "Ada",
            ["status"] = "draft",
            ["effectiveStatus"] = "draft",
            ["decider"] = null,
            ["decideBy"] = null,
            ["file"] = ".litespec/test.yaml",
            ["line"] = 3,
            ["fields"] = new JsonObject(),
            ["links"] = new JsonObject(),
        };

    static JsonObject NewModel(params JsonObject[] records)
    {
        var list = new JsonArray();
        foreach (var record in records)
        {
            list.Add(record.DeepClone());
        }

        return BookStores.WithIntentCoverage(new JsonObject
        {
            ["records"] = list,
            ["code"] = new JsonObject
            {
                ["handlers"] = new JsonArray(),
                ["endpoints"] = new JsonArray(),
                ["aggregateMethods"] = new JsonArray(),
                ["automations"] = new JsonArray(),
                ["reactions"] = new JsonArray(),
                ["jobs"] = new JsonArray(),
            },
            ["links"] = new JsonObject
            {
                ["implements"] = new JsonArray(),
                ["calls"] = new JsonArray(),
                ["proves"] = new JsonArray(),
                ["follows"] = new JsonArray(),
            },
            ["status"] = new JsonObject(),
            ["requirementStatus"] = new JsonObject(),
            ["reachableStates"] = new JsonObject(),
            ["stale"] = new JsonArray(),
            ["tests"] = new JsonArray(),
            ["browserTests"] = new JsonArray(),
            ["screens"] = new JsonArray(),
            ["exercisedSteps"] = new JsonArray(),
            ["findings"] = new JsonArray(),
            ["covered"] = new JsonArray(),
            ["testRun"] = null,
        });
    }

    static List<string> Names(JsonArray regions) =>
        [.. regions.OfType<JsonObject>().Select(region => region["name"]!.GetValue<string>())];

    static List<string> Holds(JsonArray regions) =>
        [.. regions.OfType<JsonObject>().Select(region => region["holds"]!.GetValue<string>())];

    static List<bool> Required(JsonArray regions) =>
        [.. regions.OfType<JsonObject>().Select(region => region["required"]!.GetValue<bool>())];
}

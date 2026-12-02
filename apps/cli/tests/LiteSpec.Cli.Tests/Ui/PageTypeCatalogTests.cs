using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
///     The page type catalog reads <c>schemas/page-types.yaml</c>, the one definition of every page
///     type that the checks, the book, the generated routes and the package types read.
/// </summary>
public sealed class PageTypeCatalogTests
{
    /// <summary>The shipped definitions hold the eleven page types, and exactly the five standard ones carry <c>standard</c>.</summary>
    /// <proves>litespec/core/ui-ia#declare-each-screen-job-and-page-type</proves>
    [Fact]
    public void ShippedDefinitionsHoldElevenPageTypesAndFiveStandard()
    {
        var types = PageTypeCatalog.Load();

        Assert.Equal(
            ["AuthPage", "FormPage", "HomePage", "LandingPage", "ListPage", "OutcomePage", "RecordPage", "ReportPage", "SettingsPage", "WizardPage", "WorkPage"],
            types.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(
            PageTypeCatalog.StandardNames.Order(StringComparer.Ordinal),
            types.Values.Where(type => type.Standard).Select(type => type.Name).Order(StringComparer.Ordinal));
        Assert.All(types.Values.Where(type => type.Standard), type => Assert.True(type.Generated));
    }

    /// <summary>A region keeps its limits and the file order, and an unknown region reads as absent.</summary>
    /// <proves>litespec/core/ui-ia#declare-each-screen-job-and-page-type</proves>
    [Fact]
    public void ParseKeepsRegionLimitsAndOrder()
    {
        const string yaml = """
            pageTypes:
              ListPage:
                standard: true
                generated: true
                width: wide
                maxSections: 3
                job: Which items are there, and which one do I open?
                regions:
                  query:   { holds: listQuery, required: true }
                  filters: { holds: inputFields, of: query, max: 4 }
                  tabs:    { holds: tabs, excludes: [sections] }
            """;

        var list = PageTypeCatalog.Parse(yaml)["ListPage"];

        Assert.Equal(["query", "filters", "tabs"], list.Regions.Select(region => region.Name));
        Assert.True(list.Region("query")!.Required);
        Assert.Equal(4, list.Region("filters")!.Max);
        Assert.Equal("query", list.Region("filters")!.Of);
        Assert.Equal(["sections"], list.Region("tabs")!.Excludes);
        Assert.Null(list.Region("columns"));
        Assert.Null(list.Why);
    }

    /// <summary>An entry with no keys reads as wide, three sections, not standard, and with no region.</summary>
    /// <proves>litespec/core/ui-ia#declare-each-screen-job-and-page-type</proves>
    [Fact]
    public void ParseReadsMissingKeysAsDefaults()
    {
        var types = PageTypeCatalog.Parse("""
            pageTypes:
              SeatPage: {}
              BrokenPage: not an object
            """);

        var seat = Assert.Single(types).Value;
        Assert.Equal("SeatPage", seat.Name);
        Assert.Equal("wide", seat.Width);
        Assert.Equal(3, seat.MaxSections);
        Assert.False(seat.Standard);
        Assert.Empty(seat.Regions);
    }

    /// <summary>A project with no custom page type reads exactly the LiteSpec set.</summary>
    /// <proves>litespec/core/ui-ia#declare-each-screen-job-and-page-type</proves>
    [Fact]
    public void ForProjectWithoutCustomTypesReadsTheLiteSpecSet()
    {
        using var temp = TestCli.Temp("page-type-catalog");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            schemaVersion: 1
            project:
              name: Test
            size: small
            shape: server
            """);

        var types = PageTypeCatalog.ForProject(ConsumerConfig.Load(temp.Path));

        Assert.Equal(PageTypeCatalog.Load().Keys.Order(StringComparer.Ordinal), types.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>A project custom page type joins the set with its reason, and never replaces a LiteSpec page type.</summary>
    /// <proves>litespec/core/ui-ia#declare-each-screen-job-and-page-type</proves>
    [Fact]
    public void ForProjectAddsCustomTypesWithoutReplacingLiteSpecOnes()
    {
        using var temp = TestCli.Temp("page-type-catalog");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            schemaVersion: 1
            project:
              name: Test
            size: small
            shape: server
            ui:
              pageTypes:
                custom:
                - name: BoardPage
                  why: Boards need a canvas beside a list.
                  width: wide
                  regions:
                    board:
                      holds: drawing
                      required: true
                - name: ListPage
                  why: A local list.
                  width: wide
                  regions:
                    query:
                      holds: listQuery
            """);

        var types = PageTypeCatalog.ForProject(ConsumerConfig.Load(temp.Path));

        Assert.Equal(PageTypeCatalog.Load().Count + 1, types.Count);
        var board = types["BoardPage"];
        Assert.Equal("Boards need a canvas beside a list.", board.Why);
        Assert.False(board.Standard);
        Assert.Equal("drawing", board.Region("board")!.Holds);
        Assert.True(board.Region("board")!.Required);
        Assert.Equal(PageTypeCatalog.Load()["ListPage"], types["ListPage"]);
    }
}

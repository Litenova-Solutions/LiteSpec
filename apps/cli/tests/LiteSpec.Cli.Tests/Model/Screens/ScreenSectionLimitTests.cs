using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>
///     Proves the section budget of one route: the project's ui.limits sets the base,
///     a home or report screen raises it to five, and every other page type holds the base.
/// </summary>
/// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
public sealed class ScreenSectionLimitTests
{
    /// <summary>A home page rendering five flat sections reports no screen-section-limit.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void HomePageWithFiveSectionsReportsNoSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 5);
        AddScreen(model, "screen/app.home", "/", "HomePage", file);

        Assert.Empty(SectionFindings(model));
    }

    /// <summary>A home page rendering six flat sections reports screen-section-limit.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void HomePageWithSixSectionsReportsSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 6);
        AddScreen(model, "screen/app.home", "/", "HomePage", file);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A report page rendering five flat sections reports no screen-section-limit.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ReportPageWithFiveSectionsReportsNoSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 5);
        AddScreen(model, "screen/app.reports", "/reports", "ReportPage", file);

        Assert.Empty(SectionFindings(model));
    }

    /// <summary>A report page rendering six flat sections reports screen-section-limit.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ReportPageWithSixSectionsReportsSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 6);
        AddScreen(model, "screen/app.reports", "/reports", "ReportPage", file);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A list page rendering four flat sections reports screen-section-limit at the default base of three.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ListPageWithFourSectionsReportsSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 4);
        AddScreen(model, "screen/app.loans", "/loans", "ListPage", file);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A form page rendering four flat sections reports screen-section-limit at the default base of three.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void FormPageWithFourSectionsReportsSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 4);
        AddScreen(model, "screen/app.new-loan", "/loans/new", "FormPage", file);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A list page rendering three flat sections holds the default base and reports no screen-section-limit.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ListPageWithThreeSectionsReportsNoSectionLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        var file = WriteRoute(temp.Path, 3);
        AddScreen(model, "screen/app.loans", "/loans", "ListPage", file);

        Assert.Empty(SectionFindings(model));
    }

    /// <summary>A project base of six lets a list page hold six sections and reports the seventh.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ConfiguredBaseLimitRaisesTheBudgetForAListPage()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path, sections: 6);
        var file = WriteRoute(temp.Path, 6);
        AddScreen(model, "screen/app.loans", "/loans", "ListPage", file);

        Assert.Empty(SectionFindings(model));

        WriteRoute(temp.Path, 7);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A project base below five still lets a home page hold five sections and reports the sixth.</summary>
    /// <proves>litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type</proves>
    [Fact]
    public void ConfiguredBaseBelowTheHubMinimumKeepsFiveSections()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path, sections: 2);
        var file = WriteRoute(temp.Path, 5);
        AddScreen(model, "screen/app.home", "/", "HomePage", file);

        Assert.Empty(SectionFindings(model));

        WriteRoute(temp.Path, 6);

        Assert.Single(SectionFindings(model));
    }

    /// <summary>A route of 350 lines reports no route-line-limit.</summary>
    /// <proves>litespec/core/ui-ia#keep-route-files-small</proves>
    [Fact]
    public void RouteWithThreeHundredFiftyLinesReportsNoLineLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        WritePlainRoute(temp.Path, 350);

        Assert.Empty(LineFindings(model));
    }

    /// <summary>A route of 351 lines reports route-line-limit.</summary>
    /// <proves>litespec/core/ui-ia#keep-route-files-small</proves>
    [Fact]
    public void RouteWithThreeHundredFiftyOneLinesReportsLineLimit()
    {
        using var temp = TestCli.Temp("screen-sections");
        var model = Model(temp.Path);
        WritePlainRoute(temp.Path, 351);

        Assert.Single(LineFindings(model));
    }

    static List<Finding> SectionFindings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == "screen-section-limit").ToList();

    static List<Finding> LineFindings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == "route-line-limit").ToList();

    static void AddScreen(ProjectModel model, string id, string route, string pageType, string file)
    {
        model.Records.Add(Screen(id, route, pageType));
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.FrontendRoute, route, null, file, 1,
            [new CodeMark(id, MarkStyle.Xml, MarkVerb.Implements, file, 1)], InTests: false));
    }

    static string WriteRoute(string root, int sections)
    {
        var folder = Path.Combine(root, "apps", "web", "src", "routes", "loans");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "+page.svelte");
        File.WriteAllText(file, string.Concat(Enumerable.Repeat("<SectionCard>One section.</SectionCard>\n", sections)));
        return file;
    }

    static void WritePlainRoute(string root, int lines)
    {
        var folder = Path.Combine(root, "apps", "web", "src", "routes", "loans");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "+page.svelte"),
            string.Concat(Enumerable.Repeat("<p>A line.</p>\n", lines)));
    }

    static ProjectModel Model(string root, int? sections = null)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        var limits = sections is null
            ? ""
            : ",\"ui\":{\"limits\":{\"sections\":" + sections.Value + "}}";

        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "{\"owners\":[\"lending-team\"],\"frontends\":[{\"name\":\"web\",\"path\":\"apps/web\",\"platform\":\"svelte\"}]"
            + limits + ",\"paths\":{}}");

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec("entry-point", "entry-point/app", """{"kind":"browser"}""", root));
        model.Records.Add(Rec("use-case", "use-case/lending.list-loans", """{"kind":"query","via":["entry-point/app"]}""", root));

        return model;
    }

    static Record Screen(string id, string route, string pageType) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = "Loans",
            File = "screen.md",
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/app\",\"route\":" + JsonSerializer.Serialize(route)
                + ",\"offers\":[],\"serves\":[]"
                + ",\"job\":\"The reader lists loans and opens one to read it.\""
                + ",\"pageType\":" + JsonSerializer.Serialize(pageType)
                + "}"),
        };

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

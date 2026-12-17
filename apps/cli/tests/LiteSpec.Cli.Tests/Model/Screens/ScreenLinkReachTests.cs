using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Frontend;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>Proves a route linking to another screen reaches the use cases that screen offers.</summary>
public sealed class ScreenLinkReachTests
{
    /// <summary>List Linking To A Form Screen Offering Its Command Reports No Offers Drift.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void ListLinkingToAFormScreenOfferingItsCommandReportsNoOffersDrift()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-list" };
            </script>

            <script>
              import { listExpenses } from "../../api-client/src/client.gen";
              const rows = listExpenses();
            </script>

            <!-- ListPage -->
            <ListPage primary={{ label: "New", href: "/expenses/new" }} />
            """,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-form" };
            </script>

            <script>
              import { submitExpense } from "../../../api-client/src/client.gen";
              const saving = submitExpense();
            </script>

            <!-- FormPage -->
            <h1>New expense</h1>
            """);
        var model = BuildModel(
            temp.Path,
            [Screen(
                "screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Equal(["/expenses/new"], list.LinkedPatterns);
        Assert.Empty(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>List With No Link To Its Offered Command Reports Offers Drift.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void ListWithNoLinkToItsOfferedCommandReportsOffersDrift()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-list" };
            </script>

            <script>
              import { listExpenses } from "../../api-client/src/client.gen";
              const rows = listExpenses();
            </script>

            <!-- ListPage -->
            <ListPage title="Expenses" />
            """,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-form" };
            </script>

            <script>
              import { submitExpense } from "../../../api-client/src/client.gen";
              const saving = submitExpense();
            </script>

            <!-- FormPage -->
            <h1>New expense</h1>
            """);
        var model = BuildModel(
            temp.Path,
            [Screen(
                "screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Empty(list.LinkedPatterns);
        var finding = Assert.Single(WithCode(model, "screen-offers-drift"));
        Assert.Contains("screen/app.expense-list", finding.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/spending.submit-expense", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>List Linking Only To A Screen Missing Its Offered Command Reports Offers Drift.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void ListLinkingOnlyToAScreenMissingItsOfferedCommandReportsOffersDrift()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-list" };
            </script>

            <script>
              import { listExpenses } from "../../api-client/src/client.gen";
              const rows = listExpenses();
            </script>

            <!-- ListPage -->
            <ListPage primary={{ label: "New", href: "/expenses/new" }} />
            """,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-form" };
            </script>

            <script>
              import { listExpenses } from "../../../api-client/src/client.gen";
              const rows = listExpenses();
            </script>

            <!-- FormPage -->
            <h1>New expense</h1>
            """);
        var model = BuildModel(
            temp.Path,
            [Screen(
                "screen/app.expense-form", "/expenses/new", ["use-case/spending.list-expenses"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var finding = Assert.Single(WithCode(model, "screen-offers-drift"));
        Assert.Contains("screen/app.expense-list", finding.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/spending.submit-expense", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Template Link Matching A Parameterized Screen Route Reports No Offers Drift.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void TemplateLinkMatchingAParameterizedScreenRouteReportsNoOffersDrift()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-list" };
            </script>

            <script>
              import { listExpenses } from "../../api-client/src/client.gen";
              const rows = listExpenses();
              const id = "42";
            </script>

            <!-- ListPage -->
            <ListPage primary={{ label: "Open", href: `/expenses/${id}` }} />
            """,
            null,
            """
            <script module>
              export const litespec = { implements: "screen/app.expense-detail" };
            </script>

            <script>
              import { listExpenses } from "../../../api-client/src/client.gen";
              import { submitExpense } from "../../../api-client/src/client.gen";
              const rows = listExpenses();
              const saving = submitExpense();
            </script>

            <!-- RecordPage -->
            <h1>Expense</h1>
            """);
        var model = BuildModel(
            temp.Path,
            [Screen(
                "screen/app.expense-detail", "/expenses/{expenseId}",
                ["use-case/spending.list-expenses", "use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Equal(["/expenses/*"], list.LinkedPatterns);
        Assert.Empty(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>Markup Call Through The Contract Leads To Map Reaches The Screen It Names.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void MarkupCallThroughTheContractLeadsToMapReachesTheScreenItNames()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith("""<ListPage title="Expenses" backHref={contract.leadsTo["screen/app.expense-form"]()} />"""),
            FormOffering("submitExpense"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Equal(["screen/app.expense-form"], list.LinkedPatterns);
        Assert.Empty(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>Script Navigation Through The Contract Leads To Map Reaches The Screen It Names.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void ScriptNavigationThroughTheContractLeadsToMapReachesTheScreenItNames()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith("""<ListPage title="Expenses" />""", """await goto(contract.leadsTo["screen/app.expense-form"]?.() ?? "/expenses/new");"""),
            FormOffering("submitExpense"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Equal(["screen/app.expense-form"], list.LinkedPatterns);
        Assert.Empty(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>Leads To Call Naming A Screen That Misses The Offered Command Still Reports Offers Drift.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void LeadsToCallNamingAScreenThatMissesTheOfferedCommandStillReportsOffersDrift()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith("""<ListPage title="Expenses" backHref={contract.leadsTo["screen/app.expense-form"]()} />"""),
            FormOffering("listExpenses"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.list-expenses"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var finding = Assert.Single(WithCode(model, "screen-offers-drift"));
        Assert.Contains("use-case/spending.submit-expense", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Calls That Are Not The Contract Leads To Map Make No Screen Link.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void CallsThatAreNotTheContractLeadsToMapMakeNoScreenLink()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith(
                """<ListPage title="Expenses" backHref={routes["screen/app.expense-form"]()} next={contract.leadsTo["/expenses/new"]()} up={contract.leadsTo[key]()} />"""),
            FormOffering("submitExpense"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Empty(list.LinkedPatterns);
        Assert.Single(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>Href Entry Of An Object In The Route Script Reaches The Screen It Names.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void HrefEntryOfAnObjectInTheRouteScriptReachesTheScreenItNames()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith("""<ListPage title="Expenses" commands={commands} />""", """const commands = [{ id: "use-case/spending.submit-expense", label: "New", href: "/expenses/new" }];"""),
            FormOffering("submitExpense"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Equal(["/expenses/new"], list.LinkedPatterns);
        Assert.Empty(WithCode(model, "screen-offers-drift"));
    }

    /// <summary>Object Entries Other Than Href In The Route Script Make No Screen Link.</summary>
    /// <proves>litespec/core/edges#match-a-screens-offers-to-its-calls</proves>
    [Fact]
    public void ObjectEntriesOtherThanHrefInTheRouteScriptMakeNoScreenLink()
    {
        using var temp = TestCli.Temp("screen-links");
        WriteLinkProject(
            temp.Path,
            ListWith("""<ListPage title="Expenses" commands={commands} />""", """const commands = [{ label: "/expenses/new", target: "/expenses/new", href: someValue }];"""),
            FormOffering("submitExpense"));
        var model = BuildModel(
            temp.Path,
            [Screen("screen/app.expense-form", "/expenses/new", ["use-case/spending.submit-expense"], temp.Path)]);

        if (model is null)
        {
            return;
        }

        var list = model.Screens.Single(screen => screen.ScreenId == "screen/app.expense-list");
        Assert.Empty(list.LinkedPatterns);
        Assert.Single(WithCode(model, "screen-offers-drift"));
    }

    static string ListWith(string markup, string? navigation = null) =>
        $$"""
        <script module>
          export const litespec = { implements: "screen/app.expense-list" };
        </script>

        <script>
          import { listExpenses } from "../../api-client/src/client.gen";
          const rows = listExpenses();
          {{navigation}}
        </script>

        <!-- ListPage -->
        {{markup}}
        """;

    static string FormOffering(string call) =>
        $$"""
        <script module>
          export const litespec = { implements: "screen/app.expense-form" };
        </script>

        <script>
          import { {{call}} } from "../../../api-client/src/client.gen";
          const result = {{call}}();
        </script>

        <!-- FormPage -->
        <h1>New expense</h1>
        """;

    static ProjectModel? BuildModel(string root, IReadOnlyList<Record> extraScreens)
    {
        var config = ConsumerConfig.Load(root);

        if (NodeFrontendReader.LocateBundle() is not { } bundle || NodeFrontendReader.FindNode() is not { } node)
        {
            return null;
        }

        var facts = NodeFrontendReader.Read(config, bundle, node).Single(frontend => frontend.Name == "web");
        var code = new CodeFacts();
        code.Endpoints.Add(new EndpointOperation("ListExpenses", "use-case/spending.list-expenses", "", "", "Endpoint.cs", 1));
        code.Endpoints.Add(new EndpointOperation("SubmitExpense", "use-case/spending.submit-expense", "", "", "Endpoint.cs", 1));
        var read = FrontendReadBuilder.Build(config, config.Frontends.Single(), facts, code);
        var model = BaseModel(root);
        model.Code = code;
        model.Records.AddRange(extraScreens);
        model.Screens.AddRange(read.Screens);

        return model;
    }

    static List<Finding> WithCode(ProjectModel model, string code) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == code).ToList();

    static void WriteLinkProject(string root, string listPage, string? formPage, string? detailPage = null)
    {
        Directory.CreateDirectory(Path.Combine(root, "apps", "web", "src", "routes", "expenses"));
        Directory.CreateDirectory(Path.Combine(root, "apps", "web", "src", "api-client", "src"));
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ], "paths": {
                  "apiClient": "apps/web/src/api-client"
              }
            }
            """);
        File.WriteAllText(
            Path.Combine(root, "apps", "web", "src", "api-client", "src", "client.gen.ts"),
            """
            export async function listExpenses(): Promise<unknown> {
              return [];
            }

            export async function submitExpense(): Promise<unknown> {
              return {};
            }
            """);
        File.WriteAllText(
            Path.Combine(root, "apps", "web", "src", "routes", "expenses", "+page.svelte"), listPage);

        if (formPage is not null)
        {
            Directory.CreateDirectory(Path.Combine(root, "apps", "web", "src", "routes", "expenses", "new"));
            File.WriteAllText(
                Path.Combine(root, "apps", "web", "src", "routes", "expenses", "new", "+page.svelte"), formPage);
        }

        if (detailPage is not null)
        {
            Directory.CreateDirectory(Path.Combine(root, "apps", "web", "src", "routes", "expenses", "[expenseId]"));
            File.WriteAllText(
                Path.Combine(root, "apps", "web", "src", "routes", "expenses", "[expenseId]", "+page.svelte"), detailPage);
        }
    }

    static ProjectModel BaseModel(string root)
    {
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("entry-point", "entry-point/app", """{"kind":"browser"}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.list-expenses", """{"kind":"query","via":["entry-point/app"]}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", """{"kind":"command","via":["entry-point/app"]}""", root));
        model.Records.Add(Screen(
            "screen/app.expense-list", "/expenses",
            ["use-case/spending.list-expenses", "use-case/spending.submit-expense"], root));

        return model;
    }

    static Record Screen(string id, string route, IReadOnlyList<string> offers, string root) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = id,
            File = Path.Combine(root, "screen.md"),
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/app\",\"route\":" + JsonSerializer.Serialize(route)
                + ",\"offers\":" + JsonSerializer.Serialize(offers)
                + ",\"serves\":[]"
                + ",\"job\":\"The reader lists expenses and opens the form to add one.\""
                + ",\"states\":[{\"name\":\"Ready\",\"shows\":\"The list is ready.\"}]}"),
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

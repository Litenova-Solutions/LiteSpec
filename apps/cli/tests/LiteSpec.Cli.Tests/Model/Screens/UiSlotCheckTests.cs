using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>Proves the screen slot checks over hand-built models: each rule with a passing and a failing case.</summary>
public sealed class UiSlotCheckTests
{
    /// <summary>A list screen filling every slot from its offered use cases reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void ListScreenWithEverySlotFilledReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.borrow-copy",
             "filters":["state"],"columns":[{"field":"amount"},{"field":"state"}],
             "rowOpens":"screen/app.record","empty":"The list holds no loans."}
            """,
            leadsTo: ["screen/app.record"]));
        model.Records.Add(Screen(
            "screen/app.record", "/loans/{loanId}",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "RecordPage",
            """
            {"query":"use-case/lending.list-loans","title":"loanId",
             "commands":["use-case/lending.borrow-copy"]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unknown"));
        Assert.Empty(WithCode(model, "screen-slot-missing"));
        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>A slot key the page type defines no region for reports screen-slot-unknown.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void SlotKeyOutsideThePageTypeReportsUnknown()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans.",
             "tabs":[{"name":"Open","sections":[{"title":"Loan","fields":["state"]}]}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unknown"));
        Assert.Contains("'tabs'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A required region with no value reports screen-slot-missing.</summary>
    /// <proves>litespec/core/ui-page-types#fill-every-required-region</proves>
    [Fact]
    public void RequiredRegionWithoutValueReportsMissing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-missing"));
        Assert.Contains("'columns'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A column naming a field the query outputs nowhere reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ColumnNamingMissingFieldReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"balance"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("balance", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A column drawing a field through a product cell component reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void CellColumnWithComponentNameReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state","as":"cell:StateMark"}],"empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A cell column naming a field the query outputs nowhere reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void CellColumnNamingMissingFieldReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"balance","as":"cell:StateMark"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("balance", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A filter naming a field the query outputs but accepts nowhere reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FilterNamingOutputOnlyFieldReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","filters":["amount"],
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("amount", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A slot naming a use case the screen does not offer reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SlotNamingUseCaseOutsideOffersReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.borrow-copy",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("does not offer", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An export naming a use case the screen does not offer reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ExportNamingUseCaseOutsideOffersReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans.",
             "export":"use-case/lending.borrow-copy"}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'export'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("does not offer", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An export naming an offered query the reader saves reports no unresolved slot.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ExportNamingOfferedQueryReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans.",
             "export":"use-case/lending.list-loans"}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A slot naming a use case no record holds reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SlotNamingUnknownUseCaseReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.ghost",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("use-case/lending.ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A slot naming a screen no record holds reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RowOpensNamingMissingScreenReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"rowOpens":"screen/app.ghost",
             "empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("screen/app.ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A settings group row target naming no screen reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SettingsGroupRowOpensNamingMissingScreenReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.settings", "/settings",
            ["use-case/lending.list-loans"],
            "SettingsPage",
            """
            {"facet":"Loans","groups":[{"title":"Workspace","query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"rowOpens":"screen/app.ghost"}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("screen/app.ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A row target naming a screen of another page type reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RowOpensNamingScreenOfAnotherPageTypeReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"rowOpens":"screen/app.borrow",
             "empty":"The list holds no loans."}
            """));
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference"}]}],
             "cancelTo":"screen/app.loans"}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("RecordPage", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Four filters on a list screen report no screen-slot-limit: the region holds four at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void FiltersAtTheLimitReportNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "filters":["state","borrower","submittedAfter","minAmount"],
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>Five filters on a list screen report screen-slot-limit: the region holds four at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void FiltersOverTheLimitReportLimit()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "filters":["state","borrower","submittedAfter","minAmount","maxAmount"],
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-limit"));
        Assert.Contains("'filters'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A field group of six fields reports no screen-slot-limit: a group holds six at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void FieldGroupAtTheLimitReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-loans"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference"},{"field":"reason"},{"field":"amount"},{"field":"currency"},{"field":"receipt"},{"field":"submittedAt"}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>A field group of seven fields reports screen-slot-limit: a group holds six at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void FieldGroupOverSixFieldsReportsLimit()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-loans"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference"},{"field":"reason"},{"field":"amount"},{"field":"currency"},{"field":"receipt"},{"field":"submittedAt"},{"field":"state"}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-limit"));
        Assert.Contains("'sections'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A wizard with one step reports screen-slot-limit: the region holds two steps at least.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void StepsUnderTheMinimumReportLimit()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy"],
            "WizardPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "steps":[{"name":"Details","sections":[{"title":"Loan","fields":[{"field":"reference"}]}]}],
             "review":"The loan is ready to send."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-limit"));
        Assert.Contains("'steps'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A custom layout screen filling a slot its inline regions do not name reports screen-slot-unknown.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void CustomScreenWithExtraSlotReportsUnknown()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelf",
            ["use-case/lending.list-loans"],
            "custom",
            """{"hero":"The shelf holds the loans.","detail":"The shelf shows one loan."}""",
            """{"width":"wide","regions":[{"name":"hero","holds":"sentence"}]}"""));

        var finding = Assert.Single(WithCode(model, "screen-slot-unknown"));
        Assert.Contains("detail", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A screen of a project page type missing its required region reports screen-slot-missing.</summary>
    /// <proves>litespec/core/ui-page-types#fill-every-required-region</proves>
    [Fact]
    public void ProjectPageTypeWithMissingRegionReportsMissing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path, """
            {
              "owners": ["lending-team"],
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ],
              "ui": { "pageTypes": { "custom": [
                  { "name": "ShelfPage", "why": "The shelf shows loans on themed shelves.",
                    "width": "wide", "regions": { "hero": { "holds": "sentence", "required": true } } }
                ] } },
              "paths": {
              }
            }
            """);
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelf",
            ["use-case/lending.list-loans"],
            "ShelfPage",
            """{}"""));

        var finding = Assert.Single(WithCode(model, "screen-slot-missing"));
        Assert.Contains("'hero'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A screen with no slots object reports one missing finding per required region.</summary>
    /// <proves>litespec/core/ui-page-types#fill-every-required-region</proves>
    [Fact]
    public void ScreenWithoutSlotsReportsEachRequiredRegionMissing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            "null"));

        Assert.Equal(3, WithCode(model, "screen-slot-missing").Count);
    }

    /// <summary>A slot naming an entry point record as its query reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SlotNamingAnEntryPointAsQueryReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"entry-point/app",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("entry-point/app", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A slot naming a field another offered use case carries reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SlotNamingAFieldAnotherOfferCarriesReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"reference"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("reference", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A slot naming a field in different case reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SlotNamingAFieldInDifferentCaseReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"State"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("State", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A date range naming the query inputs reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RangeFilterNamingQueryInputsReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "filters":[{"range":{"from":"state","to":"borrower"}}],
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>Nine columns on a list screen report screen-slot-limit: the region holds eight at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void ColumnsOverTheLimitReportLimit()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"}],
             "empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-limit"));
        Assert.Contains("'columns'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Eight columns on a list screen report no screen-slot-limit: the region holds eight at most.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void ColumnsAtTheLimitReportNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"}],
             "empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>A wizard with two steps reports no screen-slot-limit: the region holds two steps at least.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void WizardWithTwoStepsReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy"],
            "WizardPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "steps":[{"name":"First"},{"name":"Second"}],
             "review":"The request is ready."}
            """,
            """{"width":"form","regions":[]}"""));

        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>A command variant naming its command and sections reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void VariantNamingItsCommandReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference"}]}],
             "variants":[{"label":"Rush","command":"use-case/lending.borrow-copy",
                          "sections":[{"title":"Loan","fields":[{"field":"reference"}]}]}],
             "cancelTo":"screen/app.loans"}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A settings group reading its query reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void SettingsGroupReadingItsQueryReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.settings", "/settings",
            ["use-case/lending.list-loans"],
            "SettingsPage",
            """
            {"facet":"Loans",
             "groups":[{"title":"Workspace","query":"use-case/lending.list-loans",
                        "fields":[{"title":"Loan","fields":[{"field":"state"}]}]}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A settings group with a field group over six fields reports screen-slot-limit.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void SettingsGroupOverSixFieldsReportsLimit()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.settings", "/settings",
            ["use-case/lending.list-loans"],
            "SettingsPage",
            """
            {"facet":"Loans",
             "groups":[{"title":"Workspace","query":"use-case/lending.list-loans",
                        "fields":[{"title":"Loan","fields":[{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"}]}]}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-limit"));
        Assert.Contains("'groups'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A settings group with a field group of six fields reports no screen-slot-limit.</summary>
    /// <proves>litespec/core/ui-page-types#keep-each-region-within-its-declared-limit</proves>
    [Fact]
    public void SettingsGroupAtSixFieldsReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.settings", "/settings",
            ["use-case/lending.list-loans"],
            "SettingsPage",
            """
            {"facet":"Loans",
             "groups":[{"title":"Workspace","query":"use-case/lending.list-loans",
                        "fields":[{"title":"Loan","fields":[{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"},{"field":"state"}]}]}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-limit"));
    }

    /// <summary>A home work list reading its query reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void WorkListReadingItsQueryReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.home", "/home",
            ["use-case/lending.list-loans"],
            "HomePage",
            """
            {"workLists":[{"title":"Due","query":"use-case/lending.list-loans",
                           "columns":[{"field":"state"}]}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
        Assert.Empty(WithCode(model, "screen-slot-missing"));
    }

    /// <summary>A mode naming states of the read record reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ModeNamingRecordStatesReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.decision", "/decision",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "WorkPage",
            """
            {"query":"use-case/lending.list-loans",
             "decision":[{"name":"Decide","label":"Decide","when":["Ready"],
                         "offers":["use-case/lending.borrow-copy"]}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A landing screen naming its entry point reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void LandingScreenNamingItsEntryPointReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.start", "/start",
            [],
            "LandingPage",
            """{"entryPoints":["entry-point/app"]}"""));

        Assert.Empty(WithCode(model, "screen-slot-unknown"));
        Assert.Empty(WithCode(model, "screen-slot-missing"));
        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A landing screen naming no entry point reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void LandingScreenNamingNoEntryPointReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.start", "/start",
            [],
            "LandingPage",
            """{"entryPoints":["entry-point/ghost"]}"""));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("entry-point/ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A landing screen naming a screen as its entry point reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void LandingScreenNamingAScreenReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));
        model.Records.Add(Screen(
            "screen/app.start", "/start",
            [],
            "LandingPage",
            """{"entryPoints":["screen/app.loans"]}"""));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("screen/app.loans", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A custom screen reading its region source reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void CustomScreenReadingItsRegionSourceReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelf",
            ["use-case/lending.list-loans"],
            "custom",
            """{"basket":[{"field":"state"}]}""",
            """{"width":"wide","regions":[{"name":"basket","holds":"outputFields","from":"use-case/lending.list-loans"}]}"""));

        Assert.Empty(WithCode(model, "screen-slot-unknown"));
        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A custom screen naming a field its source lacks reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void CustomScreenNamingAnUnknownFieldReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelf",
            ["use-case/lending.list-loans"],
            "custom",
            """{"basket":[{"field":"balance"}]}""",
            """{"width":"wide","regions":[{"name":"basket","holds":"outputFields","from":"use-case/lending.list-loans"}]}"""));

        Assert.Single(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>Two regions that never appear together report record-invalid.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void ExcludedRegionsTogetherReportRecordInvalid()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.record", "/record",
            ["use-case/lending.list-loans"],
            "RecordPage",
            """
            {"query":"use-case/lending.list-loans","title":"loanId",
             "tabs":[{"name":"Main"}],
             "sections":[{"title":"Loan","fields":[{"field":"loanId"}]}]}
            """));

        Assert.Contains(
            WithCode(model, "record-invalid"),
            finding => finding.Message.Contains("tabs", StringComparison.Ordinal)
                && finding.Message.Contains("sections", StringComparison.Ordinal));
    }

    /// <summary>The registered pipeline reports exactly one finding for a screen with one bad slot.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void RegisteredPipelineReportsOneFindingForOneBadSlot()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans.",
             "tabs":[{"name":"Open"}]}
            """,
            statesJson: """[{"name":"Ready","shows":"The list shows its loans."}]"""));
        AddRoute(model, "screen/app.loans", "/", ["use-case/lending.list-loans", "use-case/lending.borrow-copy"]);

        var findings = Checker.Check(model).Findings;

        var slotFinding = Assert.Single(findings, finding => finding.Code.StartsWith("screen-slot-", StringComparison.Ordinal));
        Assert.Equal("screen-slot-unknown", slotFinding.Code);
    }

    /// <summary>A list primary command that no screen the list leads to offers reports screen-slot-unresolved, and the registered pipeline reports it without failing.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void ListPrimaryNoLinkedScreenOffersReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans", "use-case/lending.borrow-copy"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.borrow-copy",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'primary'", finding.Message, StringComparison.Ordinal);
        Assert.Contains(Checker.Check(model).Findings, problem => problem.Code == "screen-slot-unresolved");
    }

    /// <summary>A record metric naming a query no record holds reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricNamingUnknownQueryReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.ghost","field":"count","label":"Waiting"}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("use-case/lending.ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record metric naming an offered query with no unfillable input reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricNamingOfferedQueryReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-mine",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the loans.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-mine"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-mine","field":"count","label":"Waiting"}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record export naming a command reports screen-slot-unresolved: exports offer queries that each return one file.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordExportNamingCommandReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.borrow-copy"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "exports":["use-case/lending.borrow-copy"]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("use-case/lending.borrow-copy", finding.Message, StringComparison.Ordinal);
        Assert.Contains("not a query", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record export naming an offered query filled from the address reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordExportNamingOfferedQueryReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.read-receipt",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads the receipt file.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"receipt"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.read-receipt"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "exports":["use-case/lending.read-receipt"]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record metric whose required input neither the address nor the loaded record fills reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricWithUnfillableInputReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-waiting",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the waiting loans.","cites":[]}],
             "inputs":[{"name":"borrower","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-waiting"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-waiting","field":"count","label":"Waiting"}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("borrower", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record metric whose required input identifies a record the entry point session holds reports nothing, since the module helper supplies it from the session; the same input with no session reports.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    /// <param name="held">Whether the entry point session holds the branch.</param>
    /// <param name="expected">The number of findings naming the branch input.</param>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void RecordMetricInputTheSessionHoldsReportsNothing(bool held, int expected)
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.RemoveAll(record => record.Id == "entry-point/app");
        model.Records.Add(Rec("entry-point", "entry-point/app", held
            ? """{"kind":"browser","audience":["actor/lending.officer"],"session":{"holds":["aggregate/lending.branch"]}}"""
            : """{"kind":"browser","audience":["actor/lending.officer"]}""", temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-waiting",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the loans waiting at the branch.","cites":[]}],
             "inputs":[{"name":"branch","type":"id","identifies":"aggregate/lending.branch","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-waiting"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-waiting","field":"count","label":"Waiting"}]}
            """));

        Assert.Equal(expected, WithCode(model, "screen-slot-unresolved").Count(finding => finding.Message.Contains("'branch'", StringComparison.Ordinal)));
    }

    /// <summary>Record metrics filled from the address and from the loaded record report nothing, and an optional input nothing fills stays silent.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricsWithFillableInputsReportNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-mine",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the loans.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-state",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the loans in a state.","cites":[]}],
             "inputs":[{"name":"state","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-optional",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the loans with a filter.","cites":[]}],
             "inputs":[{"name":"borrower","origin":"caller","required":false}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-mine", "use-case/lending.count-state", "use-case/lending.count-optional"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-mine","field":"count","label":"Mine"},
                        {"query":"use-case/lending.count-state","field":"count","label":"In state"},
                        {"query":"use-case/lending.count-optional","field":"count","label":"Filtered"}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record line row target whose route needs an address input with no item field of the same name in the line reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordLineRowOpensWithUnfillableAddressReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-shelf",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one shelf.","cites":[]}],
             "inputs":[{"name":"shelfId","origin":"caller"}],
             "outputs":[{"name":"shelfId"},{"name":"copies","type":"list","items":{"fields":[{"name":"copyId"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.copy", "/copies/{copyId}/holds/{holdId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId"}
            """));
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelves/{shelfId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId",
             "lines":[{"field":"copies","columns":[{"field":"copyId"},{"field":"state"}],"rowOpens":"screen/app.copy"}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("holdId", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record line row target whose route fills every address input from the line item fields reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordLineRowOpensWithFillableAddressReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-shelf",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one shelf.","cites":[]}],
             "inputs":[{"name":"shelfId","origin":"caller"}],
             "outputs":[{"name":"shelfId"},{"name":"copies","type":"list","items":{"fields":[{"name":"copyId"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.copy", "/copies/{copyId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId"}
            """));
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelves/{shelfId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId",
             "lines":[{"field":"copies","columns":[{"field":"copyId"},{"field":"state"}],"rowOpens":"screen/app.copy"}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A form field options naming a query the screen does not offer reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormOptionsQueryOutsideOffersReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference","options":{"query":"use-case/lending.list-categories","value":"categoryId","label":"title"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("use-case/lending.list-categories", finding.Message, StringComparison.Ordinal);
        Assert.Contains("does not offer", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form field options value naming no row field reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormOptionsValueOutsideRowsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-categories"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference","options":{"query":"use-case/lending.list-categories","value":"ghost","label":"title"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form field options label naming no row field reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormOptionsLabelOutsideRowsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-categories"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference","options":{"query":"use-case/lending.list-categories","value":"categoryId","label":"ghost"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form field suggestion naming no output field reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormSuggestedByFieldOutsideOutputsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.propose-category"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reason","suggestedBy":{"query":"use-case/lending.propose-category","field":"ghost"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form lookup with a required input nothing supplies reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormLookupInputNothingSuppliesReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.list-categories-needing-company",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the categories.","cites":[]}],
             "inputs":[{"name":"company","origin":"caller"}],
             "outputs":{"include":{"rows":{"fields":[{"name":"categories","type":"list","items":{"fields":[{"name":"categoryId"},{"name":"title"}]}}]}}}}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-categories-needing-company"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference","options":{"query":"use-case/lending.list-categories-needing-company","value":"categoryId","label":"title"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("company", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An options lookup on another page type reports screen-slot-unresolved: only a FormPage fills options.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void LookupOnAnotherPageTypeReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans", "use-case/lending.list-categories"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state","options":{"query":"use-case/lending.list-categories","value":"categoryId","label":"title"}}],
             "empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("only a FormPage", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form line column options value naming no row field reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormLineColumnOptionsValueOutsideRowsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddOrderLookups(model, temp.Path);
        model.Records.Add(Screen(
            "screen/app.order", "/orders/new",
            ["use-case/lending.submit-order", "use-case/lending.list-kinds"],
            "FormPage",
            """
            {"command":"use-case/lending.submit-order",
             "sections":[{"title":"Order","fields":[{"field":"note"}]}],
             "lines":[{"field":"items","columns":[{"field":"kind","options":{"query":"use-case/lending.list-kinds","value":"ghost","label":"kindName"}}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A form with options in its sections and variants and a suggestion filled from the command reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void FormLookupsWithFillableInputsReportNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddCategoryLookups(model, temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.list-categories-for-reference",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the categories for the loan.","cites":[]}],
             "inputs":[{"name":"reference","origin":"caller"}],
             "outputs":{"include":{"rows":{"fields":[{"name":"categories","type":"list","items":{"fields":[{"name":"categoryId"},{"name":"title"}]}}]}}}}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.borrow", "/borrow",
            ["use-case/lending.borrow-copy", "use-case/lending.list-categories", "use-case/lending.propose-category", "use-case/lending.list-categories-for-reference"],
            "FormPage",
            """
            {"command":"use-case/lending.borrow-copy",
             "sections":[{"title":"Loan","fields":[{"field":"reference","options":{"query":"use-case/lending.list-categories-for-reference","value":"categoryId","label":"title"}},{"field":"reason","suggestedBy":{"query":"use-case/lending.propose-category","field":"proposedCategory"}}]}],
             "variants":[{"label":"Rush","command":"use-case/lending.borrow-copy",
                          "sections":[{"title":"Loan","fields":[{"field":"amount","options":{"query":"use-case/lending.list-categories","value":"categoryId","label":"title"}}]}]}],
             "cancelTo":"screen/app.loans"}
            """));
        model.Records.Add(Screen(
            "screen/app.loans", "/loans",
            ["use-case/lending.list-loans"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans",
             "columns":[{"field":"state"}],"empty":"The list holds no loans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A list primary whose only reader input is one file passes with no leads-to form: the page picks the file and mints the key.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithSingleFileInputReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"scan","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A list primary with a file and a text input the page cannot fill reports screen-slot-unresolved: the command needs a form.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithFileAndTextInputsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"scan","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"},{"name":"note","origin":"caller","type":"text"}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'primary'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("runs nowhere in place", finding.Message, StringComparison.Ordinal);
        Assert.Contains("lead to the screen", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A list primary with two file inputs reports screen-slot-unresolved: the page picks one file only.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithTwoFileInputsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"front","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"},{"name":"back","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'primary'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("runs nowhere in place", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A list primary whose only reader input is one list of files passes with no leads-to form: the page picks the files and mints the key.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithFileListInputReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"scans","origin":"caller","type":"list","items":{"type":"file","contentTypes":["image/png"],"maxSize":"5 MB"}}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A list primary whose only reader input is a list of text reports screen-slot-unresolved: the page picks files only.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithTextListInputReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"tags","origin":"caller","type":"list","items":{"type":"text"}}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'primary'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("runs nowhere in place", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A list primary with one file and one server-filled verified claim passes: the server fills the claim, so the page needs no form for it.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithVerifiedClaimBesideFileReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"scan","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"},{"name":"workspace","origin":"verified-claim","verifiedBy":"entry-point/app"}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A list primary with one file and one list of files reports screen-slot-unresolved: the page picks the files of one input only.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ListPrimaryWithFileAndFileListInputsReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        AddUploadCommand(model, temp.Path, """[{"name":"scanId","origin":"caller"},{"name":"scan","origin":"caller","type":"file","contentTypes":["image/png"],"maxSize":"5 MB"},{"name":"scans","origin":"caller","type":"list","items":{"type":"file","contentTypes":["image/png"],"maxSize":"5 MB"}}]""");
        model.Records.Add(Screen(
            "screen/app.inbox", "/inbox",
            ["use-case/lending.list-loans", "use-case/lending.upload-scan"],
            "ListPage",
            """
            {"query":"use-case/lending.list-loans","primary":"use-case/lending.upload-scan",
             "columns":[{"field":"state"}],"empty":"The inbox holds no scans."}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("'primary'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("runs nowhere in place", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record metric whose query input maps to a loaded record field of another name reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricWithMappedInputReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"periodStart"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-lines",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the lines.","cites":[]}],
             "inputs":[{"name":"from","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-lines"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-lines","field":"count","label":"Lines","inputs":{"from":"periodStart"}}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record metric whose inputs key names no query input reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricWithUnknownInputKeyReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"periodStart"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-lines",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the lines.","cites":[]}],
             "inputs":[{"name":"from","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-lines"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-lines","field":"count","label":"Lines","inputs":{"from":"periodStart","ghost":"periodStart"}}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record metric whose mapped field no source holds reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricWithMappedFieldMissingReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"periodStart"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.count-lines",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader counts the lines.","cites":[]}],
             "inputs":[{"name":"from","origin":"caller"}],
             "outputs":[{"name":"count"}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.count-lines"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.count-lines","field":"count","label":"Lines","inputs":{"from":"ghostField"}}]}
            """));

        var findings = WithCode(model, "screen-slot-unresolved");
        Assert.Contains(findings, finding => finding.Message.Contains("ghostField", StringComparison.Ordinal));
    }

    /// <summary>A record line whose row inputs map the opened screen address to an item field of another name reports nothing.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordLineWithMappedRowInputsReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-shelf",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one shelf.","cites":[]}],
             "inputs":[{"name":"shelfId","origin":"caller"}],
             "outputs":[{"name":"shelfId"},{"name":"copies","type":"list","items":{"fields":[{"name":"code"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.box", "/boxes/{box}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId"}
            """));
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelves/{shelfId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId",
             "lines":[{"field":"copies","columns":[{"field":"code"},{"field":"state"}],"rowOpens":"screen/app.box","rowInputs":{"box":"code"}}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record line whose row inputs key names no address input of the opened screen reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordLineWithUnknownRowInputKeyReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-shelf",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one shelf.","cites":[]}],
             "inputs":[{"name":"shelfId","origin":"caller"}],
             "outputs":[{"name":"shelfId"},{"name":"copies","type":"list","items":{"fields":[{"name":"code"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.box", "/boxes/{box}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId"}
            """));
        model.Records.Add(Screen(
            "screen/app.shelf", "/shelves/{shelfId}",
            ["use-case/lending.read-shelf"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-shelf","title":"shelfId",
             "lines":[{"field":"copies","columns":[{"field":"code"},{"field":"state"}],"rowOpens":"screen/app.box","rowInputs":{"box":"code","ghost":"code"}}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A record metric whose field names a list output reports nothing: the tile shows the item count.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricCountingListReportsNothing()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.list-waiting",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the waiting loans.","cites":[]}],
             "inputs":[{"name":"state","origin":"caller"}],
             "outputs":[{"name":"waiting","type":"list","items":{"fields":[{"name":"loanId"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.list-waiting"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.list-waiting","field":"waiting","label":"Waiting"}]}
            """));

        Assert.Empty(WithCode(model, "screen-slot-unresolved"));
    }

    /// <summary>A record metric whose field names neither a scalar output nor a list output reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void RecordMetricWithUnknownFieldReportsUnresolved()
    {
        using var temp = TestCli.Temp("ui-slots");
        var model = BaseModel(temp.Path);
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader reads one loan.","cites":[]}],
             "inputs":[{"name":"loanId","origin":"caller"}],
             "outputs":[{"name":"loanId"},{"name":"state"}]}
            """,
            temp.Path));
        model.Records.Add(Rec("use-case", "use-case/lending.list-waiting",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the waiting loans.","cites":[]}],
             "inputs":[{"name":"state","origin":"caller"}],
             "outputs":[{"name":"waiting","type":"list","items":{"fields":[{"name":"loanId"},{"name":"state"}]}}]}
            """,
            temp.Path));
        model.Records.Add(Screen(
            "screen/app.loan", "/loans/{loanId}",
            ["use-case/lending.read-loan", "use-case/lending.list-waiting"],
            "RecordPage",
            """
            {"query":"use-case/lending.read-loan","title":"loanId",
             "metrics":[{"query":"use-case/lending.list-waiting","field":"ghost","label":"Waiting"}]}
            """));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));
        Assert.Contains("ghost", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Adds the upload command one in-place primary test reads, with the given caller inputs and a minted key.</summary>
    /// <param name="model">The hand-built project model.</param>
    /// <param name="root">The temporary project root, for the record file.</param>
    /// <param name="inputs">The caller inputs JSON array of the upload command.</param>
    static void AddUploadCommand(ProjectModel model, string root, string inputs)
    {
        model.Records.Add(Rec("use-case", "use-case/lending.upload-scan",
            "{\"kind\":\"command\",\"via\":[\"entry-point/app\"],"
            + "\"steps\":[{\"statement\":\"The reader uploads a scan.\",\"cites\":[]}],"
            + "\"inputs\":" + inputs + ","
            + "\"idempotency\":{\"mode\":\"key\",\"key\":\"{scanId}\",\"scope\":\"account\",\"replay\":\"returns-first-result\"}}",
            root));
    }

    /// <summary>Adds the category choices and proposal queries one form lookup test reads.</summary>
    /// <param name="model">The hand-built project model.</param>
    /// <param name="root">The temporary project root, for the record file.</param>
    static void AddCategoryLookups(ProjectModel model, string root)
    {
        model.Records.Add(Rec("use-case", "use-case/lending.list-categories",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the categories.","cites":[]}],
             "outputs":{"include":{"rows":{"fields":[{"name":"categories","type":"list","items":{"fields":[{"name":"categoryId"},{"name":"title"}]}}]}}}}
            """,
            root));
        model.Records.Add(Rec("use-case", "use-case/lending.propose-category",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader proposes a category.","cites":[]}],
             "outputs":[{"name":"proposedCategory"}]}
            """,
            root));
    }

    /// <summary>Adds the order command and kind choices one form lines test reads.</summary>
    /// <param name="model">The hand-built project model.</param>
    /// <param name="root">The temporary project root, for the record file.</param>
    static void AddOrderLookups(ProjectModel model, string root)
    {
        model.Records.Add(Rec("use-case", "use-case/lending.submit-order",
            """
            {"kind":"command","via":["entry-point/app"],
             "steps":[{"statement":"The reader submits an order.","cites":[]}],
             "inputs":[{"name":"note"},{"name":"items","items":{"fields":[{"name":"kind"},{"name":"quantity"}]}}]}
            """,
            root));
        model.Records.Add(Rec("use-case", "use-case/lending.list-kinds",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the kinds.","cites":[]}],
             "outputs":{"include":{"rows":{"fields":[{"name":"kinds","type":"list","items":{"fields":[{"name":"kindId"},{"name":"kindName"}]}}]}}}}
            """,
            root));
    }

    static List<Finding> WithCode(ProjectModel model, string code)
    {
        var findings = new List<Finding>();
        UiSlotChecks.Run(model, findings);
        return findings.Where(finding => finding.Code == code).ToList();
    }

    static void AddRoute(ProjectModel model, string screenId, string address, IReadOnlyList<string> useCases)
    {
        var file = Path.Combine(model.Config.Root, "apps", "web", "src", "routes", "loans", "+page.svelte");

        model.Code.Elements.Add(new MarkedElement(
            CodeKind.FrontendRoute, address, null, file, 3,
            [new CodeMark(screenId, MarkStyle.Xml, MarkVerb.Implements, file, 3)], InTests: false));
        model.Screens.Add(new CodeScreen(
            "web", address, PathText.Relative(model.Config.Root, file),
            [new GeneratedOperation("listLoans", "", "")], useCases, screenId));
    }

    static ProjectModel BaseModel(string root, string? projectYaml = null)
    {
        if (!File.Exists(Path.Combine(root, ".litespec/project.yaml")))
        {
            Directory.CreateDirectory(Path.Combine(root, ".litespec"));
            File.WriteAllText(
                Path.Combine(root, ".litespec/project.yaml"),
                projectYaml ??
                """
                {
                  "owners": ["lending-team"],
                  "frontends": [
                      { "name": "web", "path": "apps/web", "platform": "svelte" }
                    ], "paths": {
                  }
                }
                """);
        }

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec("entry-point", "entry-point/app", """{"kind":"browser","audience":["actor/lending.officer"]}""", root));
        model.Records.Add(Rec("use-case", "use-case/lending.list-loans",
            """
            {"kind":"query","via":["entry-point/app"],
             "steps":[{"statement":"The reader lists the loans.","cites":[]}],
             "inputs":[{"name":"state"},{"name":"borrower"},{"name":"submittedAfter"},{"name":"minAmount"},{"name":"maxAmount"}],
             "outputs":{"include":{"rows":{"fields":[{"name":"loans","type":"list","items":{"fields":[{"name":"loanId"},{"name":"state"},{"name":"amount"}]}}]}}}}
            """,
            root));
        model.Records.Add(Rec("use-case", "use-case/lending.borrow-copy",
            """
            {"kind":"command","via":["entry-point/app"],
             "steps":[{"statement":"The reader borrows a copy.","cites":[]}],
             "inputs":[{"name":"reference"},{"name":"reason"},{"name":"amount"},{"name":"currency"},{"name":"receipt"},{"name":"submittedAt"},{"name":"state"}]}
            """,
            root));

        return model;
    }

    static Record Screen(
        string id,
        string route,
        IReadOnlyList<string> offers,
        string pageType,
        string slotsJson,
        string? customJson = null,
        string? statesJson = null,
        IReadOnlyList<string>? leadsTo = null) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = "Loans",
            File = "screen.md",
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/app\",\"route\":" + JsonSerializer.Serialize(route)
                + ",\"offers\":" + JsonSerializer.Serialize(offers)
                + ",\"serves\":[],\"leadsTo\":" + JsonSerializer.Serialize(leadsTo ?? [])
                + ",\"job\":\"The reader lists the loans and opens one to read it.\""
                + ",\"pageType\":" + JsonSerializer.Serialize(pageType)
                + ",\"slots\":" + slotsJson
                + (customJson is null ? string.Empty : ",\"custom\":" + customJson)
                + (statesJson is null ? string.Empty : ",\"states\":" + statesJson) + "}"),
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

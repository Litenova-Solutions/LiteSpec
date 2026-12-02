using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Configuration;

/// <summary>Proves the project file readers for the UI page types, breadcrumbs, copy and verification settings.</summary>
public sealed class UiConfigTests
{
    /// <summary>A project without ui.pageTypes keeps the baseline set and no custom page type.</summary>
    [Fact(DisplayName = "missing ui.pageTypes reads the baseline set")]
    public void MissingUiPageTypesReadsTheBaselineSet()
    {
        var config = UiPageTypesConfig.Read(Document("{}"));

        Assert.True(config.Baseline);
        Assert.Empty(config.Custom);
    }

    /// <summary>A project stating a custom page type reads every field of the spec.</summary>
    [Fact(DisplayName = "custom page type with nested surfaces reads every field")]
    public void CustomPageTypeWithNestedSurfacesReadsEveryField()
    {
        var config = UiPageTypesConfig.Read(Document(
            """{"ui": {"pageTypes": {"baseline": false, "custom": [{"name": "CanvasPage", "maxWidth": "full", "maxSections": 8, "slots": ["header", "canvas"], "allowNestedSurfaces": true}]}}}"""));

        Assert.False(config.Baseline);

        var spec = Assert.Single(config.Custom);
        Assert.Equal("CanvasPage", spec.Name);
        Assert.Equal("full", spec.MaxWidth);
        Assert.Equal(8, spec.MaxSections);
        Assert.Equal(["header", "canvas"], spec.Slots);
        Assert.True(spec.AllowNestedSurfaces);
    }

    /// <summary>A custom entry without a Page name is skipped, and a baseline outside its shape stays true.</summary>
    [Fact(DisplayName = "custom entry without a Page name is skipped")]
    public void CustomEntryWithoutAPageNameIsSkipped()
    {
        var config = UiPageTypesConfig.Read(Document(
            """{"ui": {"pageTypes": {"baseline": "yes", "custom": [{"name": "canvas"}, {"name": "CanvasPage", "maxWidth": "wide", "maxSections": 0}]}}}"""));

        Assert.True(config.Baseline);

        var spec = Assert.Single(config.Custom);
        Assert.Equal("CanvasPage", spec.Name);
        Assert.Equal("page", spec.MaxWidth);
        Assert.Null(spec.MaxSections);
        Assert.Empty(spec.Slots);
        Assert.False(spec.AllowNestedSurfaces);
    }

    /// <summary>A project without ui.breadcrumbs is rooted at home with the active tab named.</summary>
    [Fact(DisplayName = "missing ui.breadcrumbs reads the home root with the active tab")]
    public void MissingUiBreadcrumbsReadsTheHomeRootWithTheActiveTab()
    {
        var config = UiBreadcrumbsConfig.Read(Document("{}"));

        Assert.Equal("rooted-at-home", config.Mode);
        Assert.True(config.IncludeActiveTab);
    }

    /// <summary>A project stating a section trail without the active tab reads both fields.</summary>
    [Fact(DisplayName = "section trail without the active tab reads both fields")]
    public void SectionTrailWithoutTheActiveTabReadsBothFields()
    {
        var config = UiBreadcrumbsConfig.Read(Document(
            """{"ui": {"breadcrumbs": {"mode": "section-only", "includeActiveTab": false}}}"""));

        Assert.Equal("section-only", config.Mode);
        Assert.False(config.IncludeActiveTab);
    }

    /// <summary>A breadcrumb mode outside its shape reads the home root.</summary>
    [Fact(DisplayName = "breadcrumb mode outside its shape reads the home root")]
    public void BreadcrumbModeOutsideItsShapeReadsTheHomeRoot()
    {
        var config = UiBreadcrumbsConfig.Read(Document("""{"ui": {"breadcrumbs": {"mode": 5}}}"""));

        Assert.Equal("rooted-at-home", config.Mode);
    }

    /// <summary>A project without ui.copy reads sentence-case.</summary>
    [Fact(DisplayName = "missing ui.copy reads sentence-case")]
    public void MissingUiCopyReadsTitleCase()
    {
        var config = UiCopyConfig.Read(Document("{}"));

        Assert.Equal("sentence-case", config.Casing);
    }

    /// <summary>A project stating sentence-case reads sentence-case.</summary>
    [Fact(DisplayName = "sentence-case copy reads sentence-case")]
    public void SentenceCaseCopyReadsSentenceCase()
    {
        var config = UiCopyConfig.Read(Document(
            """{"ui": {"copy": {"casing": "sentence-case"}}}"""));

        Assert.Equal("sentence-case", config.Casing);
    }

    /// <summary>A project stating title-case reads title-case.</summary>
    [Fact(DisplayName = "title-case copy reads title-case")]
    public void TitleCaseCopyReadsTitleCase()
    {
        var config = UiCopyConfig.Read(Document(
            """{"ui": {"copy": {"casing": "title-case"}}}"""));

        Assert.Equal("title-case", config.Casing);
    }

    /// <summary>A casing outside its shape reads sentence-case.</summary>
    [Fact(DisplayName = "casing outside its shape reads sentence-case")]
    public void CasingOutsideItsShapeReadsTitleCase()
    {
        var config = UiCopyConfig.Read(Document("""{"ui": {"copy": {"casing": "upper-case"}}}"""));

        Assert.Equal("sentence-case", config.Casing);
    }

    /// <summary>A project without ui.verification reads the standard profile with no overrides.</summary>
    [Fact(DisplayName = "missing ui.verification reads the standard profile")]
    public void MissingUiVerificationReadsTheStandardProfile()
    {
        var config = UiVerificationConfig.Read(Document("{}"));

        Assert.Equal(UiVerificationProfile.Standard, config.Profile);
        Assert.Equal(8, config.ControlGapPx);
        Assert.Equal(36, config.MinControlPx);
        Assert.Equal("block", config.DefaultLevel);
        Assert.All(config.Checks, check => Assert.Equal("block", check.Value));
        Assert.Equal(UiVerificationConfig.SensorNames.Count, config.Checks.Count);
        Assert.Null(config.HeaderActionCapMax);
        Assert.Empty(config.ExceptRoutes);
    }

    /// <summary>Each density profile reads its gap, control size and default level.</summary>
    /// <param name="profile">The profile name the project file states.</param>
    /// <param name="gap">The expected least gap between controls, in pixels.</param>
    /// <param name="control">The expected least control size, in pixels.</param>
    /// <param name="level">The expected default sensor level.</param>
    [Theory(DisplayName = "density profile reads its gap, control size and default level")]
    [InlineData("compact", 4, 32, "warn")]
    [InlineData("standard", 8, 36, "block")]
    [InlineData("spacious", 12, 40, "block")]
    [InlineData("custom", 8, 36, "block")]
    public void DensityProfileReadsItsMeasures(string profile, int gap, int control, string level)
    {
        var config = UiVerificationConfig.Read(Document(
            $$"""{"ui": {"verification": {"profile": "{{profile}}"} } }"""));

        Assert.Equal(gap, config.ControlGapPx);
        Assert.Equal(control, config.MinControlPx);
        Assert.Equal(level, config.DefaultLevel);
    }

    /// <summary>Per-sensor overrides, a header action cap object and waived routes read as stated, with repeats kept once.</summary>
    [Fact(DisplayName = "sensor overrides, header cap and waived routes read as stated")]
    public void SensorOverridesHeaderCapAndWaivedRoutesReadAsStated()
    {
        var config = UiVerificationConfig.Read(Document(
            """{"ui": {"verification": {"checks": {"overlap": "off", "buttonContrast": "warn", "headerActionCap": {"level": "warn", "maxActions": 6}}, "exceptRoutes": ["loans", "loans/new", "loans"]}}}"""));

        Assert.Equal("off", config.Checks["overlap"]);
        Assert.Equal("warn", config.Checks["buttonContrast"]);
        Assert.Equal("warn", config.Checks["headerActionCap"]);
        Assert.Equal("block", config.Checks["overflowX"]);
        Assert.Equal(6, config.HeaderActionCapMax);
        Assert.Equal(["loans", "loans/new"], config.ExceptRoutes);
    }

    /// <summary>A plain header action cap reads its level with no action cap.</summary>
    [Fact(DisplayName = "plain header action cap reads its level with no cap")]
    public void PlainHeaderActionCapReadsItsLevelWithNoCap()
    {
        var config = UiVerificationConfig.Read(Document(
            """{"ui": {"verification": {"checks": {"headerActionCap": "off"}}}}"""));

        Assert.Equal("off", config.Checks["headerActionCap"]);
        Assert.Null(config.HeaderActionCapMax);
    }

    /// <summary>A sensor level outside its shape reads the profile default.</summary>
    [Fact(DisplayName = "sensor level outside its shape reads the profile default")]
    public void SensorLevelOutsideItsShapeReadsTheProfileDefault()
    {
        var config = UiVerificationConfig.Read(Document(
            """{"ui": {"verification": {"profile": "compact", "checks": {"overlap": 5}}}}"""));

        Assert.Equal("warn", config.Checks["overlap"]);
    }

    /// <summary>A wizard, landing and custom screen with placement, ownership, tabs and steps passes the record schema.</summary>
    /// <param name="fields">The screen fields as JSON.</param>
    [Theory(DisplayName = "wizard, landing and custom screens pass the record schema")]
    [InlineData("""{"route": "/expenses/new", "job": "File an expense.", "pageType": "WizardPage", "placement": "wizard", "wizardSteps": ["Receipt", "Review"], "states": [{"name": "Details", "shows": "The form."}]}""")]
    [InlineData("""{"route": "/welcome", "job": "Welcome the reader.", "pageType": "LandingPage", "placement": "page", "states": [{"name": "Intro", "shows": "The welcome."}]}""")]
    [InlineData("""{"route": "/board", "job": "Move work on the board.", "pageType": "CanvasPage", "placement": "tab", "parentScreen": "screen/lending.loan-list", "tabs": ["Active", "Done"], "states": [{"name": "Board", "shows": "The board."}]}""")]
    public void ExtendedScreensPassTheRecordSchema(string fields)
    {
        Assert.Empty(SchemaProblems(fields));
    }

    /// <summary>A page type without the Page suffix fails the record schema.</summary>
    [Fact(DisplayName = "page type without the Page suffix fails the record schema")]
    public void PageTypeWithoutThePageSuffixFailsTheRecordSchema()
    {
        var problems = SchemaProblems(
            """{"route": "/board", "job": "Move work on the board.", "pageType": "canvas", "states": [{"name": "Board", "shows": "The board."}]}""");

        Assert.NotEmpty(problems);
    }

    /// <summary>A placement outside its set fails the record schema.</summary>
    [Fact(DisplayName = "placement outside its set fails the record schema")]
    public void PlacementOutsideItsSetFailsTheRecordSchema()
    {
        var problems = SchemaProblems(
            """{"route": "/board", "job": "Move work on the board.", "pageType": "ListPage", "placement": "popup", "states": [{"name": "Board", "shows": "The board."}]}""");

        Assert.NotEmpty(problems);
    }

    /// <summary>The field-name constants name the screen fields the schema defines.</summary>
    [Fact(DisplayName = "field-name constants name the screen fields")]
    public void FieldNameConstantsNameTheScreenFields()
    {
        Assert.Equal("pageType", RecordFields.PageType);
        Assert.Equal("placement", RecordFields.Placement);
        Assert.Equal("parentScreen", RecordFields.ParentScreen);
        Assert.Equal("tabs", RecordFields.Tabs);
        Assert.Equal("wizardSteps", RecordFields.WizardSteps);
    }

    /// <summary>Stated verbs merge with the base verbs without a repeated verb, and the selector reads as stated.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "stated verbs merge with the base verbs without repeats")]
    public void StatedVerbsMergeWithTheBaseVerbsWithoutRepeats()
    {
        var config = UiActionsConfig.Read(Document(
            """{"ui": {"actions": {"destructiveVerbs": ["Archive", "purge", "delete"], "destructiveSelector": "[data-variant=danger]"}}}"""));

        Assert.Equal(
            ["delete", "remove", "discard", "revoke", "reverse", "dispose", "close", "archive", "cancel", "purge"],
            config.AllVerbs);
        Assert.Equal("[data-variant=danger]", config.DestructiveSelector);
    }

    /// <summary>A none base with role overrides and acronyms reads every field, and each role reads its override or the base.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "none casing with role overrides and acronyms reads every field")]
    public void NoneCasingWithRoleOverridesAndAcronymsReadsEveryField()
    {
        var config = UiCopyConfig.Read(Document(
            """{"ui": {"copy": {"casing": "none", "buttons": "sentence-case", "headings": "upper-case", "tabs": "title-case", "acronyms": ["PDF", "API"]}}}"""));

        Assert.Equal("none", config.Casing);
        Assert.Equal("sentence-case", config.CasingFor("buttons"));
        Assert.Equal("none", config.CasingFor("headings"));
        Assert.Equal("title-case", config.CasingFor("tabs"));
        Assert.Equal("none", config.CasingFor("breadcrumbs"));
        Assert.Equal(["PDF", "API"], config.Acronyms);
    }

    /// <summary>The project declaration root of one JSON document.</summary>
    /// <param name="json">The document as JSON.</param>
    /// <returns>The parsed root object.</returns>
    static JsonObject Document(string json) => (JsonNode.Parse(json) as JsonObject)!;

    /// <summary>The record schema problems of a screen record holding the fields.</summary>
    /// <param name="fields">The screen fields as JSON.</param>
    /// <returns>The problem messages, empty when the schema accepts the record.</returns>
    static List<string> SchemaProblems(string fields)
    {
        const string SchemaFile = "schemas/record.schema.yaml";
        var record = new JsonObject
        {
            [RecordFields.Type] = "screen",
            [RecordFields.Id] = "screen/lending.loan-list",
            [RecordFields.Title] = "Loan list",
        };

        foreach (var property in (JsonNode.Parse(fields) as JsonObject)!)
        {
            record[property.Key] = property.Value?.DeepClone();
        }

        var schema = RecordText.Read(LiteSpecHome.PathTo(SchemaFile));

        return JsonSchema.Problems(SchemaFile, record, "screen/lending.loan-list", _ => schema);
    }
}

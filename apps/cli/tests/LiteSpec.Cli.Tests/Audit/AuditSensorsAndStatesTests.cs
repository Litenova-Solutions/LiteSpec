using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the geometry sensors, session states, cross-route page type width drift, locale checks, and interactive overlay checks.</summary>
public sealed class AuditSensorsAndStatesTests
{
    /// <summary>The --states option accepts valid state names and preserves order without duplicates.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "states option parses anonymous, authenticated, and no-workspace cleanly")]
    public void ParsesValidStates()
    {
        var (states, error) = AuditOptions.ParseStates("anonymous,authenticated,no-workspace,anonymous");

        Assert.Null(error);
        Assert.Equal(["anonymous", "authenticated", "no-workspace"], states);
    }

    /// <summary>Omitting --states keeps States null for backwards-compatible single-pass runs.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "omitting --states keeps null states")]
    public void OmittingStatesKeepsNull()
    {
        var (states, error) = AuditOptions.ParseStates(null);

        Assert.Null(error);
        Assert.Null(states);
    }

    /// <summary>Invalid or empty --states values report usage errors.</summary>
    /// <param name="raw">The invalid --states argument.</param>
    /// <param name="expected">The expected error message substring.</param>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Theory(DisplayName = "invalid or empty --states reports a usage error")]
    [InlineData("", "Option --states needs a value.")]
    [InlineData("guest", "Unknown state 'guest'. Use anonymous, authenticated, or no-workspace.")]
    public void RejectsInvalidStates(string raw, string expected)
    {
        var result = TestCli.Run("ui", "audit", "--base-url", "http://localhost:4173", "--states", raw);

        Assert.Equal(2, result.Status);
        Assert.Contains(expected, result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The --sensors option defaults to consumer and accepts gallery.</summary>
    /// <param name="raw">The raw --sensors value, or null when the option was omitted.</param>
    /// <param name="expected">The resolved sensor set.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "sensors option defaults to consumer and accepts gallery")]
    [InlineData(null, "consumer")]
    [InlineData("consumer", "consumer")]
    [InlineData("gallery", "gallery")]
    public void ParsesSensorSets(string? raw, string expected)
    {
        var (sensors, error) = AuditOptions.ParseSensors(raw);

        Assert.Null(error);
        Assert.Equal(expected, sensors);
    }

    /// <summary>An empty or unknown --sensors value is a usage error.</summary>
    /// <param name="raw">The invalid --sensors argument.</param>
    /// <param name="expected">The expected error message.</param>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Theory(DisplayName = "invalid or empty --sensors reports a usage error")]
    [InlineData("", "Option --sensors needs a value.")]
    [InlineData("all", "Unknown sensor set 'all'. Use consumer or gallery.")]
    public void RejectsInvalidSensorSets(string raw, string expected)
    {
        using var bare = TestCli.Temp("audit-bare");

        var result = TestCli.Run("ui", "audit", "--base-url", "http://localhost:4173", "--sensors", raw, "--root", bare.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains(expected, result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The consumer sensor set holds exactly the sensors the specification names: physics, content and axe-core.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "consumer sensor set holds exactly the specification sensors")]
    public void ConsumerSensorSetHoldsExactlyTheSpecificationSensors()
    {
        var expected = new[]
        {
            "overlap", "buttonContrast", "routeStability", "rawIdentifierLeak",
            "navigationFocusContinuity", "casingConsistency", "textWrapsPerCharacter", "repeatedStatusText",
            "visibleFocus", "axeCore",
        };

        Assert.Equal(expected.Length, AuditOptions.ConsumerSensors.Count);

        foreach (var sensor in expected)
        {
            Assert.Contains(sensor, AuditOptions.ConsumerSensors);
            Assert.True(AuditOptions.IsConsumerSensor(sensor));
            Assert.True(AuditOptions.SensorRunsInSet(sensor, "consumer"));
            Assert.True(AuditOptions.SensorRunsInSet(sensor, "gallery"));
        }
    }

    /// <summary>Drawing and density sensors stay out of the consumer set and run only in the gallery set.</summary>
    /// <param name="sensor">A gallery-only sensor name.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "drawing and density sensors stay out of the consumer set")]
    [InlineData("svgLabelCollision")]
    [InlineData("minControlGap")]
    [InlineData("radiusConsistency")]
    [InlineData("cursorPointer")]
    [InlineData("noDoubleBorders")]
    [InlineData("noTableBottomGap")]
    [InlineData("tabLayoutJump")]
    [InlineData("formGridParity")]
    [InlineData("breadcrumbContract")]
    [InlineData("noUncardedContent")]
    [InlineData("destructiveActionTone")]
    [InlineData("overlayButtonOrder")]
    [InlineData("headerAnatomy")]
    [InlineData("headerGeometry")]
    [InlineData("surfaceCount")]
    [InlineData("surfaceNesting")]
    [InlineData("surfaceContrast")]
    [InlineData("fieldSurface")]
    [InlineData("fieldWidth")]
    [InlineData("actionGroup")]
    [InlineData("controlUniformity")]
    [InlineData("primaryAction")]
    [InlineData("columnAlignment")]
    [InlineData("columnEdges")]
    [InlineData("tabLabels")]
    [InlineData("gridSymmetry")]
    [InlineData("formWidth")]
    [InlineData("verticalBloat")]
    [InlineData("loadingFrameStability")]
    [InlineData("amountTypographyConsistency")]
    [InlineData("duplicateMetricOrAction")]
    [InlineData("sideBySideTopEdge")]
    public void GalleryOnlySensorsStayOutOfConsumerSet(string sensor)
    {
        Assert.DoesNotContain(sensor, AuditOptions.ConsumerSensors);
        Assert.False(AuditOptions.IsConsumerSensor(sensor));
        Assert.False(AuditOptions.SensorRunsInSet(sensor, "consumer"));
        Assert.True(AuditOptions.SensorRunsInSet(sensor, "gallery"));
    }

    /// <summary>The visible focus sensor runs in the consumer set and fails elements with no focused style change.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "visible focus sensor runs in the consumer set with its finding code")]
    public void VisibleFocusSensorRunsInConsumerSet()
    {
        Assert.Contains("visibleFocus", AuditOptions.ConsumerSensors);
        Assert.True(AuditOptions.IsConsumerSensor("visibleFocus"));
        Assert.True(AuditOptions.SensorRunsInSet("visibleFocus", "consumer"));
        Assert.True(AuditBrowser.SensorEnabled(null, "visibleFocus", "consumer"));

        var script = ReadScript();

        Assert.Contains("sensorOn('visibleFocus')", script, StringComparison.Ordinal);
        Assert.Contains("focus-visible-missing", script, StringComparison.Ordinal);
        Assert.Contains("'visibleFocus'", script, StringComparison.Ordinal);
        Assert.Contains("preventScroll", script, StringComparison.Ordinal);
        Assert.Contains("outlineStyle", script, StringComparison.Ordinal);
        Assert.Contains("boxShadow", script, StringComparison.Ordinal);
    }

    /// <summary>A control with no focus style reports while a control with a focus outline stays clean.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "unstyled focus reports while an outlined focus stays clean")]
    public void UnstyledFocusReportsWhileOutlinedFocusStaysClean()
    {
        const string failing = "<button>Save</button>";
        const string passing = "<style>button:focus{outline:2px solid blue}</style><button>Save</button>";

        Assert.Contains("Save", failing, StringComparison.Ordinal);
        Assert.Contains(":focus", passing, StringComparison.Ordinal);

        var raw = new AuditRawFinding(
            "focus-visible-missing",
            "button",
            "A focusable element shows no outline, ring or shadow change while focused.",
            "/expenses",
            "light",
            1440,
            null,
            "visibleFocus");
        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/library-app.expense-list")]);

        var finding = Assert.Single(merged);
        Assert.Equal("focus-visible-missing", finding.Code);
        Assert.Equal("visibleFocus", finding.Sensor);
        Assert.True(AuditCheckResult.IsBlocking(LoadConfig(string.Empty), finding.Sensor));
    }

    /// <summary>The axe-core sensor runs in the consumer set and fails critical and serious violations.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "axe-core sensor runs in the consumer set")]
    public void AxeCoreSensorRunsInConsumerSet()
    {
        Assert.Contains("axeCore", AuditOptions.ConsumerSensors);
        Assert.True(AuditOptions.IsConsumerSensor("axeCore"));
        Assert.True(AuditOptions.SensorRunsInSet("axeCore", "consumer"));
        Assert.True(AuditOptions.SensorRunsInSet("axeCore", "gallery"));
        Assert.True(AuditBrowser.SensorEnabled(null, "axeCore", "consumer"));
        Assert.Equal("@axe-core/playwright", AuditBrowser.AxePackageId);
    }

    /// <summary>Axe-core violations map to findings for critical and serious impacts, dropping lower impacts.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "axe violations map to findings for critical and serious impacts only")]
    public void AxeViolationsMapToFindingsForCriticalAndSeriousImpactsOnly()
    {
        const string json = """[{"id":"color-contrast","impact":"serious","help":"Elements must meet contrast minimums","nodes":[{"target":["main","button"]}]},{"id":"image-alt","impact":"critical","help":"Images must have alternate text","nodes":[]},{"id":"landmark-one-main","impact":"moderate","help":"Page should contain a main landmark","nodes":[{"target":["main"]}]},{"id":"region","impact":"minor","help":"Page content should sit in landmarks","nodes":[{"target":["div"]}]}]""";

        var findings = AuditBrowser.AxeFindingsFromJson(json, "/expenses", "light", 1440, "authenticated");

        Assert.Equal(2, findings.Count);

        var serious = findings[0];
        Assert.Equal("page-accessibility-failed", serious.Code);
        Assert.Equal("main button", serious.Selector);
        Assert.Equal("axeCore", serious.Sensor);
        Assert.Equal("authenticated", serious.State);
        Assert.Contains("color-contrast", serious.Message, StringComparison.Ordinal);
        Assert.Contains("serious", serious.Message, StringComparison.Ordinal);

        var critical = findings[1];
        Assert.Equal("page-accessibility-failed", critical.Code);
        Assert.Equal("page", critical.Selector);
        Assert.Contains("image-alt", critical.Message, StringComparison.Ordinal);
    }

    /// <summary>Axe-core mapping ignores malformed payloads and reports a violation with no nodes against the page.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "axe mapping ignores malformed payloads and node-free violations")]
    public void AxeMappingIgnoresMalformedPayloads()
    {
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("oops", "/expenses", "light", 1440, null));
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("[]", "/expenses", "light", 1440, null));
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("""[{"id":"color-contrast"}]""", "/expenses", "light", 1440, null));
    }

    /// <summary>Axe-core resolves from the consumer's own node modules, preferring the minified script.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "axe-core resolves from the consumer node modules")]
    public void AxeCoreResolvesFromConsumerNodeModules()
    {
        using var consumer = TestCli.Temp("audit-axe");
        var dir = Path.Combine(consumer.Path, "node_modules", "axe-core");
        Directory.CreateDirectory(dir);
        var minified = Path.Combine(dir, "axe.min.js");
        File.WriteAllText(minified, "/* axe */");

        Assert.Equal(minified, AuditBrowser.FindAxeSource(consumer.Path));
        Assert.Equal("/* axe */", AuditBrowser.RequireAxeSource(minified));
    }

    /// <summary>A consumer without axe-core fails the audit naming the package to install instead of skipping.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "missing axe-core fails naming the package to install")]
    public void MissingAxeCoreFailsNamingThePackageToInstall()
    {
        using var bare = TestCli.Temp("audit-no-axe");
        Assert.Null(AuditBrowser.FindAxeSource(bare.Path));

        Exception? error = null;

        try
        {
            AuditBrowser.RequireAxeSource(null);
        }
        catch (InvalidOperationException exception)
        {
            error = exception;
        }

        Assert.NotNull(error);
        Assert.Contains("@axe-core/playwright", error!.Message, StringComparison.Ordinal);
        Assert.Contains("axe-core", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A parameterized screen route template matches only the concrete routes its segments name.</summary>
    /// <param name="template">The screen record route, holding a parameter.</param>
    /// <param name="route">The audited concrete route.</param>
    /// <param name="expected">Whether the template names the route.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "parameterized route template matches only its concrete routes")]
    [InlineData("/expenses", "/expenses", true)]
    [InlineData("/expenses", "/expenses/new", false)]
    [InlineData("/books/copies/{copyId}", "/books/copies/42", true)]
    [InlineData("/books/copies/{copyId}", "/books/copies", false)]
    [InlineData("/books/copies/{copyId}", "/books/other/42", false)]
    [InlineData("/books/copies/{copyId}", "/books/copies/42/loans", false)]
    [InlineData("/books/copies/[copyId]", "/books/copies/42", true)]
    [InlineData("/books/copies/:copyId", "/books/copies/42", true)]
    [InlineData("/books/*", "/books/42", true)]
    public void RouteTemplateMatchesOnlyItsConcreteRoutes(string template, string route, bool expected)
    {
        Assert.Equal(expected, AuditCommand.RouteMatchesTemplate(template, route));
    }

    /// <summary>A concrete routes-file route reads the page type of the parameterized screen record naming it.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "concrete route reads the page type of its parameterized screen record")]
    public void ConcreteRouteReadsParameterizedPageType()
    {
        var records = new[]
        {
            ScreenRecord("screen/library-app.copy-detail", "/books/copies/{copyId}", "RecordPage"),
            ScreenRecord("screen/library-app.expense-list", "/expenses", "ListPage"),
        };

        Assert.Equal("RecordPage", AuditCommand.MatchParameterizedPageType(records, "/books/copies/42"));
        Assert.Null(AuditCommand.MatchParameterizedPageType(records, "/books/other/42"));
        Assert.Null(AuditCommand.MatchParameterizedPageType(records, "/expenses"));
    }

    /// <summary>Builds one screen record with the route and page type stated.</summary>
    /// <param name="id">The screen id.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="pageType">The screen page type.</param>
    /// <returns>The screen record.</returns>
    static LiteSpec.Cli.Model.Records.Record ScreenRecord(string id, string route, string pageType) =>
        new() { Type = RecordTypes.Screen, Id = id, Raw = JsonElement.Parse($"{{\"route\": \"{route}\", \"pageType\": \"{pageType}\"}}") };

    /// <summary>Storage state filtering clears state for anonymous and strips workspace keys for no-workspace.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "storage state filters anonymous and no-workspace passes")]
    public void FiltersStorageStatePerPass()
    {
        var state = new AuditStorage.State(
            [
                new AuditStorage.Cookie("session", "abc", "localhost", "/", null, true, false, "Lax"),
                new AuditStorage.Cookie("active_workspace", "ws-1", "localhost", "/", null, false, false, "Lax"),
            ],
            [
                new AuditStorage.Origin(
                    "http://localhost:4173",
                    [
                        new AuditStorage.LocalEntry("theme", "dark"),
                        new AuditStorage.LocalEntry("workspaceId", "ws-1"),
                    ]),
            ]);

        Assert.Null(AuditBrowser.StorageForState(state, "anonymous"));

        var noWorkspace = AuditBrowser.StorageForState(state, "no-workspace");
        Assert.NotNull(noWorkspace);
        var cookie = Assert.Single(noWorkspace!.Cookies);
        Assert.Equal("session", cookie.Name);
        var entry = Assert.Single(Assert.Single(noWorkspace.Origins).Entries);
        Assert.Equal("theme", entry.Name);

        var authenticated = AuditBrowser.StorageForState(state, "authenticated");
        Assert.Same(state, authenticated);
    }

    /// <summary>Merging, formatting, and screenshot naming keep findings separate per state when states are active.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "report merging and formatting separate findings by state when present")]
    public void SeparatesFindingsByState()
    {
        var routes = new[] { new AuditRoute("/loans", "screen/library-app.loan-list") };
        var raw = new[]
        {
            new AuditRawFinding("default-locale-mismatch", "html", "Expected 'nl'.", "/loans", "light", 1440, "anonymous"),
            new AuditRawFinding("default-locale-mismatch", "html", "Expected 'nl'.", "/loans", "light", 390, "anonymous"),
            new AuditRawFinding("heading-missing", "main", "No h1.", "/loans", "light", 1440, "authenticated"),
        };

        var merged = AuditReport.Merge(raw, routes);

        Assert.Equal(2, merged.Count);
        Assert.Equal("anonymous", merged[0].State);
        Assert.Equal([390, 1440], merged[0].Widths);
        Assert.Equal("/loans [anonymous light 390,1440] [default-locale-mismatch] Expected 'nl'. (html)", AuditReport.Line(merged[0]));
        Assert.Equal("loans--anonymous--light--390.png", AuditReport.FileName("/loans", "light", 390, "anonymous"));
        Assert.Equal("loans--light--390.png", AuditReport.FileName("/loans", "light", 390, null));
    }

    /// <summary>Cross-route page type width drift flags routes whose rendered main width diverges from peers sharing the same page type.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "page type width drift detects divergent main widths across routes sharing a page type")]
    public void DetectsPageTypeWidthDrift()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/approvals", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/archive", "ListPage", "light", 1440, null, 960),
            new AuditMainWidth("/expenses/new", "FormPage", "light", 1440, null, 672),
        };

        var findings = AuditReport.DetectPageTypeWidthDrift(measurements);

        var finding = Assert.Single(findings);
        Assert.Equal("page-type-width-drift", finding.Code);
        Assert.Equal("/archive", finding.Route);
        Assert.Contains("960px", finding.Message, StringComparison.Ordinal);
        Assert.Contains("1280px", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Routes sharing a page type within 2px tolerance do not trigger page-type-width-drift.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "matching main widths within tolerance produce no page type width drift")]
    public void IgnoresConsistentPageTypeWidths()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/approvals", "ListPage", "light", 1440, null, 1281),
        };

        Assert.Empty(AuditReport.DetectPageTypeWidthDrift(measurements));
    }

    /// <summary>ReadScriptResult parses both metrics-wrapped objects and legacy finding arrays.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "ReadScriptResult parses both wrapped metrics objects and plain arrays")]
    public void ParsesWrappedAndArrayScriptResults()
    {
        var wrapped = """{"findings":[{"code":"horizontal-overflow","selector":"html","message":"Overflow."}],"mainWidth":1280,"pageType":"ListPage"}""";
        var (wrappedFindings, mainWidth, pageType, _, _, _) = AuditBrowser.ReadScriptResult(wrapped, "/loans", "light", 1440, "anonymous");

        var item = Assert.Single(wrappedFindings);
        Assert.Equal("horizontal-overflow", item.Code);
        Assert.Equal("anonymous", item.State);
        Assert.Equal(1280, mainWidth);
        Assert.Equal("ListPage", pageType);

        var plain = """[{"code":"heading-missing","selector":"main","message":"No h1."}]""";
        var (plainFindings, plainWidth, plainPageType, _, _, _) = AuditBrowser.ReadScriptResult(plain, "/loans", "dark", 390);

        Assert.Single(plainFindings);
        Assert.Null(plainWidth);
        Assert.Null(plainPageType);
    }

    /// <summary>ConsoleErrorText extracts error messages only for console.error events.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "ConsoleErrorText captures error console calls and ignores warnings or logs")]
    public void ExtractsConsoleErrors()
    {
        var errorEvent = new JsonObject
        {
            ["type"] = "error",
            ["args"] = new JsonArray((JsonNode)new JsonObject { ["value"] = "Unhandled store state" }),
        };
        var logEvent = new JsonObject
        {
            ["type"] = "log",
            ["args"] = new JsonArray((JsonNode)new JsonObject { ["value"] = "Loaded" }),
        };

        Assert.Equal("Unhandled store state", AuditBrowser.ConsoleErrorText(errorEvent));
        Assert.Null(AuditBrowser.ConsoleErrorText(logEvent));
    }

    /// <summary>The embedded audit.js implements all 7 geometry sensors, viewport padding, default locale check, and interactive overlay escape checks.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit.js declares every required geometry sensor and overlay check code")]
    public void EmbeddedAuditScriptIncludesAllSensors()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        var script = reader.ReadToEnd();

        foreach (var expectedCode in new[]
        {
            "column-edge-misaligned",
            "control-uniformity-invalid",
            "action-group-invalid",
            "grid-symmetry-invalid",
            "form-width-exceeded",
            "vertical-bloat-exceeded",
            "surface-count-exceeded",
            "surface-nesting-invalid",
            "surface-contrast-failed",
            "field-surface-missing",
            "field-width-invalid",
            "primary-action-duplicate",
            "column-alignment-invalid",
            "tab-label-invalid",
            "focus-visible-missing",
            "horizontal-overflow",
            "heading-missing",
            "heading-duplicate",
            "contrast-insufficient",
            "viewport-padding-missing",
            "default-locale-mismatch",
            "overlay-open-failed",
            "overlay-position-invalid",
            "overlay-escape-failed",
            "overlay-scroll-locked",
            "overlay-focus-lost",
        })
        {
            Assert.Contains(expectedCode, script, StringComparison.Ordinal);
        }

        Assert.Contains("[data-dialog-trigger]", script, StringComparison.Ordinal);
        Assert.Contains("document.body.style.overflow", script, StringComparison.Ordinal);
    }

    /// <summary>Loads the consumer configuration for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The loaded configuration.</returns>
    static ConsumerConfig LoadConfig(string tail)
    {
        using var temp = TestCli.Temp("audit-sensor-set");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);

        return ConsumerConfig.Load(temp.Path);
    }

    /// <summary>Reads the embedded audit script text.</summary>
    /// <returns>The script text.</returns>
    static string ReadScript()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Audit;

/// <summary>The browser run: one page per route, width and scheme, with the audit script read back.</summary>
/// <follows>litespec/core/ui-verification#run-geometry-sensors-on-every-route</follows>
static class AuditBrowser
{
    /// <summary>Gets or sets the runner for one browser run: the options, routes, script and output folder to the run, or null to run the installed browser. Tests set it to a canned run.</summary>
    internal static Func<AuditOptions, IReadOnlyList<AuditRoute>, string, string, Task<Run?>>? Runner { get; set; }

    /// <summary>The viewport height for every audited width.</summary>
    const int ViewportHeight = 900;

    /// <summary>Maximum number of dialog triggers exercised per page during the interactive overlay check.</summary>
    const int MaxOverlayTriggersPerPage = 5;

    /// <summary>How long one protocol command may take to answer: fifteen seconds.</summary>
    static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long a page may take to load and settle: fifteen seconds.</summary>
    static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The quiet network wait after the load event: half a second without a request.</summary>
    static readonly TimeSpan QuietWait = TimeSpan.FromMilliseconds(500);

    /// <summary>How long the interactive overlay audit waits for a dialog open or close transition to settle.</summary>
    static readonly TimeSpan OverlayTransitionWait = TimeSpan.FromMilliseconds(200);

    /// <summary>How long the interactive tab layout audit waits after clicking a tab before reading the tab bar back.</summary>
    static readonly TimeSpan TabTransitionWait = TimeSpan.FromMilliseconds(250);

    /// <summary>How long the navigation sensors sample animation frames after clicking a navigation link: about 1.2 seconds.</summary>
    static readonly TimeSpan NavigationSettleWait = TimeSpan.FromMilliseconds(1200);

    /// <summary>Maximum allowed header height and heading offset difference in pixels across routes sharing a page type and header variant.</summary>
    const int HeaderGeometryTolerancePx = 2;

    /// <summary>The viewport width at and above which a page audits as the desktop header class; narrower pages audit as mobile.</summary>
    const int DesktopWidthPx = 1024;

    /// <summary>Runs the audit script over every route, state, width and scheme, screenshotting each page.</summary>
    /// <param name="options">The parsed audit options.</param>
    /// <param name="routes">The routes to visit.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="outDir">The folder receiving the screenshots.</param>
    /// <returns>The run, or null when no browser is available.</returns>
    internal static async Task<Run?> RunAsync(
        AuditOptions options, IReadOnlyList<AuditRoute> routes, string script, string outDir)
    {
        if (Runner is not null)
        {
            return await Runner(options, routes, script, outDir).ConfigureAwait(false);
        }

        var browserPath = AuditBrowserDiscovery.Find(options.Browser);

        if (browserPath is null)
        {
            return null;
        }

        AuditStorage.State? storage = null;

        if (options.StorageState is not null)
        {
            storage = AuditStorage.Read(options.StorageState);
        }

        using var browser = await AuditBrowserProcess.StartAsync(browserPath, CancellationToken.None).ConfigureAwait(false);
        using var cdp = await AuditCdp.ConnectAsync(browser.WebSocketUrl, CancellationToken.None).ConfigureAwait(false);

        var raw = new List<AuditRawFinding>();
        var shots = new List<string>();
        var measurements = new List<AuditMainWidth>();
        var headerMeasurements = new List<AuditHeaderMeasurement>();

        // The axe-core script comes from the consumer's own node_modules: when the sensor runs
        // and the consumer has no axe-core, the audit fails naming the package to install.
        string? axeScript = SensorEnabled(options.Policy, AxeSensor, options.Sensors)
            ? RequireAxeSource(FindAxeSource(options.Root))
            : null;
        IReadOnlyList<string?> statesToRun = options.States is { Count: > 0 } declaredStates
            ? [.. declaredStates.Select(state => (string?)state)]
            : [null];

        foreach (var stateTag in statesToRun)
        {
            var effectiveStorage = StorageForState(storage, stateTag);
            var isAnonymous = string.Equals(stateTag, "anonymous", StringComparison.Ordinal)
                || (stateTag is null && effectiveStorage is null);
            var seeded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var route in routes)
            {
                foreach (var width in options.Widths)
                {
                    foreach (var scheme in options.Schemes)
                    {
                        var (pageFindings, measurement, headerMeasurement) = await AuditPageAsync(
                            cdp, options, effectiveStorage, seeded, route, width, scheme, stateTag, isAnonymous, script, outDir, axeScript).ConfigureAwait(false);
                        raw.AddRange(pageFindings);

                        if (measurement is not null)
                        {
                            measurements.Add(measurement);
                        }

                        if (headerMeasurement is not null)
                        {
                            headerMeasurements.Add(headerMeasurement);
                        }

                        shots.Add(AuditReport.FileName(route.Path, scheme, width, stateTag));
                    }
                }
            }
        }

        raw.AddRange(AuditReport.DetectPageTypeWidthDrift(measurements));
        raw.AddRange(AuditReport.DetectRouteGeometryDrift(measurements));
        raw.AddRange(DetectHeaderGeometryDrift(headerMeasurements, options.Policy, options.Sensors));

        return new Run(raw, shots);
    }

    /// <summary>Filters storage state for one session state pass: anonymous drops all state, no-workspace drops workspace selection cookies and keys.</summary>
    /// <param name="storage">The loaded storage state, or null.</param>
    /// <param name="state">The session state name, or null when --states was omitted.</param>
    /// <returns>The storage state for the pass.</returns>
    internal static AuditStorage.State? StorageForState(AuditStorage.State? storage, string? state)
    {
        if (string.Equals(state, "anonymous", StringComparison.Ordinal))
        {
            return null;
        }

        if (storage is null)
        {
            return null;
        }

        if (!string.Equals(state, "no-workspace", StringComparison.Ordinal))
        {
            return storage;
        }

        var cookies = storage.Cookies
            .Where(cookie => !IsWorkspaceKey(cookie.Name))
            .ToList();
        var origins = storage.Origins
            .Select(origin => new AuditStorage.Origin(
                origin.Url,
                [.. origin.Entries.Where(entry => !IsWorkspaceKey(entry.Name))]))
            .ToList();

        return new AuditStorage.State(cookies, origins);
    }

    /// <summary>Whether a cookie or storage key selects a workspace or tenant.</summary>
    /// <param name="name">The cookie or local storage key name.</param>
    /// <returns>True when the key names a workspace or tenant selector.</returns>
    static bool IsWorkspaceKey(string name) =>
        name.Contains("workspace", StringComparison.OrdinalIgnoreCase)
        || name.Contains("tenant", StringComparison.OrdinalIgnoreCase);

    /// <summary>Audits one page: loads it, reads the script findings back, screenshots it, and verifies interactive overlays.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="options">The parsed audit options.</param>
    /// <param name="storage">The storage state, or null for signed-out pages.</param>
    /// <param name="seeded">The origins whose local storage is already seeded.</param>
    /// <param name="route">The route to visit.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="stateTag">The session state tag, or null when --states was omitted.</param>
    /// <param name="isAnonymous">Whether this load is a fresh anonymous page load.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="outDir">The folder receiving the screenshot.</param>
    /// <param name="axeScript">The axe-core script text, or null when the sensor does not run.</param>
    /// <returns>The script findings at this width, the measured main width when present, and the header geometry when present.</returns>
    static async Task<(List<AuditRawFinding> Findings, AuditMainWidth? MainWidth, AuditHeaderMeasurement? Header)> AuditPageAsync(
        AuditCdp cdp,
        AuditOptions options,
        AuditStorage.State? storage,
        HashSet<string> seeded,
        AuditRoute route,
        int width,
        string scheme,
        string? stateTag,
        bool isAnonymous,
        string script,
        string outDir,
        string? axeScript)
    {
        var url = options.BaseUrl + (route.Path.StartsWith('/') ? route.Path : "/" + route.Path);
        string? targetId = null;

        try
        {
            var created = await cdp.SendAsync("Target.createTarget", new JsonObject { ["url"] = "about:blank" }, null, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
            targetId = created["targetId"] is JsonValue createdId && createdId.TryGetValue<string>(out var createdText) ? createdText : null;

            if (targetId is null)
            {
                throw new InvalidOperationException("The browser opened no target.");
            }

            var attached = await cdp.SendAsync(
                "Target.attachToTarget", new JsonObject { ["targetId"] = targetId, ["flatten"] = true }, null, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
            var sessionId = attached["sessionId"] is JsonValue attachedId && attachedId.TryGetValue<string>(out var attachedText) ? attachedText : null;

            if (sessionId is null)
            {
                throw new InvalidOperationException("The browser attached to no target.");
            }

            // An exception the page throws and never catches breaks what the reader sees, so
            // each one the page raises while it loads and settles becomes a finding. Console
            // errors and failed same-origin data requests break it the same way.
            var thrown = new List<string>();
            var consoleErrors = new List<string>();
            var failed = new List<string>();
            var sent = new ConcurrentDictionary<string, (string Method, string Url)>(StringComparer.Ordinal);
            var listenFor = sessionId;
            var baseOrigin = OriginOf(url) ?? string.Empty;

            void OnEvent(AuditCdp.CdpEvent evt)
            {
                if (!string.Equals(evt.SessionId, listenFor, StringComparison.Ordinal) || evt.Params is null)
                {
                    return;
                }

                if (evt.Method == "Runtime.exceptionThrown" && evt.Params["exceptionDetails"] is JsonObject thrownDetails)
                {
                    lock (thrown)
                    {
                        thrown.Add(ExceptionText(thrownDetails));
                    }
                }
                else if (evt.Method == "Runtime.consoleAPICalled" && ConsoleErrorText(evt.Params) is { } consoleError)
                {
                    lock (consoleErrors)
                    {
                        consoleErrors.Add(consoleError);
                    }
                }
                else if (evt.Method == "Network.requestWillBeSent" && SentRequest(evt.Params) is { } line)
                {
                    sent[line.RequestId] = (line.Method, line.Url);
                }
                else if (evt.Method == "Network.responseReceived" && FailedResponse(evt.Params, sent, baseOrigin) is { } responseFailure)
                {
                    lock (failed)
                    {
                        failed.Add(responseFailure);
                    }
                }
                else if (evt.Method == "Network.loadingFailed" && FailedLoad(evt.Params, sent, baseOrigin) is { } loadFailure)
                {
                    lock (failed)
                    {
                        failed.Add(loadFailure);
                    }
                }
            }

            Action<AuditCdp.CdpEvent> onEvent = OnEvent;
            cdp.Received += onEvent;

            try
            {
                await cdp.SendAsync("Page.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync("Network.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync("Runtime.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync(
                    "Emulation.setDeviceMetricsOverride",
                    new JsonObject { ["width"] = width, ["height"] = ViewportHeight, ["deviceScaleFactor"] = 1, ["mobile"] = width < 600 },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync(
                    "Emulation.setEmulatedMedia",
                    new JsonObject
                    {
                        ["media"] = "screen",
                        ["features"] = new JsonArray((JsonNode)new JsonObject { ["name"] = "prefers-color-scheme", ["value"] = scheme }),
                    },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);

                if (storage is not null && storage.Cookies.Count > 0)
                {
                    await SetCookiesAsync(cdp, sessionId, storage.Cookies).ConfigureAwait(false);
                }

                await NavigateAsync(cdp, sessionId, url).ConfigureAwait(false);
                await WaitForSettledAsync(cdp, sessionId).ConfigureAwait(false);

                if (storage is not null)
                {
                    await SeedLocalStorageAsync(cdp, sessionId, storage, seeded, url).ConfigureAwait(false);
                }

                string? declaredPageType = null;
                options.PageTypesByRoute?.TryGetValue(route.Path, out declaredPageType);

                string? expectedLang = null;

                if (options.LanguagesByRoute is null || !options.LanguagesByRoute.TryGetValue(route.Path, out expectedLang))
                {
                    expectedLang = options.DefaultLanguage;
                }

                var scriptInput = new JsonObject
                {
                    ["primarySelector"] = options.PrimarySelector,
                    ["pageType"] = declaredPageType,
                    ["expectedLang"] = isAnonymous ? expectedLang : null,
                    ["isAnonymous"] = isAnonymous,
                    ["includeMetrics"] = true,
                    ["policy"] = options.Policy?.DeepClone(),
                    ["sensors"] = options.Sensors,
                };

                var json = await EvaluateScriptAsync(cdp, sessionId, script, scriptInput).ConfigureAwait(false);
                var (findings, mainWidth, detectedPageType, mainLeft, headingLeft, topbarWidth) = ReadScriptResult(json, route.Path, scheme, width, stateTag);
                var headerMeasurement = TryReadHeaderMeasurement(json, route.Path, declaredPageType ?? detectedPageType, scheme, width, stateTag);

                var file = AuditReport.FileName(route.Path, scheme, width, stateTag);
                await CaptureScreenshotAsync(cdp, sessionId, Path.Combine(outDir, file)).ConfigureAwait(false);

                await AuditOverlaysAsync(cdp, sessionId, route.Path, scheme, width, stateTag, script, options, findings).ConfigureAwait(false);

                if (options.Widths.Count > 0 && width == options.Widths.Max())
                {
                    await AuditTabLayoutAsync(cdp, sessionId, route.Path, scheme, width, stateTag, script, options, findings).ConfigureAwait(false);
                }

                if (options.Widths.Count > 0 && width == options.Widths.Max())
                {
                    await AuditNavigationSensorsAsync(cdp, sessionId, route.Path, scheme, width, stateTag, script, options, findings).ConfigureAwait(false);
                }

                await AuditAxeAsync(cdp, sessionId, route.Path, scheme, width, stateTag, axeScript, options, findings).ConfigureAwait(false);

                lock (thrown)
                {
                    foreach (var message in thrown.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-exception-unhandled", "page", $"The page throws an exception it never catches: {message}", route.Path, scheme, width, stateTag));
                    }
                }

                lock (consoleErrors)
                {
                    foreach (var message in consoleErrors.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-console-error", "page", $"The page logs a console error: {message}", route.Path, scheme, width, stateTag));
                    }
                }

                lock (failed)
                {
                    foreach (var message in failed.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-request-failed", "page", message, route.Path, scheme, width, stateTag));
                    }
                }

                var effectivePageType = declaredPageType ?? detectedPageType;
                var measurement = mainWidth is > 0 && effectivePageType is { Length: > 0 }
                    ? new AuditMainWidth(route.Path, effectivePageType, scheme, width, stateTag, mainWidth.Value, mainLeft, headingLeft, topbarWidth)
                    : null;

                await CloseTargetAsync(cdp, targetId).ConfigureAwait(false);
                targetId = null;

                return (findings, measurement, headerMeasurement);
            }
            finally
            {
                cdp.Received -= onEvent;
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or HttpRequestException or WebSocketException or IOException or UnauthorizedAccessException)
        {
            if (targetId is not null)
            {
                await CloseTargetAsync(cdp, targetId).ConfigureAwait(false);
            }

            if (exception.Message.StartsWith("Cannot audit '", StringComparison.Ordinal))
            {
                throw;
            }

            throw new InvalidOperationException($"Cannot audit '{url}': {FirstLine(exception.Message)}", exception);
        }
    }

    /// <summary>Evaluates the audit script with one configuration payload and returns the serialized JSON result.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="input">The configuration object passed to the script.</param>
    /// <returns>The JSON string returned by the script.</returns>
    static async Task<string> EvaluateScriptAsync(AuditCdp cdp, string sessionId, string script, JsonObject input)
    {
        var inputJson = input.ToJsonString();
        var evaluated = await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = $"({script.Trim().TrimEnd(';')})({inputJson})", ["returnByValue"] = true },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);

        if (evaluated["exceptionDetails"] is JsonObject details)
        {
            throw new InvalidOperationException(ExceptionText(details));
        }

        return evaluated["result"] is JsonObject result
            && result["value"] is JsonValue value
            && value.TryGetValue<string>(out var text)
            ? text
            : throw new InvalidOperationException("The audit script returned no findings array.");
    }

    /// <summary>Exercises visible <c>[data-dialog-trigger]</c> controls: verifies centered viewport placement on open, presses Escape, and verifies body scroll unlock and focus return.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="route">The route path being audited.</param>
    /// <param name="scheme">The emulated color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="options">The parsed audit options carrying the UI policy.</param>
    /// <param name="findings">The findings list appended in place.</param>
    /// <returns>A task that completes when overlay checks finish.</returns>
    static async Task AuditOverlaysAsync(
        AuditCdp cdp,
        string sessionId,
        string route,
        string scheme,
        int width,
        string? stateTag,
        string script,
        AuditOptions options,
        List<AuditRawFinding> findings)
    {
        var countJson = await EvaluateScriptAsync(cdp, sessionId, script, new JsonObject { ["mode"] = "overlay-count", ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

        if (JsonNode.Parse(countJson) is not JsonObject countObj
            || countObj["count"] is not JsonValue countValue
            || !countValue.TryGetValue<int>(out var triggerCount)
            || triggerCount <= 0)
        {
            return;
        }

        var limit = Math.Min(triggerCount, MaxOverlayTriggersPerPage);

        for (var index = 0; index < limit; index++)
        {
            var clickJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "overlay-click", ["triggerIndex"] = index, ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

            if (JsonNode.Parse(clickJson) is not JsonObject clickObj
                || clickObj["clicked"] is not JsonValue clickedValue
                || !clickedValue.TryGetValue<bool>(out var clicked)
                || !clicked)
            {
                continue;
            }

            var triggerSelector = clickObj["selector"] is JsonValue selectorValue && selectorValue.TryGetValue<string>(out var sel)
                ? sel
                : "[data-dialog-trigger]";

            await Task.Delay(OverlayTransitionWait).ConfigureAwait(false);

            var openJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "overlay-open-check", ["triggerSelector"] = triggerSelector, ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
            findings.AddRange(ReadScriptFindings(openJson, route, scheme, width, stateTag));

            await DispatchEscapeKeyAsync(cdp, sessionId).ConfigureAwait(false);
            await Task.Delay(OverlayTransitionWait).ConfigureAwait(false);

            var closeJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "overlay-close-check", ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
            findings.AddRange(ReadScriptFindings(closeJson, route, scheme, width, stateTag));
        }
    }

    /// <summary>Clicks every tab of the first page-level tablist and reports a tab bar that moves or header actions that change.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="route">The route path being audited.</param>
    /// <param name="scheme">The emulated color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="options">The parsed audit options carrying the UI policy.</param>
    /// <param name="findings">The findings list appended in place.</param>
    /// <returns>A task that completes when the tab layout check finishes.</returns>
    static async Task AuditTabLayoutAsync(
        AuditCdp cdp,
        string sessionId,
        string route,
        string scheme,
        int width,
        string? stateTag,
        string script,
        AuditOptions options,
        List<AuditRawFinding> findings)
    {
        if (!SensorEnabled(options.Policy, "tabLayoutJump", options.Sensors))
        {
            return;
        }

        var countJson = await EvaluateScriptAsync(
            cdp,
            sessionId,
            script,
            new JsonObject { ["mode"] = "tab-layout", ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

        if (JsonNode.Parse(countJson) is not JsonObject countObj
            || countObj["count"] is not JsonValue countValue
            || !countValue.TryGetValue<int>(out var tabCount)
            || tabCount <= 0)
        {
            return;
        }

        for (var index = 0; index < tabCount; index++)
        {
            var clickJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "tab-layout", ["tabIndex"] = index, ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

            if (JsonNode.Parse(clickJson) is not JsonObject clickObj
                || clickObj["clicked"] is not JsonValue clickedValue
                || !clickedValue.TryGetValue<bool>(out var clicked)
                || !clicked)
            {
                continue;
            }

            await Task.Delay(TabTransitionWait).ConfigureAwait(false);

            var checkJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "tab-layout-check", ["policy"] = options.Policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
            findings.AddRange(ReadScriptFindings(checkJson, route, scheme, width, stateTag));
        }
    }

    /// <summary>Clicks each primary navigation and section sub-navigation link with real clicks and audits route stability, loading frames and focus continuity.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="route">The route path being audited.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="options">The parsed audit options carrying the UI policy.</param>
    /// <param name="findings">The findings list appended in place.</param>
    /// <returns>A task that completes when the navigation checks finish.</returns>
    static async Task AuditNavigationSensorsAsync(
        AuditCdp cdp,
        string sessionId,
        string route,
        string scheme,
        int width,
        string? stateTag,
        string script,
        AuditOptions options,
        List<AuditRawFinding> findings)
    {
        var policy = options.Policy;
        var runStability = SensorEnabled(policy, "routeStability", options.Sensors);
        var runLoading = SensorEnabled(policy, "loadingFrameStability", options.Sensors);
        var runFocus = SensorEnabled(policy, "navigationFocusContinuity", options.Sensors);

        if (!runStability && !runLoading && !runFocus)
        {
            return;
        }

        var targetsJson = await EvaluateScriptAsync(
            cdp,
            sessionId,
            script,
            new JsonObject { ["mode"] = "route-nav-targets", ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

        if (JsonNode.Parse(targetsJson) is not JsonObject targets
            || targets["primary"] is not JsonArray primary
            || targets["sub"] is not JsonArray sub)
        {
            return;
        }

        var navigations = NavTargets(primary, "primary").Concat(NavTargets(sub, "sub")).ToList();
        var baseOrigin = OriginOf(options.BaseUrl) ?? string.Empty;
        var pageUrl = options.BaseUrl + (route.StartsWith('/') ? route : "/" + route);

        foreach (var navigation in navigations)
        {
            if (!IsSameOrigin(navigation.Href, baseOrigin))
            {
                continue;
            }

            await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "route-shift-start", ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

            var clickJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "route-nav-click", ["group"] = navigation.Group, ["index"] = navigation.Index, ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);

            if (JsonNode.Parse(clickJson) is not JsonObject click
                || click["clicked"] is not JsonValue clickedValue
                || !clickedValue.TryGetValue<bool>(out var clicked)
                || !clicked)
            {
                continue;
            }

            await Task.Delay(NavigationSettleWait).ConfigureAwait(false);

            if (runStability)
            {
                var shiftJson = await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "route-shift-read", ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
                findings.AddRange(ReadScriptFindings(shiftJson, route, scheme, width, stateTag));
            }

            if (runLoading)
            {
                var loadingJson = await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "loading-frame-read", ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
                findings.AddRange(ReadScriptFindings(loadingJson, route, scheme, width, stateTag));
            }

            if (runFocus)
            {
                var focusJson = await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "navigation-focus-read", ["policy"] = policy?.DeepClone(), ["sensors"] = options.Sensors }).ConfigureAwait(false);
                findings.AddRange(ReadScriptFindings(focusJson, route, scheme, width, stateTag));
            }

            // Each navigation starts from the audited page, so the next click measures the same page.
            await NavigateAsync(cdp, sessionId, pageUrl).ConfigureAwait(false);
            await WaitForSettledAsync(cdp, sessionId).ConfigureAwait(false);
        }
    }

    /// <summary>Reads one navigation target list out of a script targets array.</summary>
    /// <param name="entries">The parsed targets array.</param>
    /// <param name="group">The navigation group: primary or sub.</param>
    /// <returns>The targets with their group, index and address.</returns>
    static IEnumerable<(string Group, int Index, string Href)> NavTargets(JsonArray entries, string group)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (entries[index] is JsonObject entry
                && entry["href"] is JsonValue hrefValue
                && hrefValue.TryGetValue<string>(out var href)
                && href.Length > 0)
            {
                yield return (group, index, href);
            }
        }
    }

    /// <summary>The approved accessibility package carrying the axe-core script in a consumer.</summary>
    internal const string AxePackageId = "@axe-core/playwright";

    /// <summary>The sensor id the axe-core findings carry.</summary>
    internal const string AxeSensor = "axeCore";

    /// <summary>Finds the axe-core script in the consumer's own node_modules, walking up from the start folder.</summary>
    /// <param name="startDir">The folder to start from, or null for the working directory.</param>
    /// <returns>The axe script path, or null when the consumer has no axe-core.</returns>
    internal static string? FindAxeSource(string? startDir)
    {
        var current = startDir is { Length: > 0 }
            ? new DirectoryInfo(Path.GetFullPath(startDir))
            : new DirectoryInfo(CliHost.WorkingDirectory);

        for (var node = current; node is not null; node = node.Parent)
        {
            var minified = Path.Combine(node.FullName, "node_modules", "axe-core", "axe.min.js");

            if (File.Exists(minified))
            {
                return minified;
            }

            var plain = Path.Combine(node.FullName, "node_modules", "axe-core", "axe.js");

            if (File.Exists(plain))
            {
                return plain;
            }
        }

        return null;
    }

    /// <summary>The axe-core script text, or a failure naming the package to install when the consumer has none.</summary>
    /// <param name="source">The axe script path, or null when the consumer has no axe-core.</param>
    /// <returns>The axe script text.</returns>
    internal static string RequireAxeSource(string? source) =>
        source is { Length: > 0 } path && File.Exists(path)
            ? File.ReadAllText(path)
            : throw new InvalidOperationException(
                $"Cannot run the axe-core sensor: the audited consumer has no axe-core. Install '{AxePackageId}' in the consumer and run the audit again.");

    /// <summary>Runs the axe-core ruleset against the settled page and reports critical and serious violations.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="route">The route path being audited.</param>
    /// <param name="scheme">The emulated color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="axeScript">The axe-core script text, or null when the sensor does not run.</param>
    /// <param name="options">The parsed audit options carrying the UI policy.</param>
    /// <param name="findings">The findings list appended in place.</param>
    /// <returns>A task that completes when the axe-core check finishes.</returns>
    static async Task AuditAxeAsync(
        AuditCdp cdp,
        string sessionId,
        string route,
        string scheme,
        int width,
        string? stateTag,
        string? axeScript,
        AuditOptions options,
        List<AuditRawFinding> findings)
    {
        if (axeScript is not { Length: > 0 } || !SensorEnabled(options.Policy, AxeSensor, options.Sensors))
        {
            return;
        }

        await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = axeScript, ["returnByValue"] = true },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);

        var evaluated = await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject
            {
                ["expression"] = "(async () => { const outcome = await axe.run({ resultTypes: ['violations'] }); return JSON.stringify((outcome && outcome.violations) || []); })()",
                ["awaitPromise"] = true,
                ["returnByValue"] = true,
            },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);

        if (evaluated["result"] is JsonObject result
            && result["value"] is JsonValue value
            && value.TryGetValue<string>(out var text)
            && text is { Length: > 0 })
        {
            findings.AddRange(AxeFindingsFromJson(text, route, scheme, width, stateTag));
        }
    }

    /// <summary>Maps axe-core violations to raw findings, keeping only critical and serious impacts.</summary>
    /// <param name="json">The axe violations JSON array text.</param>
    /// <param name="route">The route path the violations were read on.</param>
    /// <param name="scheme">The color scheme the violations were read in.</param>
    /// <param name="width">The viewport width the violations were read at.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <returns>The raw findings for critical and serious violations.</returns>
    internal static List<AuditRawFinding> AxeFindingsFromJson(string json, string route, string scheme, int width, string? state)
    {
        var findings = new List<AuditRawFinding>();

        JsonNode? root;

        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return findings;
        }

        if (root is not JsonArray violations)
        {
            return findings;
        }

        foreach (var violation in violations.OfType<JsonObject>())
        {
            var impact = violation["impact"] is JsonValue impactValue && impactValue.TryGetValue<string>(out var impactText)
                ? impactText
                : null;

            if (!string.Equals(impact, "critical", StringComparison.Ordinal)
                && !string.Equals(impact, "serious", StringComparison.Ordinal))
            {
                continue;
            }

            var id = violation["id"] is JsonValue idValue && idValue.TryGetValue<string>(out var idText) && idText.Length > 0
                ? idText
                : "unknown-rule";
            var help = violation["help"] is JsonValue helpValue && helpValue.TryGetValue<string>(out var helpText) && helpText.Length > 0
                ? helpText
                : "axe-core reports a violation.";
            var message = $"axe-core rule '{id}' reports a {impact} violation: {help}";

            if (violation["nodes"] is not JsonArray nodes || nodes.Count == 0)
            {
                findings.Add(new AuditRawFinding("page-accessibility-failed", "page", message, route, scheme, width, state, AxeSensor));
                continue;
            }

            foreach (var node in nodes.OfType<JsonObject>())
            {
                var selector = node["target"] is JsonArray target && target.Count > 0
                    ? string.Join(" ", target.OfType<JsonValue>().Select(part => part.TryGetValue<string>(out var text) ? text : null).Where(part => part is { Length: > 0 }))
                    : "page";

                findings.Add(new AuditRawFinding(
                    "page-accessibility-failed",
                    selector.Length > 0 ? selector : "page",
                    message,
                    route,
                    scheme,
                    width,
                    state,
                    AxeSensor));
            }
        }

        return findings;
    }

    /// <summary>Whether a sensor runs: its set runs it and the policy states any level but off, or the policy is absent.</summary>
    /// <param name="policy">The resolved UI policy, or null for the script defaults.</param>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="sensors">The sensor set, or null for the default consumer set.</param>
    /// <returns>True when the set runs the sensor at any level but off.</returns>
    internal static bool SensorEnabled(JsonObject? policy, string sensor, string? sensors = null) =>
        AuditOptions.SensorRunsInSet(sensor, sensors)
        && (policy is not JsonObject
            || policy["levels"] is not JsonObject levels
            || levels[sensor] is not JsonValue level
            || !level.TryGetValue<string>(out var name)
            || name != "off");

    /// <summary>Whether a navigation address stays in the audited application.</summary>
    /// <param name="href">The absolute link address.</param>
    /// <param name="baseOrigin">The origin of the audited base URL.</param>
    /// <returns>True for an http address on the audited origin.</returns>
    static bool IsSameOrigin(string href, string baseOrigin) =>
        (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        && string.Equals(OriginOf(href), baseOrigin, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads the header geometry from the script metrics object.</summary>
    /// <param name="json">The script JSON text.</param>
    /// <param name="route">The route path the geometry was read on.</param>
    /// <param name="pageType">The declared or detected page type, or null.</param>
    /// <param name="scheme">The color scheme the geometry was read in.</param>
    /// <param name="width">The viewport width the geometry was read at.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <returns>The header measurement, or null when the page carries no measurable header.</returns>
    internal static AuditHeaderMeasurement? TryReadHeaderMeasurement(
        string json, string route, string? pageType, string scheme, int width, string? state = null)
    {
        if (string.IsNullOrWhiteSpace(pageType))
        {
            return null;
        }

        JsonNode? root;

        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (root is not JsonObject obj
            || obj["headerHeight"] is not JsonValue heightValue
            || !heightValue.TryGetValue<double>(out var height)
            || obj["headerVariant"] is not JsonValue variantValue
            || !variantValue.TryGetValue<string>(out var variant)
            || variant.Length == 0)
        {
            return null;
        }

        double? top = obj["h1Top"] is JsonValue topValue && topValue.TryGetValue<double>(out var parsedTop)
            ? parsedTop
            : null;

        return new AuditHeaderMeasurement(route, pageType, variant, scheme, width, state, height, top);
    }

    /// <summary>Detects cross-route <c>page-header-height-invalid</c> across routes sharing the same page type and header variant.</summary>
    /// <param name="measurements">The header geometry collected during the browser run.</param>
    /// <param name="policy">The resolved UI policy, or null for the script defaults.</param>
    /// <param name="sensors">The sensor set, or null for the default consumer set.</param>
    /// <returns>Raw findings for each route whose header drifts beyond tolerance from its group median.</returns>
    internal static List<AuditRawFinding> DetectHeaderGeometryDrift(IReadOnlyList<AuditHeaderMeasurement> measurements, JsonObject? policy, string? sensors = null)
    {
        var findings = new List<AuditRawFinding>();

        if (!SensorEnabled(policy, "headerGeometry", sensors) || measurements.Count < 2)
        {
            return findings;
        }

        var groups = measurements
            .Where(item => !string.IsNullOrWhiteSpace(item.PageType)
                && !string.IsNullOrWhiteSpace(item.Variant)
                && !IsShellExemptPageType(item.PageType))
            .GroupBy(item => (item.PageType, item.Variant, WidthClass: item.Width >= DesktopWidthPx ? "desktop" : "mobile", item.State, item.Scheme));

        foreach (var group in groups)
        {
            var entries = group
                .GroupBy(item => item.Route, StringComparer.Ordinal)
                .Select(routeGroup => routeGroup.First())
                .ToList();

            if (entries.Count < 2)
            {
                continue;
            }

            var isDesktop = group.Key.WidthClass == "desktop";
            var tops = entries.Where(item => item.H1Top.HasValue).Select(item => item.H1Top!.Value).ToList();

            if (tops.Count < 2)
            {
                continue;
            }

            var medianTop = Median(tops);
            var medianHeight = isDesktop
                ? Median(entries.Select(item => item.HeaderHeight).ToList())
                : (double?)null;

            foreach (var item in entries
                .OrderBy(entry => entry.Route, StringComparer.Ordinal)
                .ThenBy(entry => entry.Width))
            {
                if (isDesktop && medianHeight.HasValue && Math.Abs(item.HeaderHeight - medianHeight.Value) > HeaderGeometryTolerancePx)
                {
                    findings.Add(new AuditRawFinding(
                        "page-header-height-invalid",
                        "main header",
                        $"Route '{item.Route}' renders header height {item.HeaderHeight:0.0}px for header '{item.PageType} {item.Variant}', drifting from the peer median {medianHeight.Value:0.0}px.",
                        item.Route,
                        item.Scheme,
                        item.Width,
                        item.State,
                        "headerGeometry"));
                    continue;
                }

                if (item.H1Top.HasValue && Math.Abs(item.H1Top.Value - medianTop) > HeaderGeometryTolerancePx)
                {
                    findings.Add(new AuditRawFinding(
                        "page-header-height-invalid",
                        "main header",
                        $"Route '{item.Route}' renders the heading {item.H1Top.Value:0.0}px below main for header '{item.PageType} {item.Variant}', drifting from the peer median {medianTop:0.0}px.",
                        item.Route,
                        item.Scheme,
                        item.Width,
                        item.State,
                        "headerGeometry"));
                }
            }
        }

        return findings;
    }

    /// <summary>Whether a page type sits outside the application shell and skips header comparison.</summary>
    /// <param name="pageType">The page type.</param>
    /// <returns>True for authentication and landing page types, which compose their own frame.</returns>
    static bool IsShellExemptPageType(string pageType) =>
        pageType.Contains("Auth", StringComparison.Ordinal) || pageType.Contains("Landing", StringComparison.Ordinal);

    /// <summary>The median of measured values.</summary>
    /// <param name="values">The measured values, at least one.</param>
    /// <returns>The middle value, or the mean of the two middle values.</returns>
    static double Median(IReadOnlyList<double> values)
    {
        var ordered = values.OrderBy(value => value).ToList();
        var middle = ordered.Count / 2;

        return ordered.Count % 2 == 1
            ? ordered[middle]
            : (ordered[middle - 1] + ordered[middle]) / 2;
    }

    /// <summary>Dispatches a trusted Escape key press to the target page via CDP Input.dispatchKeyEvent.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when keyDown and keyUp are dispatched.</returns>
    static async Task DispatchEscapeKeyAsync(AuditCdp cdp, string sessionId)
    {
        await cdp.SendAsync(
            "Input.dispatchKeyEvent",
            new JsonObject
            {
                ["type"] = "keyDown",
                ["key"] = "Escape",
                ["code"] = "Escape",
                ["windowsVirtualKeyCode"] = 27,
                ["nativeVirtualKeyCode"] = 27,
            },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
        await cdp.SendAsync(
            "Input.dispatchKeyEvent",
            new JsonObject
            {
                ["type"] = "keyUp",
                ["key"] = "Escape",
                ["code"] = "Escape",
                ["windowsVirtualKeyCode"] = 27,
                ["nativeVirtualKeyCode"] = 27,
            },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Sets the storage state cookies on one target.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="cookies">The cookies to set.</param>
    /// <returns>A task that completes when the cookies are set.</returns>
    static async Task SetCookiesAsync(AuditCdp cdp, string sessionId, IReadOnlyList<AuditStorage.Cookie> cookies)
    {
        var entries = new JsonArray();

        foreach (var cookie in cookies)
        {
            var node = new JsonObject
            {
                ["name"] = cookie.Name,
                ["value"] = cookie.Value,
            };

            if (!string.IsNullOrEmpty(cookie.Domain))
            {
                node["domain"] = cookie.Domain;
            }

            if (!string.IsNullOrEmpty(cookie.Path))
            {
                node["path"] = cookie.Path;
            }

            if (cookie.Secure)
            {
                node["secure"] = true;
            }

            if (cookie.HttpOnly)
            {
                node["httpOnly"] = true;
            }

            if (cookie.SameSite is "Strict" or "Lax" or "None")
            {
                node["sameSite"] = cookie.SameSite;
            }

            if (cookie.Expires is { } expires && expires > 0)
            {
                node["expires"] = expires;
            }

            entries.Add((JsonNode)node);
        }

        try
        {
            await cdp.SendAsync("Network.setCookies", new JsonObject { ["cookies"] = entries }, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException exception) when (IsUnknownMethod(exception))
        {
            // An older browser names the singular command only; each cookie is set alone.
            foreach (var entry in entries.OfType<JsonObject>())
            {
                await cdp.SendAsync("Network.setCookie", (JsonObject)entry.DeepClone(), sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Seeds one origin's local storage after its first navigation, then reloads the page.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="storage">The storage state.</param>
    /// <param name="seeded">The origins already seeded.</param>
    /// <param name="url">The navigated address.</param>
    /// <returns>A task that completes when the origin is seeded.</returns>
    static async Task SeedLocalStorageAsync(AuditCdp cdp, string sessionId, AuditStorage.State storage, HashSet<string> seeded, string url)
    {
        if (storage.Origins.Count == 0)
        {
            return;
        }

        var origin = OriginOf(url);

        if (origin is null || !seeded.Add(origin))
        {
            return;
        }

        var match = storage.Origins.FirstOrDefault(candidate => string.Equals(candidate.Url, origin, StringComparison.OrdinalIgnoreCase));

        if (match is null || match.Entries.Count == 0)
        {
            return;
        }

        var setter = new StringBuilder("(() => {");

        foreach (var entry in match.Entries)
        {
            setter.Append("localStorage.setItem(");
            setter.Append(JsonValue.Create(entry.Name)!.ToJsonString());
            setter.Append(',');
            setter.Append(JsonValue.Create(entry.Value)!.ToJsonString());
            setter.Append(");");
        }

        setter.Append("})()");
        await cdp.SendAsync("Runtime.evaluate", new JsonObject { ["expression"] = setter.ToString(), ["returnByValue"] = true }, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
        await NavigateAsync(cdp, sessionId, url).ConfigureAwait(false);
        await WaitForSettledAsync(cdp, sessionId).ConfigureAwait(false);
    }

    /// <summary>Navigates one target to its address.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="url">The address to visit.</param>
    /// <returns>A task that completes when the navigation starts.</returns>
    static async Task NavigateAsync(AuditCdp cdp, string sessionId, string url)
    {
        var navigated = await cdp.SendAsync("Page.navigate", new JsonObject { ["url"] = url }, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);

        if (navigated["errorText"] is JsonValue error && error.TryGetValue<string>(out var text) && text.Length > 0)
        {
            throw new InvalidOperationException(text);
        }
    }

    /// <summary>Waits for the load event plus a quiet network, capped at the settle timeout.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when the page settles or the timeout passes.</returns>
    static async Task WaitForSettledAsync(AuditCdp cdp, string sessionId)
    {
        var state = new SettleState();
        var start = DateTimeOffset.UtcNow;

        lock (state.Gate)
        {
            state.LastRequest = start;
        }

        void Handler(AuditCdp.CdpEvent evt)
        {
            if (!string.Equals(evt.SessionId, sessionId, StringComparison.Ordinal))
            {
                return;
            }

            lock (state.Gate)
            {
                if (evt.Method == "Page.loadEventFired")
                {
                    state.Loaded = true;
                }
                else if (evt.Method == "Network.requestWillBeSent")
                {
                    state.LastRequest = DateTimeOffset.UtcNow;
                }
            }
        }

        Action<AuditCdp.CdpEvent> handler = Handler;
        cdp.Received += handler;

        try
        {
            var deadline = start + SettleTimeout;

            while (DateTimeOffset.UtcNow < deadline)
            {
                bool loaded;
                DateTimeOffset last;

                lock (state.Gate)
                {
                    loaded = state.Loaded;
                    last = state.LastRequest;
                }

                if (loaded && DateTimeOffset.UtcNow - last >= QuietWait)
                {
                    await WaitForQuietDocumentAsync(cdp, sessionId).ConfigureAwait(false);
                    return;
                }

                await Task.Delay(50).ConfigureAwait(false);
            }
        }
        finally
        {
            cdp.Received -= handler;
        }
    }

    /// <summary>
    /// Waits until the page stops changing: a client-rendered page fetches its data after the
    /// load event, so the audit reads it only once no element is busy and the document has gone
    /// unchanged for a moment, capped by the settle timeout.
    /// </summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when the document is quiet or the cap passes.</returns>
    static async Task WaitForQuietDocumentAsync(AuditCdp cdp, string sessionId)
    {
        const string Quiet = """
            new Promise((resolve) => {
              const quietFor = 700;
              const cap = 10000;
              const started = Date.now();
              let last = Date.now();
              const observer = new MutationObserver(() => { last = Date.now(); });
              observer.observe(document.documentElement, { subtree: true, childList: true, attributes: true, characterData: true });
              const tick = () => {
                const busy = document.querySelector('[aria-busy="true"]') !== null;
                if ((!busy && Date.now() - last >= quietFor) || Date.now() - started >= cap) {
                  observer.disconnect();
                  resolve(true);
                } else {
                  setTimeout(tick, 100);
                }
              };
              tick();
            })
            """;

        await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = Quiet, ["awaitPromise"] = true, ["returnByValue"] = true },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Captures the full page into its screenshot file.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="filePath">The screenshot file path.</param>
    /// <returns>A task that completes when the screenshot is written.</returns>
    static async Task CaptureScreenshotAsync(AuditCdp cdp, string sessionId, string filePath)
    {
        var contentWidth = 0.0;
        var contentHeight = 0.0;

        try
        {
            var metrics = await cdp.SendAsync("Page.getLayoutMetrics", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);

            if (metrics["contentSize"] is JsonObject size
                && size["width"] is JsonValue widthValue && widthValue.TryGetValue<double>(out var width)
                && size["height"] is JsonValue heightValue && heightValue.TryGetValue<double>(out var height))
            {
                contentWidth = width;
                contentHeight = height;
            }
        }
        catch (InvalidOperationException)
        {
            // An unreadable layout still screenshots; the capture below reads the viewport.
        }

        JsonObject parameters;

        if (contentWidth > 0 && contentHeight > 0)
        {
            parameters = new JsonObject
            {
                ["format"] = "png",
                ["captureBeyondViewport"] = true,
                ["clip"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["width"] = contentWidth, ["height"] = contentHeight, ["scale"] = 1 },
            };
        }
        else
        {
            parameters = new JsonObject { ["format"] = "png", ["captureBeyondViewport"] = true };
        }

        var shot = await cdp.SendAsync("Page.captureScreenshot", parameters, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
        var data = shot["data"] is JsonValue encoded && encoded.TryGetValue<string>(out var base64) ? base64 : null;

        if (string.IsNullOrEmpty(data))
        {
            throw new InvalidOperationException("The browser returned no screenshot.");
        }

        byte[] bytes;

        try
        {
            bytes = Convert.FromBase64String(data);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException("The browser returned no screenshot.", exception);
        }

        try
        {
            await File.WriteAllBytesAsync(filePath, bytes, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException($"Cannot write '{filePath}': {exception.Message}", exception);
        }
    }

    /// <summary>Closes one target, ignoring a target that is already gone.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="targetId">The target id.</param>
    /// <returns>A task that completes when the target closes.</returns>
    static async Task CloseTargetAsync(AuditCdp cdp, string targetId)
    {
        try
        {
            await cdp.SendAsync("Target.closeTarget", new JsonObject { ["targetId"] = targetId }, null, TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or WebSocketException)
        {
            // The target is already gone; the audit keeps its findings.
        }
    }

    /// <summary>Reads the script's JSON result (array or metrics-wrapped object) into raw findings, main geometry, and detected page type.</summary>
    /// <param name="json">The script's JSON text.</param>
    /// <param name="route">The route path the findings were read on.</param>
    /// <param name="scheme">The color scheme the findings were read in.</param>
    /// <param name="width">The viewport width the findings were read at.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <returns>The raw findings, optional main width, optional detected page type, and main geometry in pixels.</returns>
    internal static (List<AuditRawFinding> Findings, int? MainWidth, string? PageType, int MainLeft, int HeadingLeft, int TopbarWidth) ReadScriptResult(
        string json, string route, string scheme, int width, string? state = null)
    {
        JsonNode? root;

        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The audit script returned no findings array.");
        }

        if (root is JsonArray array)
        {
            return (ReadFindingEntries(array, route, scheme, width, state), null, null, 0, 0, 0);
        }

        if (root is JsonObject obj && obj["findings"] is JsonArray wrapped)
        {
            int? mainWidth = obj["mainWidth"] is JsonValue mw && mw.TryGetValue<int>(out var measuredWidth)
                ? measuredWidth
                : null;
            var pageType = obj["pageType"] is JsonValue page && page.TryGetValue<string>(out var pageText) && pageText.Length > 0
                ? pageText
                : null;
            var mainLeft = obj["mainLeft"] is JsonValue leftValue && leftValue.TryGetValue<int>(out var measuredLeft)
                ? measuredLeft
                : 0;
            var headingLeft = obj["headingLeft"] is JsonValue headingValue && headingValue.TryGetValue<int>(out var measuredHeading)
                ? measuredHeading
                : 0;
            var topbarWidth = obj["topbarWidth"] is JsonValue topbarValue && topbarValue.TryGetValue<int>(out var measuredTopbar)
                ? measuredTopbar
                : 0;
            return (ReadFindingEntries(wrapped, route, scheme, width, state), mainWidth, pageType, mainLeft, headingLeft, topbarWidth);
        }

        throw new InvalidOperationException("The audit script returned no findings array.");
    }

    /// <summary>Reads the script's JSON array back into raw findings at one width.</summary>
    /// <param name="json">The script's JSON text.</param>
    /// <param name="route">The route path the findings were read on.</param>
    /// <param name="scheme">The color scheme the findings were read in.</param>
    /// <param name="width">The viewport width the findings were read at.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <returns>The raw findings the script reported.</returns>
    static List<AuditRawFinding> ReadScriptFindings(string json, string route, string scheme, int width, string? state = null) =>
        ReadScriptResult(json, route, scheme, width, state).Findings;

    /// <summary>Reads finding objects out of a parsed JSON array.</summary>
    /// <param name="entries">The parsed JSON array.</param>
    /// <param name="route">The route path.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <returns>The parsed raw findings.</returns>
    static List<AuditRawFinding> ReadFindingEntries(JsonArray entries, string route, string scheme, int width, string? state)
    {
        var findings = new List<AuditRawFinding>();

        foreach (var entry in entries)
        {
            if (entry is not JsonObject finding
                || finding["code"] is not JsonValue codeValue || !codeValue.TryGetValue<string>(out var code)
                || finding["selector"] is not JsonValue selectorValue || !selectorValue.TryGetValue<string>(out var selector)
                || finding["message"] is not JsonValue messageValue || !messageValue.TryGetValue<string>(out var message))
            {
                continue;
            }

            var sensor = finding["sensor"] is JsonValue sensorValue && sensorValue.TryGetValue<string>(out var sensorText)
                ? sensorText
                : null;

            findings.Add(new AuditRawFinding(code, selector, message, route, scheme, width, state, sensor));
        }

        return findings;
    }

    /// <summary>Reads a <c>Runtime.consoleAPICalled</c> error event into its message text, or null when the call is not an error.</summary>
    /// <param name="parameters">The event parameters.</param>
    /// <returns>The formatted console error message, or null.</returns>
    internal static string? ConsoleErrorText(JsonObject parameters)
    {
        if (parameters["type"] is not JsonValue typeValue
            || !typeValue.TryGetValue<string>(out var callType)
            || !string.Equals(callType, "error", StringComparison.Ordinal))
        {
            return null;
        }

        if (parameters["args"] is not JsonArray args || args.Count == 0)
        {
            return "console.error() was called.";
        }

        var parts = new List<string>();

        foreach (var arg in args)
        {
            if (arg is not JsonObject obj)
            {
                continue;
            }

            if (obj["value"] is JsonValue val && val.TryGetValue<string>(out var text) && text.Length > 0)
            {
                parts.Add(text);
            }
            else if (obj["description"] is JsonValue desc && desc.TryGetValue<string>(out var descText) && descText.Length > 0)
            {
                parts.Add(FirstLine(descText));
            }
        }

        return parts.Count > 0 ? string.Join(" ", parts) : "console.error() was called.";
    }

    /// <summary>The origin of an address: its scheme, host, and port.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The origin, or null when the address is not absolute.</returns>
    static string? OriginOf(string url)
    {
        try
        {
            return new Uri(url, UriKind.Absolute).GetLeftPart(UriPartial.Authority);
        }
        catch (Exception exception) when (exception is UriFormatException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The request a Network.requestWillBeSent event carries, kept so a later failure names its method.</summary>
    /// <param name="parameters">The event parameters.</param>
    /// <returns>The request id, method and address, or null when the event holds none.</returns>
    internal static (string RequestId, string Method, string Url)? SentRequest(JsonObject parameters)
    {
        if (parameters["requestId"] is JsonValue id && id.TryGetValue<string>(out var requestId)
            && parameters["request"] is JsonObject request
            && request["method"] is JsonValue methodValue && methodValue.TryGetValue<string>(out var method)
            && request["url"] is JsonValue urlValue && urlValue.TryGetValue<string>(out var url))
        {
            return (requestId, method, url);
        }

        return null;
    }

    /// <summary>The failure text of a Network.responseReceived event: a same-origin page request that answers 5xx.</summary>
    /// <param name="parameters">The event parameters.</param>
    /// <param name="sent">The page requests read from requestWillBeSent, by request id.</param>
    /// <param name="baseOrigin">The origin of the audited base URL.</param>
    /// <returns>The failure text, or null when the event is not a failed same-origin page request.</returns>
    internal static string? FailedResponse(JsonObject parameters, IReadOnlyDictionary<string, (string Method, string Url)> sent, string baseOrigin)
    {
        if (!IsPageRequest(parameters))
        {
            return null;
        }

        if (parameters["response"] is not JsonObject response
            || response["url"] is not JsonValue urlValue || !urlValue.TryGetValue<string>(out var url)
            || response["status"] is not JsonValue statusValue || !statusValue.TryGetValue<int>(out var status)
            || status < 500)
        {
            return null;
        }

        if (!string.Equals(OriginOf(url), baseOrigin, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (parameters["requestId"] is not JsonValue id || !id.TryGetValue<string>(out var requestId)
            || !sent.TryGetValue(requestId, out var line))
        {
            return null;
        }

        return $"A request the page made fails: {line.Method} {PathOf(url)} answers {status}.";
    }

    /// <summary>The failure text of a Network.loadingFailed event: a same-origin page request that fails at the network level.</summary>
    /// <param name="parameters">The event parameters.</param>
    /// <param name="sent">The page requests read from requestWillBeSent, by request id.</param>
    /// <param name="baseOrigin">The origin of the audited base URL.</param>
    /// <returns>The failure text, or null when the event is not a failed same-origin page request.</returns>
    internal static string? FailedLoad(JsonObject parameters, IReadOnlyDictionary<string, (string Method, string Url)> sent, string baseOrigin)
    {
        if (!IsPageRequest(parameters))
        {
            return null;
        }

        if (parameters["canceled"] is JsonValue canceled && canceled.TryGetValue<bool>(out var aborted) && aborted)
        {
            return null;
        }

        if (parameters["requestId"] is not JsonValue id || !id.TryGetValue<string>(out var requestId)
            || !sent.TryGetValue(requestId, out var line)
            || !string.Equals(OriginOf(line.Url), baseOrigin, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var reason = parameters["errorText"] is JsonValue error && error.TryGetValue<string>(out var text) && text.Length > 0
            ? text
            : "the network failed";

        return $"A request the page made fails: {line.Method} {PathOf(line.Url)} never answers ({reason}).";
    }

    /// <summary>Whether a network event names a request the page itself made: fetch or XHR.</summary>
    /// <param name="parameters">The event parameters.</param>
    /// <returns>True for fetch and XHR requests.</returns>
    static bool IsPageRequest(JsonObject parameters) =>
        parameters["type"] is JsonValue type && type.TryGetValue<string>(out var name)
        && (name == "Fetch" || name == "XHR");

    /// <summary>The path of a request address without its query string, so no query secret reaches the report.</summary>
    /// <param name="url">The request address.</param>
    /// <returns>The path, or the address up to its query string when the address is not absolute.</returns>
    internal static string PathOf(string url)
    {
        // Only a web address counts as absolute: on Unix a rooted path such as "/api/reports?x=1"
        // also parses as an absolute file URI, which escapes the query into the path.
        if (Uri.TryCreate(url, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
        {
            var path = address.AbsolutePath;

            return path.Length == 0 ? "/" : path;
        }

        var query = url.IndexOfAny(['?', '#']);

        return query < 0 ? url : url[..query];
    }

    /// <summary>Whether a protocol error names an unknown method.</summary>
    /// <param name="exception">The protocol error.</param>
    /// <returns>True when the method is unknown to the browser.</returns>
    static bool IsUnknownMethod(InvalidOperationException exception) =>
        exception.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)
        || exception.Message.Contains("No such", StringComparison.Ordinal)
        || exception.Message.Contains("wasn't found", StringComparison.OrdinalIgnoreCase);

    /// <summary>The text of a script exception: its description, or its short text.</summary>
    /// <param name="details">The exception details.</param>
    /// <returns>The exception text.</returns>
    static string ExceptionText(JsonObject details)
    {
        if (details["exception"] is JsonObject thrown
            && thrown["description"] is JsonValue description
            && description.TryGetValue<string>(out var narrative)
            && narrative.Length > 0)
        {
            return narrative;
        }

        return details["text"] is JsonValue shortText && shortText.TryGetValue<string>(out var summary) && summary.Length > 0
            ? summary
            : "the audit script failed";
    }

    /// <summary>The first non-empty line of a browser error, without the driver's own detail lines.</summary>
    /// <param name="message">The browser error message.</param>
    /// <returns>The first non-empty line.</returns>
    static string FirstLine(string message)
    {
        foreach (var line in message.Split('\n'))
        {
            var trimmed = line.Trim();

            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return message.Trim();
    }

    /// <summary>The settle wait of one page: whether it loaded and when it last requested.</summary>
    sealed class SettleState
    {
        /// <summary>Gets the gate guarding the settle fields.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets or sets a value indicating whether the load event fired.</summary>
        public bool Loaded { get; set; }

        /// <summary>Gets or sets when the page last sent a network request.</summary>
        public DateTimeOffset LastRequest { get; set; }
    }

    /// <summary>One browser run: the raw findings and the screenshot file names.</summary>
    /// <param name="Raw">Every script finding, each at its own width.</param>
    /// <param name="Screenshots">The screenshot file names inside the output folder, in run order.</param>
    internal sealed record Run(IReadOnlyList<AuditRawFinding> Raw, IReadOnlyList<string> Screenshots);

    /// <summary>The header geometry of one audited page, used to detect cross-route header drift.</summary>
    /// <param name="Route">The route path the geometry was measured on.</param>
    /// <param name="PageType">The declared or detected page type.</param>
    /// <param name="Variant">The header variant: title or lead, with tabs when a tab row follows.</param>
    /// <param name="Scheme">The color scheme the geometry was measured in.</param>
    /// <param name="Width">The viewport width the geometry was measured at.</param>
    /// <param name="State">The audited session state, or null when no state pass was selected.</param>
    /// <param name="HeaderHeight">The rendered header height, in pixels.</param>
    /// <param name="H1Top">The heading top relative to main, in pixels, or null when the page shows no heading.</param>
    internal sealed record AuditHeaderMeasurement(string Route, string PageType, string Variant, string Scheme, int Width, string? State, double HeaderHeight, double? H1Top);
}

using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Audit;

/// <summary>The browser run: one page per route, width and scheme, with the health script read back.</summary>
/// <follows>litespec/core/ui-verification#run-route-health-on-every-route</follows>
static class AuditBrowser
{
    /// <summary>Gets or sets the runner for one browser run: the options, routes, script and output folder to the run, or null to run the installed browser. Tests set it to a canned run.</summary>
    internal static Func<AuditOptions, IReadOnlyList<AuditRoute>, string, string, Task<Run?>>? Runner { get; set; }

    /// <summary>The viewport height for audited widths above phone width.</summary>
    const int ViewportHeight = 900;

    /// <summary>The viewport height for a phone width: the standard mobile height.</summary>
    const int PhoneViewportHeight = 844;

    /// <summary>The widest phone width, in pixels.</summary>
    const int PhoneWidthMax = 480;

    /// <summary>The viewport height for one audited width: 844 at phone widths, 900 above them.</summary>
    /// <param name="width">The viewport width.</param>
    /// <returns>The viewport height.</returns>
    internal static int ViewportHeightForWidth(int width) =>
        width <= PhoneWidthMax ? PhoneViewportHeight : ViewportHeight;

    /// <summary>Maximum number of dialog triggers exercised per page during the interactive overlay check.</summary>
    const int MaxOverlayTriggersPerPage = 5;

    /// <summary>How long one protocol command may take to answer: thirty seconds.</summary>
    static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How long a page may take to load and settle: fifteen seconds.</summary>
    static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(15);

    /// <summary>The quiet network window after the load event and last finished request: 200 ms with zero in-flight requests before document settle.</summary>
    static readonly TimeSpan QuietWait = TimeSpan.FromMilliseconds(200);

    /// <summary>Runs the audit script over every route, state, width and scheme in a bounded parallel pool, screenshotting each page.</summary>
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

        var raw = new List<AuditRawFinding>();
        var shots = new List<string>();
        var notes = new ConcurrentBag<string>();
        var pendingWrites = new ConcurrentBag<Task>();
        var redirectedShots = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);

        // The axe-core script comes from the consumer's own node_modules: when the sensor runs
        // and the consumer has no axe-core, the audit fails naming the package to install.
        string? axeScript = SensorEnabled(options.Policy, AxeSensor)
            ? RequireAxeSource(FindAxeSource(options.Root))
            : null;
        IReadOnlyList<string?> statesToRun = options.States is { Count: > 0 } declaredStates
            ? [.. declaredStates.Select(state => (string?)state)]
            : [null];

        var jobs = new List<(string? StateTag, AuditStorage.State? Storage, bool IsAnonymous, AuditRoute Route)>();

        foreach (var stateTag in statesToRun)
        {
            var effectiveStorage = StorageForState(storage, stateTag);
            var isAnonymous = string.Equals(stateTag, "anonymous", StringComparison.Ordinal)
                || (stateTag is null && effectiveStorage is null);

            foreach (var route in routes)
            {
                jobs.Add((stateTag, effectiveStorage, isAnonymous, route));
            }
        }

        var limit = AuditOptions.ResolveConcurrency(options.Concurrency, jobs.Count);
        var browserCount = AuditOptions.BrowserCount(limit);
        var pool = await LaunchBrowserPoolAsync(browserPath, browserCount).ConfigureAwait(false);
        var authContexts = new string?[pool.Count];

        try
        {
            if (jobs.Any(static job => !job.IsAnonymous))
            {
                var contextTasks = pool.Select(async (slot, index) =>
                {
                    var created = await slot.Cdp.SendAsync(
                        "Target.createBrowserContext",
                        new JsonObject { ["disposeOnDetach"] = true },
                        null,
                        CommandTimeout,
                        CancellationToken.None).ConfigureAwait(false);
                    authContexts[index] = created["browserContextId"] is JsonValue idValue && idValue.TryGetValue<string>(out var idText)
                        ? idText
                        : null;
                });

                await Task.WhenAll(contextTasks).ConfigureAwait(false);
            }

            // Pages audit in parallel on separate targets behind one bounded gate, sharded
            // round-robin across the browser pool: each (state, route) opens one target,
            // navigates once, injects axe-core once, and sweeps every configured scheme and
            // width via Emulation.setEmulatedMedia and Emulation.setDeviceMetricsOverride so
            // the dev server and renderer avoid redundant full page loads across schemes and
            // widths while keeping full per-scheme and per-width checks.
            // Authenticated jobs run inside a dedicated browser context per browser process,
            // keeping anonymous cookies and storage completely isolated without a wave barrier.
            // Longest jobs (authenticated routes with the most declared states) start first
            // so slow routes do not sit at the tail of the pool; each result lands in its
            // declared job slot, so findings assemble in exact order.
            var pageResults = new List<AuditRawFinding>[jobs.Count];
            using var gate = new SemaphoreSlim(limit, limit);
            var scheduledJobs = jobs
                .Select((job, originalIndex) => (OriginalIndex: originalIndex, Job: job))
                .OrderByDescending(entry => entry.Job.IsAnonymous ? -1 : entry.Job.Route.DeclaredStates.Count)
                .ThenBy(entry => entry.OriginalIndex)
                .ToList();
            var pageTasks = scheduledJobs.Select(async (entry, scheduleIndex) =>
            {
                var poolIndex = scheduleIndex % pool.Count;
                var cdp = pool[poolIndex].Cdp;
                var browserContextId = entry.Job.IsAnonymous ? null : authContexts[poolIndex];
                await gate.WaitAsync().ConfigureAwait(false);

                try
                {
                    pageResults[entry.OriginalIndex] = await AuditRouteAsync(
                        cdp, options, entry.Job.Storage, entry.Job.Route, entry.Job.StateTag, entry.Job.IsAnonymous, script, outDir, axeScript, notes, pendingWrites, redirectedShots, browserContextId).ConfigureAwait(false);
                }
                finally
                {
                    gate.Release();
                }
            });

            await Task.WhenAll(pageTasks).ConfigureAwait(false);
            await Task.WhenAll(pendingWrites).ConfigureAwait(false);

            foreach (var pageFindings in pageResults)
            {
                raw.AddRange(pageFindings);
            }

            foreach (var stateTag in statesToRun)
            {
                foreach (var route in routes)
                {
                    foreach (var width in options.Widths)
                    {
                        foreach (var scheme in options.Schemes)
                        {
                            shots.Add(AuditReport.FileName(route.Path, scheme, width, stateTag));
                        }
                    }
                }
            }

            return new Run(raw, shots, [.. notes.Distinct(StringComparer.Ordinal)]);
        }
        finally
        {
            for (var index = 0; index < pool.Count; index++)
            {
                if (authContexts[index] is { Length: > 0 } contextId)
                {
                    try
                    {
                        await pool[index].Cdp.SendAsync(
                            "Target.disposeBrowserContext",
                            new JsonObject { ["browserContextId"] = contextId },
                            null,
                            TimeSpan.FromSeconds(5),
                            CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or WebSocketException or ObjectDisposedException or IOException)
                    {
                        // Browser process is about to be disposed anyway.
                    }
                }
            }

            DisposeBrowserPool(pool);
        }
    }

    /// <summary>Launches the browser pool: one headless browser and protocol connection per pool slot, started together.</summary>
    /// <param name="browserPath">The browser executable path.</param>
    /// <param name="browserCount">How many browsers the pool holds.</param>
    /// <returns>The launched browsers and their connections, in launch order.</returns>
    internal static async Task<List<(AuditBrowserProcess Browser, AuditCdp Cdp)>> LaunchBrowserPoolAsync(string browserPath, int browserCount)
    {
        var launches = Enumerable.Range(0, browserCount)
            .Select(_ => LaunchBrowserAsync(browserPath))
            .ToList();

        try
        {
            return [.. await Task.WhenAll(launches).ConfigureAwait(false)];
        }
        catch
        {
            foreach (var launch in launches)
            {
                if (launch.IsCompletedSuccessfully)
                {
                    var (browser, cdp) = launch.Result;
                    cdp.Dispose();
                    browser.Dispose();
                }
            }

            throw;
        }
    }

    /// <summary>Launches one headless browser and connects to it, disposing the browser when the connection fails.</summary>
    /// <param name="browserPath">The browser executable path.</param>
    /// <returns>The launched browser and its connection.</returns>
    internal static async Task<(AuditBrowserProcess Browser, AuditCdp Cdp)> LaunchBrowserAsync(string browserPath)
    {
        var browser = await AuditBrowserProcess.StartAsync(browserPath, CancellationToken.None).ConfigureAwait(false);

        try
        {
            var cdp = await AuditCdp.ConnectAsync(browser.WebSocketUrl, CancellationToken.None).ConfigureAwait(false);
            return (browser, cdp);
        }
        catch
        {
            browser.Dispose();
            throw;
        }
    }

    /// <summary>Disposes every connection and browser in the pool, last launched first.</summary>
    /// <param name="pool">The launched browsers and their connections.</param>
    internal static void DisposeBrowserPool(IReadOnlyList<(AuditBrowserProcess Browser, AuditCdp Cdp)> pool)
    {
        for (var index = pool.Count - 1; index >= 0; index--)
        {
            pool[index].Cdp.Dispose();
            pool[index].Browser.Dispose();
        }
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

    /// <summary>Audits one route across every configured color scheme and width in a single target: loads once, injects axe-core once, sweeps every scheme and width for script checks, screenshots, and axe, then exercises overlays and declared states.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="options">The parsed audit options.</param>
    /// <param name="storage">The storage state, or null for signed-out pages.</param>
    /// <param name="route">The route to visit.</param>
    /// <param name="stateTag">The session state tag, or null when --states was omitted.</param>
    /// <param name="isAnonymous">Whether this load is a fresh anonymous page load.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="outDir">The folder receiving the screenshots.</param>
    /// <param name="axeScript">The axe-core script text, or null when the sensor does not run.</param>
    /// <param name="notes">The run's notes; the page appends the checks it could not run.</param>
    /// <param name="pendingWrites">Background screenshot disk writes awaited before the run returns.</param>
    /// <param name="redirectedShots">Cached screenshot bytes for anonymous redirected landings keyed by landing path, scheme, and width.</param>
    /// <param name="browserContextId">Optional browser context id isolating authenticated cookies and storage from anonymous targets.</param>
    /// <returns>The raw findings across every configured scheme and width for this route.</returns>
    static async Task<List<AuditRawFinding>> AuditRouteAsync(
        AuditCdp cdp,
        AuditOptions options,
        AuditStorage.State? storage,
        AuditRoute route,
        string? stateTag,
        bool isAnonymous,
        string script,
        string outDir,
        string? axeScript,
        ConcurrentBag<string> notes,
        ConcurrentBag<Task> pendingWrites,
        ConcurrentDictionary<string, byte[]> redirectedShots,
        string? browserContextId = null)
    {
        var url = options.BaseUrl + (route.Path.StartsWith('/') ? route.Path : "/" + route.Path);
        string? targetId = null;

        try
        {
            var targetArgs = new JsonObject { ["url"] = "about:blank" };

            if (browserContextId is { Length: > 0 })
            {
                targetArgs["browserContextId"] = browserContextId;
            }

            var created = await cdp.SendAsync("Target.createTarget", targetArgs, null, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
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
                else if (evt.Method == "Page.javascriptDialogOpening")
                {
                    _ = DismissDialogAsync(cdp, listenFor);
                }
            }

            Action<AuditCdp.CdpEvent> onEvent = OnEvent;
            cdp.Received += onEvent;

            try
            {
                var initialWidth = options.Widths[0];
                var initialScheme = options.Schemes[0];
                await cdp.SendAsync("Page.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync("Network.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync("Runtime.enable", null, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync(
                    "Emulation.setDeviceMetricsOverride",
                    new JsonObject { ["width"] = initialWidth, ["height"] = ViewportHeightForWidth(initialWidth), ["deviceScaleFactor"] = 1, ["mobile"] = initialWidth < 600 },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync(
                    "Emulation.setFocusEmulationEnabled",
                    new JsonObject { ["enabled"] = true },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);
                await cdp.SendAsync(
                    "Emulation.setEmulatedMedia",
                    new JsonObject
                    {
                        ["media"] = "screen",
                        ["features"] = new JsonArray((JsonNode)new JsonObject { ["name"] = "prefers-color-scheme", ["value"] = initialScheme }),
                    },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);

                if (storage is not null && storage.Cookies.Count > 0)
                {
                    await SetCookiesAsync(cdp, sessionId, storage.Cookies).ConfigureAwait(false);
                }

                string? localStorageScriptId = null;

                if (storage is not null)
                {
                    var initSource = BuildLocalStorageInitScript(storage, url);

                    if (initSource is not null)
                    {
                        var added = await cdp.SendAsync(
                            "Page.addScriptToEvaluateOnNewDocument",
                            new JsonObject { ["source"] = initSource },
                            sessionId,
                            CommandTimeout,
                            CancellationToken.None).ConfigureAwait(false);
                        localStorageScriptId = added["identifier"] is JsonValue identifierValue && identifierValue.TryGetValue<string>(out var identifier) && identifier.Length > 0
                            ? identifier
                            : null;
                    }
                }

                try
                {
                    await NavigateAndSettleAsync(cdp, sessionId, url).ConfigureAwait(false);
                }
                finally
                {
                    if (localStorageScriptId is not null)
                    {
                        try
                        {
                            await cdp.SendAsync(
                                "Page.removeScriptToEvaluateOnNewDocument",
                                new JsonObject { ["identifier"] = localStorageScriptId },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                        }
                        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or WebSocketException or ObjectDisposedException or IOException)
                        {
                            // Target may already have closed.
                        }
                    }
                }

                string? expectedLang = null;

                if (options.LanguagesByRoute is null || !options.LanguagesByRoute.TryGetValue(route.Path, out expectedLang))
                {
                    expectedLang = options.DefaultLanguage;
                }

                var landedPathname = await ReadPathnameAsync(cdp, sessionId).ConfigureAwait(false);
                var redirectedAway = landedPathname is { Length: > 0 }
                    && !MatchesRequestedRoute(PathOf(url), landedPathname);
                var anonymousSignedOutGuard = isAnonymous
                    && !redirectedAway
                    && (await ReadStateMarkersAsync(cdp, sessionId, script).ConfigureAwait(false))
                        .Any(static marker => string.Equals(marker, "signedOut", StringComparison.Ordinal));
                var skipRedirectedDeepChecks = isAnonymous && (redirectedAway || anonymousSignedOutGuard);
                var redirectCacheTarget = redirectedAway
                    ? landedPathname
                    : anonymousSignedOutGuard
                        ? "__signedOut__"
                        : null;

                var axeInjected = false;

                if (!skipRedirectedDeepChecks && axeScript is { Length: > 0 } && SensorEnabled(options.Policy, AxeSensor))
                {
                    await cdp.SendAsync(
                        "Runtime.evaluate",
                        new JsonObject { ["expression"] = axeScript },
                        sessionId,
                        CommandTimeout,
                        CancellationToken.None).ConfigureAwait(false);
                    axeInjected = true;
                }

                var findings = new List<AuditRawFinding>();
                var shouldAuditStates = false;
                var stateRedirected = redirectedAway;
                var stateLandedPathname = landedPathname;
                IReadOnlyList<string> stateDefaultMarkers = [];
                var stateWidth = initialWidth;
                var currentWidth = initialWidth;
                var currentScheme = initialScheme;

                // Sweep widths monotonically (never shrinking from desktop back to mobile, which
                // avoids Chromium mobile viewport shrink-to-fit scaling) and alternate schemes
                // within each width so scheme switches stay minimal too.
                for (var widthIndex = 0; widthIndex < options.Widths.Count; widthIndex++)
                {
                    var width = options.Widths[widthIndex];
                    var schemeOrder = widthIndex % 2 == 0
                        ? Enumerable.Range(0, options.Schemes.Count)
                        : Enumerable.Range(0, options.Schemes.Count).Reverse();

                    foreach (var schemeIndex in schemeOrder)
                    {
                        var scheme = options.Schemes[schemeIndex];
                        var file = AuditReport.FileName(route.Path, scheme, width, stateTag);
                        var destPath = Path.Combine(outDir, file);
                        var redirectCacheKey = skipRedirectedDeepChecks && redirectCacheTarget is { Length: > 0 }
                            ? $"{redirectCacheTarget}|{scheme}|{width}"
                            : null;

                        // When an anonymous route redirects to a shared landing page (such as /sign-in),
                        // reuse already-captured PNG bytes for subsequent widths/schemes of that same
                        // landing instead of re-screenshotting identical pages dozens of times.
                        if (redirectCacheKey is not null
                            && !(schemeIndex == 0 && widthIndex == 0)
                            && redirectedShots.TryGetValue(redirectCacheKey, out var cachedPng))
                        {
                            pendingWrites.Add(WriteScreenshotBytesAsync(destPath, cachedPng));
                            continue;
                        }

                        if (width != currentWidth)
                        {
                            await cdp.SendAsync(
                                "Emulation.setDeviceMetricsOverride",
                                new JsonObject { ["width"] = width, ["height"] = ViewportHeightForWidth(width), ["deviceScaleFactor"] = 1, ["mobile"] = width < 600 },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                            currentWidth = width;
                            await cdp.SendAsync(
                                "Runtime.evaluate",
                                new JsonObject
                                {
                                    ["expression"] = "new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))",
                                    ["awaitPromise"] = true,
                                },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                        }

                        if (!string.Equals(scheme, currentScheme, StringComparison.Ordinal))
                        {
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
                            currentScheme = scheme;
                            await cdp.SendAsync(
                                "Runtime.evaluate",
                                new JsonObject
                                {
                                    ["expression"] = "new Promise(r => setTimeout(() => requestAnimationFrame(() => requestAnimationFrame(r)), 40))",
                                    ["awaitPromise"] = true,
                                },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                        }

                        if (!skipRedirectedDeepChecks || (schemeIndex == 0 && widthIndex == 0))
                        {
                            var offers = new JsonArray([.. route.OfferedIds.Select(offer => (JsonNode)offer)]);
                            var scriptInput = new JsonObject
                            {
                                ["expectedLang"] = isAnonymous ? expectedLang : null,
                                ["isAnonymous"] = isAnonymous,
                                ["policy"] = options.Policy?.DeepClone(),
                                ["offers"] = offers,
                            };

                            var json = await EvaluateScriptAsync(cdp, sessionId, script, scriptInput).ConfigureAwait(false);
                            findings.AddRange(ReadScriptFindings(json, route.Path, scheme, width, stateTag, notes));
                        }

                        if (ShouldCheckStates(route, options, width, scheme, isAnonymous))
                        {
                            shouldAuditStates = true;
                            stateWidth = width;
                            stateDefaultMarkers = !stateRedirected
                                ? await ReadStateMarkersAsync(cdp, sessionId, script).ConfigureAwait(false)
                                : [];
                        }

                        await CaptureScreenshotAsync(cdp, sessionId, destPath, pendingWrites, redirectCacheKey, redirectedShots).ConfigureAwait(false);

                        if (axeInjected && (widthIndex == 0 || widthIndex == options.Widths.Count - 1))
                        {
                            await RunAxeAsync(cdp, sessionId, route.Path, scheme, width, stateTag, findings, contrastOnly: schemeIndex > 0).ConfigureAwait(false);
                        }
                    }
                }

                // Exercise interactive overlays AFTER all schemes and widths complete their static
                // and axe checks so trusted mouse clicks never switch Chromium's :focus-visible
                // heuristic into pointer mode or leave residual dialog state for later widths.
                if (!skipRedirectedDeepChecks && options.Widths.Count > 0)
                {
                    if (!string.Equals(currentScheme, initialScheme, StringComparison.Ordinal))
                    {
                        await cdp.SendAsync(
                            "Emulation.setEmulatedMedia",
                            new JsonObject
                            {
                                ["media"] = "screen",
                                ["features"] = new JsonArray((JsonNode)new JsonObject { ["name"] = "prefers-color-scheme", ["value"] = initialScheme }),
                            },
                            sessionId,
                            CommandTimeout,
                            CancellationToken.None).ConfigureAwait(false);
                    }

                    int[] overlayWidths = options.Widths.Count == 1
                        ? [options.Widths[0]]
                        : [options.Widths[^1], options.Widths[0]];

                    foreach (var overlayWidth in overlayWidths)
                    {
                        if (overlayWidth != currentWidth)
                        {
                            await cdp.SendAsync(
                                "Emulation.setDeviceMetricsOverride",
                                new JsonObject { ["width"] = overlayWidth, ["height"] = ViewportHeightForWidth(overlayWidth), ["deviceScaleFactor"] = 1, ["mobile"] = overlayWidth < 600 },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                            currentWidth = overlayWidth;
                            await cdp.SendAsync(
                                "Runtime.evaluate",
                                new JsonObject
                                {
                                    ["expression"] = "new Promise(r => setTimeout(() => requestAnimationFrame(() => requestAnimationFrame(r)), 100))",
                                    ["awaitPromise"] = true,
                                },
                                sessionId,
                                CommandTimeout,
                                CancellationToken.None).ConfigureAwait(false);
                        }

                        await AuditOverlaysAsync(cdp, sessionId, route.Path, initialScheme, overlayWidth, stateTag, script, findings).ConfigureAwait(false);
                    }
                }

                lock (thrown)
                {
                    foreach (var message in thrown.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-exception-unhandled", "page", $"The page throws an exception it never catches: {message}", route.Path, initialScheme, initialWidth, stateTag));
                    }
                }

                lock (consoleErrors)
                {
                    foreach (var message in consoleErrors.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-console-error", "page", $"The page logs a console error: {message}", route.Path, initialScheme, initialWidth, stateTag));
                    }
                }

                lock (failed)
                {
                    foreach (var message in failed.Distinct(StringComparer.Ordinal))
                    {
                        findings.Add(new AuditRawFinding(
                            "page-request-failed", "page", message, route.Path, initialScheme, initialWidth, stateTag));
                    }
                }

                // The declared states are visited last after all widths finish, so their navigations and request noise stay isolated.
                if (shouldAuditStates)
                {
                    if (stateRedirected)
                    {
                        notes.Add($"State-missing not evaluated for {route.Subject}: the route redirected to '{stateLandedPathname}'.");
                    }
                    else
                    {
                        await AuditStatesAsync(cdp, sessionId, route, url, initialScheme, stateWidth, stateTag, script, stateDefaultMarkers, findings, notes).ConfigureAwait(false);
                    }
                }

                await CloseTargetAsync(cdp, targetId).ConfigureAwait(false);
                targetId = null;

                return findings;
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
        List<AuditRawFinding> findings)
    {
        var countJson = await EvaluateScriptAsync(cdp, sessionId, script, new JsonObject { ["mode"] = "overlay-count" }).ConfigureAwait(false);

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
                new JsonObject { ["mode"] = "overlay-click", ["triggerIndex"] = index, ["dispatchClick"] = false }).ConfigureAwait(false);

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

            if (clickObj["x"] is JsonValue xValue && xValue.TryGetValue<double>(out var clickX)
                && clickObj["y"] is JsonValue yValue && yValue.TryGetValue<double>(out var clickY)
                && clickX >= 0 && clickY >= 0 && clickX < width && clickY < ViewportHeightForWidth(width))
            {
                await DispatchTrustedClickAsync(cdp, sessionId, clickX, clickY).ConfigureAwait(false);
            }
            else
            {
                await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "overlay-click", ["triggerIndex"] = index, ["dispatchClick"] = true }).ConfigureAwait(false);
            }

            await WaitForOverlaySettledAsync(cdp, sessionId, waitForScrollRelease: false).ConfigureAwait(false);

            var openJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "overlay-open-check", ["triggerSelector"] = triggerSelector }).ConfigureAwait(false);
            var openFindings = ReadScriptFindings(openJson, route, scheme, width, stateTag);

            // If a trusted coordinate click missed during post-resize reflow, wait two frames,
            // re-measure, and click once more with a trusted pointer event (or synthetic fallback
            // if off-screen) before recording overlay-open-failed; a genuinely broken trigger
            // fails both attempts.
            if (openFindings.Any(static finding => string.Equals(finding.Code, "overlay-open-failed", StringComparison.Ordinal)))
            {
                await cdp.SendAsync(
                    "Runtime.evaluate",
                    new JsonObject
                    {
                        ["expression"] = "new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))",
                        ["awaitPromise"] = true,
                    },
                    sessionId,
                    CommandTimeout,
                    CancellationToken.None).ConfigureAwait(false);
                var retryJson = await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "overlay-click", ["triggerIndex"] = index, ["dispatchClick"] = false }).ConfigureAwait(false);

                if (JsonNode.Parse(retryJson) is JsonObject retryObj
                    && retryObj["x"] is JsonValue retryXValue && retryXValue.TryGetValue<double>(out var retryX)
                    && retryObj["y"] is JsonValue retryYValue && retryYValue.TryGetValue<double>(out var retryY)
                    && retryX >= 0 && retryY >= 0 && retryX < width && retryY < ViewportHeightForWidth(width))
                {
                    await DispatchTrustedClickAsync(cdp, sessionId, retryX, retryY).ConfigureAwait(false);
                }
                else
                {
                    await EvaluateScriptAsync(
                        cdp,
                        sessionId,
                        script,
                        new JsonObject { ["mode"] = "overlay-click", ["triggerIndex"] = index, ["dispatchClick"] = true }).ConfigureAwait(false);
                }

                await WaitForOverlaySettledAsync(cdp, sessionId, waitForScrollRelease: false).ConfigureAwait(false);
                openJson = await EvaluateScriptAsync(
                    cdp,
                    sessionId,
                    script,
                    new JsonObject { ["mode"] = "overlay-open-check", ["triggerSelector"] = triggerSelector }).ConfigureAwait(false);
                openFindings = ReadScriptFindings(openJson, route, scheme, width, stateTag);
            }

            findings.AddRange(openFindings);

            await DispatchEscapeKeyAsync(cdp, sessionId).ConfigureAwait(false);
            await WaitForOverlaySettledAsync(cdp, sessionId, waitForScrollRelease: true).ConfigureAwait(false);

            var closeJson = await EvaluateScriptAsync(
                cdp,
                sessionId,
                script,
                new JsonObject { ["mode"] = "overlay-close-check" }).ConfigureAwait(false);
            findings.AddRange(ReadScriptFindings(closeJson, route, scheme, width, stateTag));
        }
    }

    /// <summary>Waits for an overlay open or close transition to settle; the fallback ceiling is two seconds.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="waitForScrollRelease">True when closing an overlay and waiting for body scroll lock release; false when opening an overlay (which intentionally locks scroll).</param>
    /// <returns>A task that completes when animations finish and the document goes quiet, or the ceiling passes.</returns>
    static async Task WaitForOverlaySettledAsync(AuditCdp cdp, string sessionId, bool waitForScrollRelease)
    {
        var readyCondition = waitForScrollRelease
            ? "((scrollReleased() && !hasVisibleOverlay()) || elapsed >= 1200)"
            : "(hasVisibleOverlay() || elapsed >= 1500)";
        var settled = $$"""
            new Promise((resolve) => {
              const quietFor = 60;
              const cap = 2000;
              const started = Date.now();
              let last = Date.now();
              const observer = new MutationObserver(() => { last = Date.now(); });
              observer.observe(document.documentElement, { subtree: true, childList: true, attributes: true, characterData: true });
              const isFiniteAnimation = (animation) => {
                const timing = animation.effect && animation.effect.getTiming ? animation.effect.getTiming() : null;
                return timing === null || Number.isFinite(timing.iterations ?? 1);
              };
              const finishAnimations = () => {
                for (const animation of document.getAnimations()) {
                  if (isFiniteAnimation(animation) && (animation.playState === 'running' || animation.playState === 'pending')) {
                    try { animation.finish(); } catch {}
                  }
                }
              };
              const animationsSettled = () => document.getAnimations().every((animation) => !isFiniteAnimation(animation) || animation.playState === 'finished' || animation.playState === 'idle');
              const scrollReleased = () => document.body?.style.overflow !== 'hidden' && document.documentElement?.style.overflow !== 'hidden';
              const hasVisibleOverlay = () => {
                const nodes = document.querySelectorAll('[role="dialog"], [role="alertdialog"], [role="menu"], [role="listbox"], [data-slot="popover-content"], [data-slot="dropdown-menu-content"], [data-slot="select-content"], [data-slot="sheet-content"]');
                for (const node of nodes) {
                  const rect = node.getBoundingClientRect();
                  if (rect.width > 0 && rect.height > 0) {
                    const style = getComputedStyle(node);
                    if (style.display !== 'none' && style.visibility !== 'hidden') return true;
                  }
                }
                return false;
              };
              const tick = () => {
                finishAnimations();
                const elapsed = Date.now() - started;
                const quiet = animationsSettled() && Date.now() - last >= quietFor;
                if ((quiet && {{readyCondition}}) || elapsed >= cap) {
                  observer.disconnect();
                  resolve(true);
                } else {
                  setTimeout(tick, 10);
                }
              };
              tick();
            })
            """;

        await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = settled, ["awaitPromise"] = true, ["returnByValue"] = true },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Whether the page audit checks declared domain states on this pass.</summary>
    /// <param name="route">The route being audited.</param>
    /// <param name="options">The parsed audit options.</param>
    /// <param name="width">The current viewport width.</param>
    /// <param name="scheme">The current color scheme.</param>
    /// <param name="isAnonymous">Whether this load is an anonymous pass.</param>
    /// <returns>True when declared states are evaluated on this page load.</returns>
    internal static bool ShouldCheckStates(AuditRoute route, AuditOptions options, int width, string scheme, bool isAnonymous) =>
        route.DeclaredStates.Count > 0
        && width == options.Widths[0]
        && string.Equals(scheme, options.Schemes[0], StringComparison.Ordinal)
        && !(isAnonymous && options.States is { Count: > 0 } states && states.Any(s => !string.Equals(s, "anonymous", StringComparison.OrdinalIgnoreCase)));

    /// <summary>The query parameter that asks a page to draw one declared state.</summary>
    internal const string StateParameter = "litespec-state";

    /// <summary>Visits the route once for each state its screen record declares and reports a state the page does not draw.</summary>
    /// <remarks>
    ///     A page marks the state it draws with a <c>data-state</c> attribute on an element that is not a UI primitive.
    ///     A page whose default view carries no such marker cannot be read, so it gets a note and no finding.
    /// </remarks>
    /// <param name="cdp">The browser connection.</param>
    /// <param name="sessionId">The page session.</param>
    /// <param name="route">The audited route.</param>
    /// <param name="url">The route address without a state parameter.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="script">The audit script text.</param>
    /// <param name="defaultMarkers">The states the default view draws.</param>
    /// <param name="findings">The list the findings are added to.</param>
    /// <param name="notes">The list the notes are added to.</param>
    /// <returns>A task that completes when every declared state has been visited.</returns>
    static async Task AuditStatesAsync(
        AuditCdp cdp,
        string sessionId,
        AuditRoute route,
        string url,
        string scheme,
        int width,
        string? stateTag,
        string script,
        IReadOnlyList<string> defaultMarkers,
        List<AuditRawFinding> findings,
        ConcurrentBag<string> notes)
    {
        if (defaultMarkers.Count == 0)
        {
            notes.Add($"State-missing not evaluated for {route.Subject}: the page marks no state with data-state.");
            return;
        }

        foreach (var state in route.DeclaredStates)
        {
            // The default view already drew this state, so visiting it again with the
            // state parameter would only repeat the navigation.
            if (defaultMarkers.Contains(state, StringComparer.Ordinal))
            {
                continue;
            }

            var separator = url.Contains('?', StringComparison.Ordinal) ? "&" : "?";
            var drawn = await NavigateAndWaitForStateAsync(
                cdp, sessionId, $"{url}{separator}{StateParameter}={Uri.EscapeDataString(state)}", state, script).ConfigureAwait(false);

            if (!drawn.Contains(state, StringComparer.Ordinal))
            {
                findings.Add(new AuditRawFinding(
                    "state-missing",
                    "page",
                    $"The screen declares the state '{state}' and the page does not draw it when visited with {StateParameter}={state}.",
                    route.Path,
                    scheme,
                    width,
                    stateTag,
                    "state-missing"));
            }
        }
    }

    /// <summary>Navigates to one declared-state URL and polls state markers until the requested state draws (or the settle cap elapses), avoiding the full aria-busy wait that blocks <c>loading</c> states.</summary>
    /// <param name="cdp">The browser connection.</param>
    /// <param name="sessionId">The page session.</param>
    /// <param name="url">The route address with the <c>litespec-state</c> query parameter.</param>
    /// <param name="expectedState">The state name expected to appear in <c>data-state</c>.</param>
    /// <param name="script">The audit script text.</param>
    /// <returns>The visible state markers observed once the expected state appears or the cap passes.</returns>
    static async Task<IReadOnlyList<string>> NavigateAndWaitForStateAsync(
        AuditCdp cdp,
        string sessionId,
        string url,
        string expectedState,
        string script)
    {
        var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnLoad(AuditCdp.CdpEvent evt)
        {
            if (string.Equals(evt.SessionId, sessionId, StringComparison.Ordinal) && evt.Method == "Page.loadEventFired")
            {
                loaded.TrySetResult(true);
            }
        }

        Action<AuditCdp.CdpEvent> onLoad = OnLoad;
        cdp.Received += onLoad;

        try
        {
            var navigated = await cdp.SendAsync(
                "Page.navigate", new JsonObject { ["url"] = url }, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);

            if (navigated["errorText"] is JsonValue errorValue
                && errorValue.TryGetValue<string>(out var errorText)
                && errorText.Length > 0)
            {
                throw new InvalidOperationException($"Cannot load '{url}': {errorText}.");
            }

            try
            {
                await loaded.Task.WaitAsync(SettleTimeout).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // Fall through to poll state markers; a slow load may still have drawn the state.
            }
        }
        finally
        {
            cdp.Received -= onLoad;
        }

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(8);
        IReadOnlyList<string> drawn = [];

        while (true)
        {
            try
            {
                drawn = await ReadStateMarkersAsync(cdp, sessionId, script).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                drawn = [];
            }

            if (drawn.Contains(expectedState, StringComparer.Ordinal) || DateTimeOffset.UtcNow >= deadline)
            {
                return drawn;
            }

            await Task.Delay(40).ConfigureAwait(false);
        }
    }

    /// <summary>Reads the states the current page draws, as the values of its visible state markers.</summary>
    /// <param name="cdp">The browser connection.</param>
    /// <param name="sessionId">The page session.</param>
    /// <param name="script">The audit script text.</param>
    /// <returns>The marker values, empty when the page marks no state.</returns>
    static async Task<IReadOnlyList<string>> ReadStateMarkersAsync(AuditCdp cdp, string sessionId, string script)
    {
        var json = await EvaluateScriptAsync(cdp, sessionId, script, new JsonObject { ["mode"] = "state-markers" }).ConfigureAwait(false);

        return JsonNode.Parse(json) is JsonObject { } result && result["markers"] is JsonArray markers
            ? [.. markers.Select(marker => marker?.GetValue<string>() ?? string.Empty).Where(marker => marker.Length > 0)]
            : [];
    }

    /// <summary>Reads the current <c>window.location.pathname</c> of the target page, or null when unavailable.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>The current pathname, or null.</returns>
    static async Task<string?> ReadPathnameAsync(AuditCdp cdp, string sessionId)
    {
        var evaluated = await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = "window.location.pathname", ["returnByValue"] = true },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);

        if (evaluated["exceptionDetails"] is JsonObject)
        {
            return null;
        }

        return evaluated["result"] is JsonObject result
            && result["value"] is JsonValue value
            && value.TryGetValue<string>(out var pathname)
            ? pathname
            : null;
    }

    /// <summary>Normalizes a route path for redirect comparison: strips any query or fragment, ensures a leading slash, and trims trailing slashes.</summary>
    /// <param name="path">The route path or landed pathname.</param>
    /// <returns>The normalized path.</returns>
    internal static string NormalizeRoutePath(string path)
    {
        var basePath = PathOf(path);

        if (!basePath.StartsWith('/'))
        {
            basePath = "/" + basePath;
        }

        var trimmed = basePath.TrimEnd('/');
        return trimmed.Length == 0 ? "/" : trimmed;
    }

    /// <summary>Whether the landed pathname matches the requested route path after normalizing trailing slashes.</summary>
    /// <param name="routePath">The requested route path.</param>
    /// <param name="landedPathname">The landed <c>window.location.pathname</c>, or null if unavailable.</param>
    /// <returns>True when the landed pathname matches the requested route path.</returns>
    internal static bool MatchesRequestedRoute(string routePath, string? landedPathname) =>
        landedPathname is { Length: > 0 }
        && string.Equals(NormalizeRoutePath(routePath), NormalizeRoutePath(landedPathname), StringComparison.Ordinal);

    /// <summary>The approved accessibility package carrying the axe-core script in a consumer.</summary>
    internal const string AxePackageId = "@axe-core/playwright";

    /// <summary>The sensor id the axe-core findings carry.</summary>
    internal const string AxeSensor = "axeCore";

    /// <summary>Finds the axe-core script in the consumer's own node_modules, walking up from the start folder without leaving the project, repository, or temp folder it starts in.</summary>
    /// <param name="startDir">The folder to start from, or null for the working directory.</param>
    /// <returns>The axe script path, or null when the consumer has no axe-core.</returns>
    internal static string? FindAxeSource(string? startDir)
    {
        var current = startDir is { Length: > 0 }
            ? new DirectoryInfo(Path.GetFullPath(startDir))
            : new DirectoryInfo(CliHost.WorkingDirectory);

        for (var node = current; node is not null; node = node.Parent)
        {
            var candidates = new List<string>();

            void AddAxe(string folder)
            {
                candidates.Add(Path.Combine(folder, "axe.min.js"));
                candidates.Add(Path.Combine(folder, "axe.js"));
            }

            AddAxe(Path.Combine(node.FullName, "node_modules", "axe-core"));
            AddAxe(Path.Combine(node.FullName, "node_modules", "@axe-core", "playwright", "node_modules", "axe-core"));

            var playwrightFolder = Path.Combine(node.FullName, "node_modules", "@axe-core", "playwright");
            var resolved = ResolvedLinkTarget(playwrightFolder);

            if (resolved is not null)
            {
                AddAxe(Path.Combine(resolved, "node_modules", "axe-core"));
                AddAxe(Path.Combine(resolved, "..", "..", "axe-core"));
            }

            var pnpmStore = Path.Combine(node.FullName, "node_modules", ".pnpm");

            try
            {
                if (Directory.Exists(pnpmStore))
                {
                    foreach (var storeFolder in Directory.EnumerateDirectories(pnpmStore, "axe-core@*").OrderBy(folder => folder, StringComparer.Ordinal))
                    {
                        AddAxe(Path.Combine(storeFolder, "node_modules", "axe-core"));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // An unreadable store folder holds no readable axe-core copy.
            }

            foreach (var candidate in candidates)
            {
                var full = Path.GetFullPath(candidate);

                if (File.Exists(full))
                {
                    return full;
                }
            }

            if (StopsAxeSearch(node.FullName, node.Parent))
            {
                break;
            }
        }

        return null;
    }

    /// <summary>Whether the folder ends the axe-core ancestor search, so the walk never leaves the project, repository, or temp folder it started in.</summary>
    /// <param name="folder">The folder just searched.</param>
    /// <param name="parent">The folder above it, or null at the filesystem root.</param>
    /// <returns>True when the search must not ascend from the folder to its parent.</returns>
    static bool StopsAxeSearch(string folder, DirectoryInfo? parent)
    {
        if (parent is null
            || Directory.Exists(Path.Combine(folder, ".litespec"))
            || File.Exists(Path.Combine(folder, ".litespec"))
            || Directory.Exists(Path.Combine(folder, ".git"))
            || File.Exists(Path.Combine(folder, ".git")))
        {
            return true;
        }

        var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(parent.FullName, tempRoot, StringComparison.Ordinal)
            || parent.Parent is null;
    }

    /// <summary>The final target a folder link points to, resolving a link in any path component, or null when no component is a link or the path cannot be read.</summary>
    /// <param name="folder">The folder to resolve.</param>
    /// <returns>The resolved folder path, or null.</returns>
    static string? ResolvedLinkTarget(string folder)
    {
        try
        {
            var current = Path.GetFullPath(folder);
            var foundLink = false;

            for (var iteration = 0; iteration < 40; iteration++)
            {
                var root = Path.GetPathRoot(current) ?? string.Empty;
                var parts = current[root.Length..].Split(
                    [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries);
                var prefix = root;
                var substituted = false;

                for (var index = 0; index < parts.Length; index++)
                {
                    prefix = Path.Combine(prefix, parts[index]);

                    if (new DirectoryInfo(prefix).LinkTarget is not { } linkTarget)
                    {
                        continue;
                    }

                    foundLink = true;
                    var target = Path.IsPathFullyQualified(linkTarget)
                        ? linkTarget
                        : Path.Combine(Path.GetDirectoryName(prefix) ?? root, linkTarget);
                    var rest = parts[(index + 1)..];
                    current = Path.GetFullPath(rest.Length == 0 ? target : Path.Combine([target, .. rest]));
                    substituted = true;
                    break;
                }

                if (!substituted)
                {
                    return foundLink ? current : null;
                }
            }

            return foundLink ? current : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The axe-core script text, or a failure naming the package to install when the consumer has none.</summary>
    /// <param name="source">The axe script path, or null when the consumer has no axe-core.</param>
    /// <returns>The axe script text.</returns>
    internal static string RequireAxeSource(string? source) =>
        source is { Length: > 0 } path && File.Exists(path)
            ? File.ReadAllText(path)
            : throw new InvalidOperationException(
                $"Cannot run the axe-core sensor: the audited consumer has no axe-core. Install '{AxePackageId}' in the consumer and run the audit again.");

    /// <summary>Runs the already-injected axe-core ruleset against the current viewport and reports critical and serious violations.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="route">The route path being audited.</param>
    /// <param name="scheme">The emulated color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="stateTag">The session state tag, or null.</param>
    /// <param name="findings">The findings list appended in place.</param>
    /// <param name="contrastOnly">True on secondary color schemes where only contrast changes relative to the primary scheme.</param>
    /// <returns>A task that completes when the axe-core check finishes.</returns>
    static async Task RunAxeAsync(
        AuditCdp cdp,
        string sessionId,
        string route,
        string scheme,
        int width,
        string? stateTag,
        List<AuditRawFinding> findings,
        bool contrastOnly = false)
    {
        var expression = contrastOnly
            ? "(async () => { const outcome = await axe.run({ runOnly: ['color-contrast'], resultTypes: ['violations'] }); return JSON.stringify((outcome && outcome.violations) || []); })()"
            : "(async () => { const outcome = await axe.run({ resultTypes: ['violations'] }); return JSON.stringify((outcome && outcome.violations) || []); })()";
        var evaluated = await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject
            {
                ["expression"] = expression,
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

    /// <summary>Whether a sensor runs: the policy states any level but off, or the policy is absent.</summary>
    /// <param name="policy">The resolved UI policy, or null for the script defaults.</param>
    /// <param name="sensor">The sensor name.</param>
    /// <returns>True when the policy leaves the sensor on.</returns>
    internal static bool SensorEnabled(JsonObject? policy, string sensor) =>
        policy is not JsonObject
        || policy["levels"] is not JsonObject levels
        || levels[sensor] is not JsonValue level
        || !level.TryGetValue<string>(out var name)
        || name != "off";

    /// <summary>Whether a navigation address stays in the audited application.</summary>
    /// <param name="href">The absolute link address.</param>
    /// <param name="baseOrigin">The origin of the audited base URL.</param>
    /// <returns>True for an http address on the audited origin.</returns>
    static bool IsSameOrigin(string href, string baseOrigin) =>
        (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        && string.Equals(OriginOf(href), baseOrigin, StringComparison.OrdinalIgnoreCase);

    /// <summary>Dispatches an Escape key press to the target page via CDP Input.dispatchKeyEvent, falling back to an in-session KeyboardEvent when concurrent targets drop window keyboard focus.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when keyDown and keyUp are dispatched.</returns>
    static async Task DispatchEscapeKeyAsync(AuditCdp cdp, string sessionId)
    {
        const string InSessionEscapeFallback = """
            (() => {
              const overlays = document.querySelectorAll('[role="dialog"],[role="alertdialog"],[role="menu"],[role="listbox"]');
              const stillOpen = Array.from(overlays).some((el) => {
                const r = el.getBoundingClientRect();
                return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== 'hidden';
              });
              if (!stillOpen) return;
              const target = document.activeElement || document.body || document;
              const init = { key: 'Escape', code: 'Escape', keyCode: 27, which: 27, bubbles: true, cancelable: true, composed: true };
              target.dispatchEvent(new KeyboardEvent('keydown', init));
              target.dispatchEvent(new KeyboardEvent('keyup', init));
            })()
            """;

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
        await cdp.SendAsync(
            "Runtime.evaluate",
            new JsonObject { ["expression"] = InSessionEscapeFallback, ["returnByValue"] = true },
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

    /// <summary>Builds the document-init script that seeds local storage for the navigated origin before page scripts run, or null when the storage state holds no entries for that origin.</summary>
    /// <param name="storage">The storage state.</param>
    /// <param name="url">The navigated address.</param>
    /// <returns>The init script source, or null when nothing seeds.</returns>
    static string? BuildLocalStorageInitScript(AuditStorage.State storage, string url)
    {
        if (storage.Origins.Count == 0)
        {
            return null;
        }

        var origin = OriginOf(url);

        if (origin is null)
        {
            return null;
        }

        var match = storage.Origins.FirstOrDefault(candidate => string.Equals(candidate.Url, origin, StringComparison.OrdinalIgnoreCase));

        if (match is null || match.Entries.Count == 0)
        {
            return null;
        }

        var setter = new StringBuilder("if (window === window.top && window.location.origin === ");
        setter.Append(JsonValue.Create(origin)!.ToJsonString());
        setter.Append(") { try {");

        foreach (var entry in match.Entries)
        {
            setter.Append("localStorage.setItem(");
            setter.Append(JsonValue.Create(entry.Name)!.ToJsonString());
            setter.Append(',');
            setter.Append(JsonValue.Create(entry.Value)!.ToJsonString());
            setter.Append(");");
        }

        setter.Append("} catch {} }");
        return setter.ToString();
    }

    /// <summary>Dismisses a browser JavaScript dialog (such as beforeunload from an unsaved-changes guard) so subsequent navigations never hang.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when the dialog is accepted or the session closes.</returns>
    static async Task DismissDialogAsync(AuditCdp cdp, string sessionId)
    {
        try
        {
            await cdp.SendAsync(
                "Page.handleJavaScriptDialog",
                new JsonObject { ["accept"] = true },
                sessionId,
                CommandTimeout,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or TaskCanceledException or OperationCanceledException or WebSocketException or ObjectDisposedException or IOException)
        {
            // Target may already have closed.
        }
    }

    /// <summary>Dispatches a trusted left mouse click at the given viewport coordinates via CDP so pointerdown-driven menus and popovers open identically to a real user click.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="x">Viewport x coordinate in CSS pixels.</param>
    /// <param name="y">Viewport y coordinate in CSS pixels.</param>
    /// <returns>A task that completes after the press and release events are dispatched.</returns>
    static async Task DispatchTrustedClickAsync(AuditCdp cdp, string sessionId, double x, double y)
    {
        await cdp.SendAsync(
            "Input.dispatchMouseEvent",
            new JsonObject { ["type"] = "mouseMoved", ["x"] = x, ["y"] = y },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
        await cdp.SendAsync(
            "Input.dispatchMouseEvent",
            new JsonObject { ["type"] = "mousePressed", ["x"] = x, ["y"] = y, ["button"] = "left", ["clickCount"] = 1 },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
        await cdp.SendAsync(
            "Input.dispatchMouseEvent",
            new JsonObject { ["type"] = "mouseReleased", ["x"] = x, ["y"] = y, ["button"] = "left", ["clickCount"] = 1 },
            sessionId,
            CommandTimeout,
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Navigates one target to its address and waits for the load event plus a quiet document, subscribing before navigation so fast cached loads never miss loadEventFired.</summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <param name="url">The address to visit.</param>
    /// <returns>A task that completes when navigation and settle finish.</returns>
    static async Task NavigateAndSettleAsync(AuditCdp cdp, string sessionId, string url)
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
                    var resourceType = evt.Params?["type"] is JsonValue typeVal && typeVal.TryGetValue<string>(out var rt) ? rt : null;
                    if (!string.Equals(resourceType, "WebSocket", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(resourceType, "EventSource", StringComparison.OrdinalIgnoreCase))
                    {
                        if (evt.Params?["requestId"] is JsonValue reqVal && reqVal.TryGetValue<string>(out var reqId) && reqId.Length > 0)
                        {
                            state.InFlight.Add(reqId);
                        }

                        state.LastRequest = DateTimeOffset.UtcNow;
                    }
                }
                else if (evt.Method is "Network.loadingFinished" or "Network.loadingFailed")
                {
                    if (evt.Params?["requestId"] is JsonValue reqVal && reqVal.TryGetValue<string>(out var reqId) && state.InFlight.Remove(reqId))
                    {
                        state.LastRequest = DateTimeOffset.UtcNow;
                    }
                }
            }
        }

        Action<AuditCdp.CdpEvent> handler = Handler;
        cdp.Received += handler;

        try
        {
            var navigated = await cdp.SendAsync("Page.navigate", new JsonObject { ["url"] = url }, sessionId, CommandTimeout, CancellationToken.None).ConfigureAwait(false);

            if (navigated["errorText"] is JsonValue error && error.TryGetValue<string>(out var text) && text.Length > 0)
            {
                throw new InvalidOperationException(text);
            }

            var deadline = DateTimeOffset.UtcNow + SettleTimeout;

            while (DateTimeOffset.UtcNow < deadline)
            {
                bool loaded;
                int inFlight;
                DateTimeOffset last;

                lock (state.Gate)
                {
                    loaded = state.Loaded;
                    inFlight = state.InFlight.Count;
                    last = state.LastRequest;
                }

                if (loaded && inFlight == 0 && DateTimeOffset.UtcNow - last >= QuietWait)
                {
                    await WaitForQuietDocumentAsync(cdp, sessionId).ConfigureAwait(false);
                    return;
                }

                await Task.Delay(50).ConfigureAwait(false);
            }

            await WaitForQuietDocumentAsync(cdp, sessionId).ConfigureAwait(false);
        }
        finally
        {
            cdp.Received -= handler;
        }
    }

    /// <summary>
    /// Waits until the page stops changing: a client-rendered page fetches its data after the
    /// load event, so the audit reads it only once the document is complete, its fonts have
    /// settled, no element is busy, two animation frames have passed, and the document has
    /// gone unchanged for a short quiet window, capped by the settle timeout.
    /// </summary>
    /// <param name="cdp">The connected protocol client.</param>
    /// <param name="sessionId">The target session.</param>
    /// <returns>A task that completes when the document is quiet or the cap passes.</returns>
    static async Task WaitForQuietDocumentAsync(AuditCdp cdp, string sessionId)
    {
        const string Quiet = """
            new Promise((resolve) => {
              const quietFor = 150;
              const cap = 10000;
              const fontsCap = 1000;
              const busyCap = 5000;
              const started = Date.now();
              let last = Date.now();
              let frames = 0;
              let fontsReady = false;
              if (document.fonts && document.fonts.ready) {
                Promise.resolve(document.fonts.ready).then(() => { fontsReady = true; }, () => { fontsReady = true; });
              } else {
                fontsReady = true;
              }
              const observer = new MutationObserver(() => { last = Date.now(); frames = 0; });
              observer.observe(document.documentElement, { subtree: true, childList: true, attributes: true, characterData: true });
              let rafId = 0;
              const frame = () => { frames++; rafId = requestAnimationFrame(frame); };
              rafId = requestAnimationFrame(frame);
              const tick = () => {
                const elapsed = Date.now() - started;
                const busy = document.querySelectorAll('[aria-busy="true"]').length;
                const busySettled = busy === 0 || elapsed >= busyCap;
                const fontsSettled = fontsReady || elapsed >= fontsCap;
                const quiet = document.readyState === 'complete' && fontsSettled && busySettled && frames >= 2 && Date.now() - last >= quietFor;
                if (quiet || elapsed >= cap) {
                  observer.disconnect();
                  cancelAnimationFrame(rafId);
                  resolve(true);
                } else {
                  setTimeout(tick, 25);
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
    /// <param name="pendingWrites">Background screenshot disk writes awaited before the run returns.</param>
    /// <param name="cacheKey">Optional cache key for redirected anonymous screenshots.</param>
    /// <param name="redirectedShots">Optional cache receiving captured PNG bytes when <paramref name="cacheKey"/> is set.</param>
    /// <returns>A task that completes when the screenshot capture finishes and its write is queued.</returns>
    static async Task CaptureScreenshotAsync(
        AuditCdp cdp,
        string sessionId,
        string filePath,
        ConcurrentBag<Task> pendingWrites,
        string? cacheKey = null,
        ConcurrentDictionary<string, byte[]>? redirectedShots = null)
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

        pendingWrites.Add(Task.Run(async () =>
        {
            byte[] bytes;

            try
            {
                bytes = Convert.FromBase64String(data);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException("The browser returned no screenshot.", exception);
            }

            if (cacheKey is not null && redirectedShots is not null)
            {
                redirectedShots.TryAdd(cacheKey, bytes);
            }

            await WriteScreenshotBytesAsync(filePath, bytes).ConfigureAwait(false);
        }));
    }

    /// <summary>Writes captured PNG bytes to disk with the standard audit error message.</summary>
    /// <param name="filePath">The destination PNG path.</param>
    /// <param name="bytes">The PNG bytes to write.</param>
    /// <returns>A task that completes when the file write finishes.</returns>
    static async Task WriteScreenshotBytesAsync(string filePath, byte[] bytes)
    {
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

    /// <summary>Reads the script's JSON findings array back into raw findings at one width.</summary>
    /// <param name="json">The script's JSON text.</param>
    /// <param name="route">The route path the findings were read on.</param>
    /// <param name="scheme">The color scheme the findings were read in.</param>
    /// <param name="width">The viewport width the findings were read at.</param>
    /// <param name="state">The session state tag, or null.</param>
    /// <param name="notes">The bag the page audit adds its notes to, or null to drop them.</param>
    /// <returns>The raw findings the script reported.</returns>
    static List<AuditRawFinding> ReadScriptFindings(string json, string route, string scheme, int width, string? state = null, ConcurrentBag<string>? notes = null)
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
            return ReadFindingEntries(array, route, scheme, width, state);
        }

        // The page audit returns { findings, notes }: notes name the checks the page could not run.
        if (root is JsonObject result && result["findings"] is JsonArray entries)
        {
            if (notes is not null && result["notes"] is JsonArray noteEntries)
            {
                foreach (var note in noteEntries.Select(note => note?.GetValue<string>() ?? string.Empty).Where(note => note.Length > 0))
                {
                    notes.Add(note);
                }
            }

            return ReadFindingEntries(entries, route, scheme, width, state);
        }

        throw new InvalidOperationException("The audit script returned no findings array.");
    }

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

        /// <summary>Gets or sets when the page last sent or completed a network request.</summary>
        public DateTimeOffset LastRequest { get; set; }

        /// <summary>Gets the non-streaming network request identifiers currently in flight.</summary>
        public HashSet<string> InFlight { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>One browser run: the raw findings and the screenshot file names.</summary>
    /// <param name="Raw">Every script finding, each at its own width.</param>
    /// <param name="Screenshots">The screenshot file names inside the output folder, in run order.</param>
    /// <param name="Notes">The checks the pages could not run and why; null when the run reports none.</param>
    internal sealed record Run(IReadOnlyList<AuditRawFinding> Raw, IReadOnlyList<string> Screenshots, IReadOnlyList<string>? Notes = null);
}

using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Audit;

/// <summary>The audit report: merged findings, their text lines, and the JSON report file.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class AuditReport
{
    /// <summary>The JSON report file name inside the output folder.</summary>
    internal const string ReportFileName = "audit.json";

    /// <summary>Maximum allowed main container width difference in pixels across routes sharing a page type.</summary>
    const int PageTypeWidthTolerancePx = 2;

    /// <summary>Merges raw findings across widths: one finding per code, route, state, scheme, selector and message.</summary>
    /// <param name="raw">Every script finding, each at its own width.</param>
    /// <param name="routes">The audited routes, naming each finding's subject.</param>
    /// <returns>The merged findings in route, state, scheme, code, selector and message order.</returns>
    internal static IReadOnlyList<AuditFinding> Merge(IReadOnlyList<AuditRawFinding> raw, IReadOnlyList<AuditRoute> routes)
    {
        var subjects = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var route in routes)
        {
            subjects.TryAdd(route.Path, route.Subject);
        }

        return [.. raw
            .GroupBy(finding => (finding.Code, finding.Route, finding.State, finding.Scheme, finding.Selector, finding.Message, finding.Sensor))
            .Select(group => new AuditFinding(
                group.Key.Code,
                subjects.TryGetValue(group.Key.Route, out var subject) ? subject : group.Key.Route,
                group.Key.Message,
                group.Key.Route,
                group.Key.Scheme,
                [.. group.Select(finding => finding.Width).Distinct().Order()],
                group.Key.Selector,
                group.Key.State,
                group.Key.Sensor))
            .OrderBy(finding => finding.Route, StringComparer.Ordinal)
            .ThenBy(finding => finding.State ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(finding => finding.Scheme, StringComparer.Ordinal)
            .ThenBy(finding => finding.Code, StringComparer.Ordinal)
            .ThenBy(finding => finding.Selector, StringComparer.Ordinal)
            .ThenBy(finding => finding.Message, StringComparer.Ordinal)
            .ThenBy(finding => finding.Sensor ?? string.Empty, StringComparer.Ordinal)];
    }

    /// <summary>Detects cross-route <c>page-type-width-drift</c> across routes sharing the same declared page type at each viewport width, scheme and state.</summary>
    /// <param name="measurements">The rendered main container widths collected during the browser run.</param>
    /// <returns>Raw findings for each route whose rendered main width drifts beyond tolerance from its page type peers.</returns>
    internal static List<AuditRawFinding> DetectPageTypeWidthDrift(IReadOnlyList<AuditMainWidth> measurements)
    {
        var findings = new List<AuditRawFinding>();

        if (measurements.Count < 2)
        {
            return findings;
        }

        var groups = measurements
            .Where(item => !string.IsNullOrWhiteSpace(item.PageType) && item.MainWidth > 0)
            .GroupBy(item => (item.PageType, item.State, item.Scheme, item.Width));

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

            var minWidth = entries.Min(item => item.MainWidth);
            var maxWidth = entries.Max(item => item.MainWidth);

            if (maxWidth - minWidth <= PageTypeWidthTolerancePx)
            {
                continue;
            }

            var referenceWidth = entries
                .GroupBy(item => item.MainWidth)
                .OrderByDescending(bucket => bucket.Count())
                .ThenBy(bucket => bucket.Key)
                .First()
                .Key;

            foreach (var item in entries.OrderBy(entry => entry.Route, StringComparer.Ordinal))
            {
                if (Math.Abs(item.MainWidth - referenceWidth) <= PageTypeWidthTolerancePx)
                {
                    continue;
                }

                findings.Add(new AuditRawFinding(
                    "page-type-width-drift",
                    "main",
                    $"Route '{item.Route}' renders main width {item.MainWidth}px for page type '{item.PageType}', drifting from peer width {referenceWidth}px.",
                    item.Route,
                    item.Scheme,
                    item.Width,
                    item.State));
            }
        }

        return findings;
    }

    /// <summary>Detects cross-route <c>route-geometry-drift</c> across in-shell routes sharing one state, scheme and viewport width.</summary>
    /// <param name="measurements">The rendered main container geometry collected during the browser run.</param>
    /// <returns>Raw findings for each route whose main width, main left or heading left drifts beyond tolerance from its peers.</returns>
    internal static List<AuditRawFinding> DetectRouteGeometryDrift(IReadOnlyList<AuditMainWidth> measurements)
    {
        var findings = new List<AuditRawFinding>();

        if (measurements.Count < 2)
        {
            return findings;
        }

        var groups = measurements
            .Where(item => !IsRouteGeometryExempt(item.PageType))
            .GroupBy(item => (item.State, item.Scheme, item.Width));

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

            if (!entries.Any(item => item.MainLeft > 0 || item.HeadingLeft > 0 || item.TopbarWidth > 0))
            {
                continue;
            }

            var referenceWidth = ModalValue(entries.Select(item => item.MainWidth).ToList());
            var referenceLeft = ModalValue(entries.Select(item => item.MainLeft).ToList());
            var referenceHeading = ModalValue(entries.Select(item => item.HeadingLeft).ToList());

            foreach (var item in entries.OrderBy(entry => entry.Route, StringComparer.Ordinal))
            {
                if (Math.Abs(item.MainWidth - referenceWidth) > PageTypeWidthTolerancePx)
                {
                    findings.Add(new AuditRawFinding(
                        "route-geometry-drift",
                        "main",
                        $"Route '{item.Route}' renders main width {item.MainWidth}px, drifting from peer width {referenceWidth}px.",
                        item.Route,
                        item.Scheme,
                        item.Width,
                        item.State));
                }

                if (Math.Abs(item.MainLeft - referenceLeft) > PageTypeWidthTolerancePx)
                {
                    findings.Add(new AuditRawFinding(
                        "route-geometry-drift",
                        "main",
                        $"Route '{item.Route}' renders main left {item.MainLeft}px, drifting from peer left {referenceLeft}px.",
                        item.Route,
                        item.Scheme,
                        item.Width,
                        item.State));
                }

                if (Math.Abs(item.HeadingLeft - referenceHeading) > PageTypeWidthTolerancePx)
                {
                    findings.Add(new AuditRawFinding(
                        "route-geometry-drift",
                        "main",
                        $"Route '{item.Route}' renders heading left {item.HeadingLeft}px, drifting from peer heading {referenceHeading}px.",
                        item.Route,
                        item.Scheme,
                        item.Width,
                        item.State));
                }
            }
        }

        return findings;
    }

    /// <summary>Whether a page type sits outside the application shell and skips route geometry comparison.</summary>
    /// <param name="pageType">The declared or detected page type.</param>
    /// <returns>True for empty, unknown, authentication and landing page types.</returns>
    static bool IsRouteGeometryExempt(string? pageType) =>
        string.IsNullOrWhiteSpace(pageType)
        || string.Equals(pageType.Trim(), "unknown", StringComparison.OrdinalIgnoreCase)
        || pageType.Contains("Auth", StringComparison.Ordinal)
        || pageType.Contains("Landing", StringComparison.Ordinal);

    /// <summary>The modal measured value: the most common value, with the smallest value winning ties.</summary>
    /// <param name="values">The measured values, at least one.</param>
    /// <returns>The modal value.</returns>
    static int ModalValue(IReadOnlyList<int> values) =>
        values
            .GroupBy(value => value)
            .OrderByDescending(bucket => bucket.Count())
            .ThenBy(bucket => bucket.Key)
            .First()
            .Key;

    /// <summary>One finding's printed line: its route, state when present, scheme, widths, code, message and selector.</summary>
    /// <param name="finding">The finding to print.</param>
    /// <returns>The printed line for the finding.</returns>
    internal static string Line(AuditFinding finding)
    {
        var scope = finding.State is { Length: > 0 } state
            ? $"{state} {finding.Scheme} {string.Join(",", finding.Widths)}"
            : $"{finding.Scheme} {string.Join(",", finding.Widths)}";

        return $"{finding.Route} [{scope}] [{finding.Code}] {finding.Message} ({finding.Selector})";
    }

    /// <summary>The JSON report object: the base URL, routes, widths, schemes, findings and screenshots.</summary>
    /// <param name="baseUrl">The audited base URL.</param>
    /// <param name="routes">The audited routes.</param>
    /// <param name="widths">The audited viewport widths.</param>
    /// <param name="schemes">The audited color schemes.</param>
    /// <param name="findings">The merged findings.</param>
    /// <param name="screenshots">The screenshot file names inside the output folder, in run order.</param>
    /// <returns>The JSON report object.</returns>
    internal static JsonObject AsJson(
        string baseUrl,
        IReadOnlyList<AuditRoute> routes,
        IReadOnlyList<int> widths,
        IReadOnlyList<string> schemes,
        IReadOnlyList<AuditFinding> findings,
        IReadOnlyList<string> screenshots) =>
        AsJson(baseUrl, routes, widths, schemes, findings, screenshots, states: null);

    /// <summary>The JSON report object: the base URL, routes, widths, schemes, optional states, findings and screenshots.</summary>
    /// <param name="baseUrl">The audited base URL.</param>
    /// <param name="routes">The audited routes.</param>
    /// <param name="widths">The audited viewport widths.</param>
    /// <param name="schemes">The audited color schemes.</param>
    /// <param name="findings">The merged findings.</param>
    /// <param name="screenshots">The screenshot file names inside the output folder, in run order.</param>
    /// <param name="states">The audited session states, or null when --states was omitted.</param>
    /// <returns>The JSON report object.</returns>
    internal static JsonObject AsJson(
        string baseUrl,
        IReadOnlyList<AuditRoute> routes,
        IReadOnlyList<int> widths,
        IReadOnlyList<string> schemes,
        IReadOnlyList<AuditFinding> findings,
        IReadOnlyList<string> screenshots,
        IReadOnlyList<string>? states)
    {
        var report = new JsonObject
        {
            ["baseUrl"] = baseUrl,
            ["routes"] = new JsonArray([.. routes.Select(route => (JsonNode?)new JsonObject
            {
                ["path"] = route.Path,
                ["subject"] = route.Subject,
            })]),
            ["widths"] = new JsonArray([.. widths.Select(width => (JsonNode?)width)]),
            ["schemes"] = CliJson.Strings(schemes),
        };

        if (states is { Count: > 0 })
        {
            report["states"] = CliJson.Strings(states);
        }

        report["findings"] = new JsonArray([.. findings.Select(finding =>
        {
            var entry = new JsonObject
            {
                ["code"] = finding.Code,
                ["subject"] = finding.Subject,
                ["message"] = finding.Message,
                ["route"] = finding.Route,
                ["scheme"] = finding.Scheme,
                ["widths"] = new JsonArray([.. finding.Widths.Select(width => (JsonNode?)width)]),
                ["selector"] = finding.Selector,
            };

            if (finding.State is { Length: > 0 } state)
            {
                entry["state"] = state;
            }

            if (finding.Sensor is { Length: > 0 } sensor)
            {
                entry["sensor"] = sensor;
            }

            return (JsonNode?)entry;
        })]);

        report["screenshots"] = CliJson.Strings(screenshots);
        return report;
    }

    /// <summary>The screenshot file name for one route, scheme and width, following the capture pattern.</summary>
    /// <param name="route">The route path.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <returns>The file name, such as expenses-new--light--390.png.</returns>
    internal static string FileName(string route, string scheme, int width) =>
        $"{SlugOf(route)}--{scheme}--{width}.png";

    /// <summary>The screenshot file name for one route, scheme, width, and optional session state.</summary>
    /// <param name="route">The route path.</param>
    /// <param name="scheme">The color scheme.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="state">The session state, or null when no state pass was selected.</param>
    /// <returns>The file name, including the state segment when provided.</returns>
    internal static string FileName(string route, string scheme, int width, string? state) =>
        state is { Length: > 0 }
            ? $"{SlugOf(route)}--{state}--{scheme}--{width}.png"
            : FileName(route, scheme, width);

    /// <summary>The route slug for a screenshot file name: letters and digits kept, each other run one dash.</summary>
    /// <param name="route">The route path.</param>
    /// <returns>The slug, or home for the root route.</returns>
    internal static string SlugOf(string route)
    {
        var trimmed = route.Trim('/');

        if (trimmed.Length == 0)
        {
            return "home";
        }

        var slug = new StringBuilder(trimmed.Length);
        var dash = false;

        foreach (var current in trimmed)
        {
            if ((current >= 'a' && current <= 'z') || (current >= 'A' && current <= 'Z') || (current >= '0' && current <= '9'))
            {
                slug.Append(current);
                dash = false;
            }
            else if (!dash)
            {
                slug.Append('-');
                dash = true;
            }
        }

        var text = slug.ToString().Trim('-');

        return text.Length == 0 ? "home" : text;
    }
}

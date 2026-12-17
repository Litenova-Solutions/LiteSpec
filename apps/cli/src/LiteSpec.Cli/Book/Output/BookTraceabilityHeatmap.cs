using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Serve;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Book.Output;

/// <summary>
///     Builds the Live Traceability Heatmap across the ten verification dimensions
///     (<c>Spec</c>, <c>Domain</c>, <c>Persistence</c>, <c>HTTP</c>, <c>OpenAPI</c>,
///     <c>UI Hook</c>, <c>Refusal</c>, <c>Permission</c>, <c>Proof Plane</c>, and
///     <c>Freshness</c>) from either a warm <see cref="ProjectModel"/> or the
///     book's enriched record details.
/// </summary>
/// <follows>litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary</follows>
static class BookTraceabilityHeatmap
{
    /// <summary>The ordered ten heatmap columns.</summary>
    public static readonly IReadOnlyList<string> Columns =
    [
        "Spec",
        "Domain",
        "Persistence",
        "HTTP",
        "OpenAPI",
        "UI Hook",
        "Refusal",
        "Permission",
        "Proof Plane",
        "Freshness",
    ];

    /// <summary>The record types included as heatmap rows.</summary>
    static readonly HashSet<string> TraceableTypes = new(StringComparer.Ordinal)
    {
        RecordTypes.UseCase,
        RecordTypes.Aggregate,
        RecordTypes.Screen,
        RecordTypes.Reaction,
        RecordTypes.Job,
        RecordTypes.Process,
        RecordTypes.ReadModel,
        RecordTypes.Rule,
        RecordTypes.DomainEvent,
        RecordTypes.ModuleEvent,
        RecordTypes.IntegrationEvent,
        RecordTypes.ExternalSystem,
        RecordTypes.Setting,
        RecordTypes.Notification,
        RecordTypes.RuleTable,
    };

    /// <summary>Domain-layer implementation kinds.</summary>
    static readonly HashSet<string> DomainImplKinds = new(StringComparer.Ordinal)
    {
        "aggregate-root", "aggregate-state", "aggregate-method", "aggregate-part",
        "domain-event", "rule-exception", "domain-service", "typed-identifier",
        "rule-table", "rule-table-row", "validator",
    };

    /// <summary>Persistence-layer implementation kinds.</summary>
    static readonly HashSet<string> PersistenceImplKinds = new(StringComparer.Ordinal)
    {
        "repository", "persistence-part", "read-model-document", "read-model-part",
        "module-part", "event-translator",
    };

    /// <summary>HTTP / transport / application-host implementation kinds.</summary>
    static readonly HashSet<string> HttpImplKinds = new(StringComparer.Ordinal)
    {
        "endpoint", "transport-part", "pipeline-definition", "handler",
        "mcp-tool", "reaction", "job", "process-orchestrator", "process-part",
    };

    /// <summary>UI / frontend implementation kinds.</summary>
    static readonly HashSet<string> UiImplKinds = new(StringComparer.Ordinal)
    {
        "route", "frontend-part",
    };

    /// <summary>Builds the full Live Traceability Heatmap from a warm <see cref="ProjectModel"/> and its findings.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The open findings.</param>
    /// <param name="generatedOn">The ISO-8601 UTC generation timestamp.</param>
    /// <returns>The structured heatmap JSON object.</returns>
    public static JsonObject BuildFromModel(ProjectModel model, IReadOnlyList<Finding> findings, string generatedOn)
    {
        var contracts = OpenApiIndexes(model);
        var implByRecord = model.Implements
            .GroupBy(link => link.To, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var provesByClaim = model.Proves
            .GroupBy(link => Identifiers.BaseId(link.Claim), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var screenByRecord = model.Screens
            .Where(s => s.ScreenId is { Length: > 0 })
            .GroupBy(s => s.ScreenId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var screensOfferingUseCase = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

        foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
        {
            foreach (var ucId in screen.Ids(RecordFields.Offers))
            {
                if (!screensOfferingUseCase.TryGetValue(ucId, out var list))
                {
                    list = [];
                    screensOfferingUseCase[ucId] = list;
                }

                list.Add(screen);
            }
        }

        var findingsBySubject = findings
            .Where(f => f.Subject is { Length: > 0 })
            .GroupBy(f => f.Subject!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var feFacts = ModelBuilder.FrontendCodingFactsOf(model);
        var rows = new JsonArray();
        var freshCount = 0;
        var staleCount = 0;
        var unrunCount = 0;

        foreach (var record in model.Records
            .Where(r => !r.Derived && TraceableTypes.Contains(r.Type) && r.Id.Length > 0)
            .GroupBy(r => r.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            var impls = implByRecord.GetValueOrDefault(record.Id) ?? [];
            var facets = impls
                .Select(l => l.Facet)
                .OfType<string>()
                .Where(f => f.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();

            var claimIds = ClaimIdsForModel(model, record);
            var proves = claimIds.SelectMany(id => provesByClaim.GetValueOrDefault(id) ?? []).ToList();
            var planes = OrderPlanes(proves.Select(p => p.Plane).Where(p => p is { Length: > 0 })!);

            var openApiOps = FindOpenApiOps(model, record, contracts);
            var hasContracts = contracts.Count > 0;

            var status = record.Field(RecordFields.Status) ?? "draft";
            var specCell = Cell(
                string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase) ? "ok" : "partial",
                status);

            var domainKinds = impls.Where(l => DomainImplKinds.Contains(l.Kind)).Select(l => l.Kind).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var persistenceKinds = impls.Where(l => PersistenceImplKinds.Contains(l.Kind)).Select(l => l.Kind).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var httpKinds = impls.Where(l => HttpImplKinds.Contains(l.Kind)).Select(l => l.Kind).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var uiKinds = impls.Where(l => UiImplKinds.Contains(l.Kind)).Select(l => l.Kind).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

            var domainCell = EvaluateImplCell(record.Type, domainKinds, expects: record.Type is RecordTypes.Aggregate or RecordTypes.Rule or RecordTypes.DomainEvent or RecordTypes.RuleTable or RecordTypes.Setting);
            var persistenceCell = EvaluateImplCell(record.Type, persistenceKinds, expects: record.Type is RecordTypes.Aggregate or RecordTypes.ReadModel or RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent);
            var httpCell = EvaluateImplCell(record.Type, httpKinds, expects: record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job or RecordTypes.Process);

            var openApiCell = EvaluateOpenApiCell(record, openApiOps, contracts, hasContracts);
            var uiCell = EvaluateUiCell(model, record, uiKinds, screenByRecord, screensOfferingUseCase);
            var refusalCell = EvaluateRefusalCell(model, record, impls, openApiOps, feFacts.RefusalSwitches, findingsBySubject);
            var permissionCell = EvaluatePermissionCell(model, record, impls, openApiOps, findingsBySubject);

            var proofState = WarmSnapshotService.ProofStateOf(model, record);
            var proofCell = EvaluateProofPlaneCell(record.Type, planes, proofState);

            var freshness = WarmSnapshotService.FreshnessOf(model, record);
            var freshnessState = freshness switch
            {
                "fresh" => "ok",
                "stale" => "missing",
                _ => "partial",
            };

            if (freshness == "fresh")
            {
                freshCount++;
            }
            else if (freshness == "stale")
            {
                staleCount++;
            }
            else
            {
                unrunCount++;
            }

            rows.Add((JsonNode)new JsonObject
            {
                ["id"] = record.Id,
                ["type"] = record.Type,
                ["title"] = record.Title,
                ["module"] = record.Module,
                ["facets"] = CliJson.Strings(facets),
                ["proofPlanes"] = CliJson.Strings(planes),
                ["cells"] = new JsonObject
                {
                    ["Spec"] = specCell,
                    ["Domain"] = domainCell,
                    ["Persistence"] = persistenceCell,
                    ["HTTP"] = httpCell,
                    ["OpenAPI"] = openApiCell,
                    ["UI Hook"] = uiCell,
                    ["Refusal"] = refusalCell,
                    ["Permission"] = permissionCell,
                    ["Proof Plane"] = proofCell,
                    ["Freshness"] = Cell(freshnessState, freshness),
                },
            });
        }

        return new JsonObject
        {
            ["columns"] = CliJson.Strings(Columns),
            ["generatedOn"] = generatedOn,
            ["summary"] = new JsonObject
            {
                ["total"] = rows.Count,
                ["fresh"] = freshCount,
                ["stale"] = staleCount,
                ["unrun"] = unrunCount,
            },
            ["rows"] = rows,
        };
    }

    /// <summary>Builds a heatmap from enriched book record details when no live <see cref="ProjectModel"/> is attached.</summary>
    /// <param name="details">The enriched record details keyed by id.</param>
    /// <param name="generatedOn">Optional ISO-8601 UTC timestamp.</param>
    /// <returns>The structured heatmap JSON object.</returns>
    public static JsonObject BuildFromDetails(IReadOnlyDictionary<string, JsonObject> details, string? generatedOn = null)
    {
        var rows = new JsonArray();
        var freshCount = 0;
        var staleCount = 0;
        var unrunCount = 0;

        foreach (var id in details.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            var detail = details[id];
            var type = BookRender.StrProp(detail, "type") ?? "";

            if (!TraceableTypes.Contains(type))
            {
                continue;
            }

            var implEntries = (detail["impl"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var implKinds = implEntries.Select(e => BookRender.StrProp(e, "kind") ?? "").Where(k => k.Length > 0).ToList();
            var facets = (detail["facetBadges"] as JsonArray ?? [])
                .OfType<JsonValue>()
                .Select(v => v.TryGetValue<string>(out var s) ? s : "")
                .Where(s => s.Length > 0)
                .ToList();
            var planes = (detail["proofPlanes"] as JsonArray ?? [])
                .OfType<JsonValue>()
                .Select(v => v.TryGetValue<string>(out var s) ? s : "")
                .Where(s => s.Length > 0)
                .ToList();

            var domainKinds = implKinds.Where(DomainImplKinds.Contains).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var persistenceKinds = implKinds.Where(PersistenceImplKinds.Contains).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var httpKinds = implKinds.Where(HttpImplKinds.Contains).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var uiKinds = implKinds.Where(UiImplKinds.Contains).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

            var domainCell = EvaluateImplCell(type, domainKinds, expects: type is "aggregate" or "rule" or "domain-event" or "rule-table" or "setting");
            var persistenceCell = EvaluateImplCell(type, persistenceKinds, expects: type is "aggregate" or "read-model" or "module-event" or "integration-event");
            var httpCell = EvaluateImplCell(type, httpKinds, expects: type is "use-case" or "reaction" or "job" or "process");

            var uiCell = uiKinds.Count > 0 || (detail["calls"] as JsonArray)?.Count > 0 || detail["route"] is JsonObject
                ? Cell("ok", uiKinds.Count > 0 ? string.Join(", ", uiKinds) : "route")
                : Cell(type == "screen" ? "missing" : "na", type == "screen" ? "missing" : "n/a");

            var proofObj = detail["proof"] as JsonObject;
            var proofState = BookRender.StrProp(proofObj, "state") ?? (BookRender.IsTrue(detail["machine"]?["verified"]) ? "passing" : "norun");
            var freshness = BookRender.StrProp(proofObj, "status") is { Length: > 0 } sStatus
                ? sStatus
                : proofState == "passing"
                    ? "fresh"
                    : proofState == "failing"
                        ? "stale"
                        : "unrun";

            if (freshness == "fresh")
            {
                freshCount++;
            }
            else if (freshness == "stale")
            {
                staleCount++;
            }
            else
            {
                unrunCount++;
            }

            var fields = detail["fields"] as JsonObject;
            var findingsList = (detail["findings"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Select(f => BookRender.StrProp(f, "code") ?? "")
                .Where(c => c.Length > 0)
                .ToHashSet(StringComparer.Ordinal);

            var hasSpecError = findingsList.Any(c =>
                c.StartsWith("record-", StringComparison.Ordinal)
                || c.StartsWith("reference-", StringComparison.Ordinal)
                || c.StartsWith("link-", StringComparison.Ordinal));
            var statusWord = BookRender.StrProp(detail, "status") ?? BookRender.StrProp(fields, "status");
            var specCell = hasSpecError
                ? Cell("missing", "findings")
                : statusWord is { Length: > 0 }
                    ? Cell(string.Equals(statusWord, "approved", StringComparison.OrdinalIgnoreCase) ? "ok" : "partial", statusWord)
                    : Cell("ok", type);

            var hasVia = fields?["via"] is JsonArray { Count: > 0 };
            var hasOpenApiGap = findingsList.Any(c => c.StartsWith("openapi-", StringComparison.Ordinal));
            var httpObj = fields?["http"] as JsonObject;
            var httpLabel = httpObj is not null
                ? $"{BookRender.StrProp(httpObj, "method") ?? ""} {BookRender.StrProp(httpObj, "route") ?? ""}".Trim()
                : "";
            var openApiCell = type == "use-case"
                ? hasOpenApiGap
                    ? Cell("missing", "gap")
                    : httpLabel.Length > 0
                        ? Cell(implKinds.Contains("endpoint") ? "ok" : "partial", httpLabel)
                        : hasVia
                            ? Cell("partial", "declared")
                            : Cell("na", "n/a")
                : Cell("na", "n/a");

            var hasRefusalFinding = findingsList.Contains("frontend-refusal-unhandled") || findingsList.Contains("refusal-unimplemented");
            var refusalCount = fields?["results"] is JsonArray results
                ? results.OfType<JsonObject>().Count(r => BookRender.StrProp(r, "outcome") == "refusal")
                : 0;
            JsonObject refusalCell;

            if (hasRefusalFinding)
            {
                refusalCell = Cell("missing", "gap");
            }
            else if (type == "use-case" && refusalCount > 0)
            {
                refusalCell = facets.Contains("refusal-handler") || httpLabel.Length > 0
                    ? Cell("ok", refusalCount.ToString(CultureInfo.InvariantCulture))
                    : Cell("partial", $"{refusalCount} declared");
            }
            else if (type == "rule" && BookRender.StrProp(fields, "refusal") is { Length: > 0 })
            {
                var hasException = implKinds.Contains("rule-exception");
                refusalCell = Cell(hasException ? "ok" : "missing", hasException ? "exception" : "missing");
            }
            else
            {
                refusalCell = Cell("na", "n/a");
            }

            JsonObject permissionCell;

            if (type == "use-case")
            {
                var hasGrant = fields?["access"] is JsonObject access && access["grant"] is not null;
                permissionCell = hasGrant
                    ? Cell(implKinds.Contains("pipeline-definition") ? "ok" : "partial", implKinds.Contains("pipeline-definition") ? "pipeline" : "declared")
                    : Cell("na", "n/a");
            }
            else if (type == "screen" && fields?["permissions"] is JsonArray screenPerms && screenPerms.Count > 0)
            {
                var hasPermUnknown = findingsList.Contains("frontend-permission-unknown");
                var hasGate = facets.Contains("permission-gate");
                permissionCell = hasPermUnknown
                    ? Cell("missing", "unknown")
                    : Cell(hasGate ? "ok" : "partial", hasGate ? "gate" : $"{screenPerms.Count} declared");
            }
            else
            {
                permissionCell = Cell("na", "n/a");
            }

            rows.Add((JsonNode)new JsonObject
            {
                ["id"] = id,
                ["type"] = type,
                ["title"] = BookRender.StrProp(detail, "title") ?? id,
                ["module"] = BookRender.StrNode(BookRender.StrProp(detail, "module")),
                ["facets"] = CliJson.Strings(facets),
                ["proofPlanes"] = CliJson.Strings(planes),
                ["cells"] = new JsonObject
                {
                    ["Spec"] = specCell,
                    ["Domain"] = domainCell,
                    ["Persistence"] = persistenceCell,
                    ["HTTP"] = httpCell,
                    ["OpenAPI"] = openApiCell,
                    ["UI Hook"] = uiCell,
                    ["Refusal"] = refusalCell,
                    ["Permission"] = permissionCell,
                    ["Proof Plane"] = EvaluateProofPlaneCell(type, planes, proofState),
                    ["Freshness"] = Cell(freshness == "fresh" ? "ok" : freshness == "stale" ? "missing" : "partial", freshness),
                },
            });
        }

        return new JsonObject
        {
            ["columns"] = CliJson.Strings(Columns),
            ["generatedOn"] = generatedOn ?? "",
            ["summary"] = new JsonObject
            {
                ["total"] = rows.Count,
                ["fresh"] = freshCount,
                ["stale"] = staleCount,
                ["unrun"] = unrunCount,
            },
            ["rows"] = rows,
        };
    }

    /// <summary>Renders the Live Traceability Heatmap as a self-contained HTML page with optional live SSE updates.</summary>
    /// <param name="heatmap">The heatmap JSON object.</param>
    /// <param name="liveSse">Whether to attach an <c>EventSource("events")</c> live-refresh script.</param>
    /// <returns>The rendered HTML document.</returns>
    public static string RenderHtml(JsonObject heatmap, bool liveSse = true)
    {
        var summary = heatmap["summary"] as JsonObject;
        var total = summary?["total"]?.GetValue<int>() ?? 0;
        var fresh = summary?["fresh"]?.GetValue<int>() ?? 0;
        var stale = summary?["stale"]?.GetValue<int>() ?? 0;
        var unrun = summary?["unrun"]?.GetValue<int>() ?? 0;
        var generatedOn = BookRender.StrProp(heatmap, "generatedOn") ?? "";

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\">");
        sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.AppendLine("  <title>Live Traceability Heatmap</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine("    body { font-family: system-ui, -apple-system, sans-serif; margin: 1.5rem; color: #111827; background: #ffffff; }");
        sb.AppendLine("    h1 { font-size: 1.25rem; margin: 0 0 0.5rem; }");
        sb.AppendLine("    .meta { font-size: 0.875rem; color: #4b5563; margin-bottom: 1rem; display: flex; gap: 1rem; flex-wrap: wrap; }");
        sb.AppendLine("    table { width: 100%; border-collapse: collapse; font-size: 0.8125rem; }");
        sb.AppendLine("    th, td { border: 1px solid #e5e7eb; padding: 0.45rem 0.6rem; text-align: left; vertical-align: top; }");
        sb.AppendLine("    th { background: #f9fafb; font-weight: 600; position: sticky; top: 0; }");
        sb.AppendLine("    .cell-ok { background: #ecfdf5; color: #065f46; }");
        sb.AppendLine("    .cell-partial { background: #fffbeb; color: #92400e; }");
        sb.AppendLine("    .cell-missing { background: #fef2f2; color: #991b1b; }");
        sb.AppendLine("    .cell-na { background: #f9fafb; color: #6b7280; }");
        sb.AppendLine("    .badge { display: inline-block; padding: 0.1rem 0.35rem; border-radius: 0.25rem; font-size: 0.72rem; background: #eef2ff; color: #3730a3; margin: 0.1rem 0.15rem 0 0; }");
        sb.AppendLine("    .rec-title { font-weight: 500; color: #111827; margin-top: 0.15rem; }");
        sb.AppendLine("    code { font-family: ui-monospace, SFMono-Regular, monospace; font-size: 0.78rem; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("  <h1>Live Traceability Heatmap</h1>");
        sb.AppendLine($"  <div class=\"meta\"><span id=\"hm-summary\">Total: {total} | Fresh: {fresh} | Stale: {stale} | Unrun: {unrun}</span><span>Generated: <code id=\"hm-ts\">{HtmlText.Escape(generatedOn)}</code></span><span id=\"hm-status\"></span></div>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <thead><tr>");
        sb.AppendLine("      <th>Record</th>");

        foreach (var col in Columns)
        {
            sb.AppendLine($"      <th>{HtmlText.Escape(col)}</th>");
        }

        sb.AppendLine("    </tr></thead>");
        sb.AppendLine("    <tbody id=\"hm-body\">");

        foreach (var row in (heatmap["rows"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var id = BookRender.StrProp(row, "id") ?? "";
            var title = BookRender.StrProp(row, "title") ?? "";
            var cells = row["cells"] as JsonObject ?? new JsonObject();
            var facets = (row["facets"] as JsonArray ?? []).OfType<JsonValue>().Select(v => v.GetValue<string>()).ToList();

            sb.AppendLine($"      <tr data-record-id=\"{HtmlText.Escape(id)}\">");
            sb.Append($"        <td><code>{HtmlText.Escape(id)}</code>");

            if (title.Length > 0 && !string.Equals(title, id, StringComparison.Ordinal))
            {
                sb.Append($"<div class=\"rec-title\">{HtmlText.Escape(title)}</div>");
            }

            foreach (var facet in facets)
            {
                sb.Append($" <span class=\"badge\">#{HtmlText.Escape(facet)}</span>");
            }

            sb.AppendLine("</td>");

            foreach (var col in Columns)
            {
                var cell = cells[col] as JsonObject;
                var state = BookRender.StrProp(cell, "state") ?? "na";
                var label = BookRender.StrProp(cell, "label") ?? "n/a";
                var css = state switch
                {
                    "ok" => "cell-ok",
                    "partial" => "cell-partial",
                    "missing" => "cell-missing",
                    _ => "cell-na",
                };
                sb.AppendLine($"        <td data-col=\"{HtmlText.Escape(col)}\" class=\"{css}\">{HtmlText.Escape(label)}</td>");
            }

            sb.AppendLine("      </tr>");
        }

        sb.AppendLine("    </tbody>");
        sb.AppendLine("  </table>");

        if (liveSse)
        {
            sb.AppendLine("  <script>");
            sb.AppendLine("    (function () {");
            sb.AppendLine("      if (typeof EventSource === 'undefined') return;");
            sb.AppendLine("      const statusEl = document.getElementById('hm-status');");
            sb.AppendLine("      const tsEl = document.getElementById('hm-ts');");
            sb.AppendLine("      const source = new EventSource('events');");
            sb.AppendLine("      source.addEventListener('building', () => { if (statusEl) statusEl.textContent = 'Rebuilding...'; });");
            sb.AppendLine("      source.addEventListener('freshness', (ev) => {");
            sb.AppendLine("        try {");
            sb.AppendLine("          const delta = JSON.parse(ev.data);");
            sb.AppendLine("          if (tsEl && delta.generatedOn) tsEl.textContent = delta.generatedOn;");
            sb.AppendLine("          for (const ch of (delta.changes || [])) {");
            sb.AppendLine("            const tr = document.querySelector('tr[data-record-id=\"' + CSS.escape(ch.id) + '\"]');");
            sb.AppendLine("            if (!tr) continue;");
            sb.AppendLine("            const cell = tr.querySelector('td[data-col=\"Freshness\"]');");
            sb.AppendLine("            if (cell) {");
            sb.AppendLine("              cell.textContent = ch.freshness;");
            sb.AppendLine("              cell.className = ch.freshness === 'fresh' ? 'cell-ok' : (ch.freshness === 'stale' ? 'cell-missing' : 'cell-partial');");
            sb.AppendLine("            }");
            sb.AppendLine("          }");
            sb.AppendLine("        } catch {}");
            sb.AppendLine("      });");
            sb.AppendLine("      source.addEventListener('built', (ev) => {");
            sb.AppendLine("        if (statusEl) statusEl.textContent = 'Live';");
            sb.AppendLine("        if (tsEl && ev.data) tsEl.textContent = ev.data;");
            sb.AppendLine("      });");
            sb.AppendLine("      source.addEventListener('failed', (ev) => { if (statusEl) statusEl.textContent = 'Build failed: ' + ev.data; });");
            sb.AppendLine("    })();");
            sb.AppendLine("  </script>");
        }

        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }

    /// <summary>Evaluates an implementation layer cell.</summary>
    /// <param name="recordType">The record type.</param>
    /// <param name="kinds">The observed implementation kinds in that layer.</param>
    /// <param name="expects">Whether the record type expects code in this layer.</param>
    /// <returns>The cell object.</returns>
    static JsonObject EvaluateImplCell(string recordType, List<string> kinds, bool expects)
    {
        if (kinds.Count > 0)
        {
            return Cell("ok", string.Join(", ", kinds));
        }

        return expects ? Cell("missing", "missing") : Cell("na", "n/a");
    }

    /// <summary>Evaluates the OpenAPI cell using <see cref="OpenApiMetadataReader"/>.</summary>
    /// <param name="record">The record.</param>
    /// <param name="ops">Matching OpenAPI operations.</param>
    /// <param name="contracts">All loaded OpenAPI indexes.</param>
    /// <param name="hasContracts">Whether any OpenAPI contract is configured.</param>
    /// <returns>The OpenAPI cell object.</returns>
    static JsonObject EvaluateOpenApiCell(
        Record record,
        List<OpenApiOperationMetadata> ops,
        List<OpenApiMetadataIndex> contracts,
        bool hasContracts)
    {
        if (ops.Count > 0)
        {
            var first = ops[0];
            return Cell("ok", $"{first.Method} {first.Path}");
        }

        if (record.Type == RecordTypes.Aggregate && hasContracts)
        {
            var hasClosedSet = contracts.Any(c => c.ClosedSetSchemas.Values.Any(cs => Identifiers.BaseId(cs.ClosedSetAnchor) == record.Id));
            var hasTypedId = Identifiers.TrySplit(record.Id, out _, out _, out var name)
                && contracts.Any(c => c.TypedIdSchemas.Values.Any(id => string.Equals(id, Naming.Pascal(name) + "Id", StringComparison.Ordinal)));

            if (hasClosedSet || hasTypedId)
            {
                return Cell("ok", hasClosedSet && hasTypedId ? "id+state" : (hasTypedId ? "x-litespec-id" : "x-litespec-closed-set"));
            }

            return Cell("partial", "unindexed");
        }

        if (record.Type == RecordTypes.UseCase && record.Ids(RecordFields.Via).Count > 0)
        {
            return Cell(hasContracts ? "missing" : "partial", hasContracts ? "missing" : "no-contract");
        }

        return Cell("na", "n/a");
    }

    /// <summary>Evaluates the UI Hook cell from screen routes, calls, and frontend marks.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <param name="uiKinds">Observed UI implementation kinds.</param>
    /// <param name="screenByRecord">Code screens keyed by screen record id.</param>
    /// <param name="screensOfferingUseCase">Screen records offering each use case.</param>
    /// <returns>The UI Hook cell object.</returns>
    static JsonObject EvaluateUiCell(
        ProjectModel model,
        Record record,
        List<string> uiKinds,
        Dictionary<string, List<Model.Screens.CodeScreen>> screenByRecord,
        Dictionary<string, List<Record>> screensOfferingUseCase)
    {
        if (record.Type == RecordTypes.Screen)
        {
            if (screenByRecord.TryGetValue(record.Id, out var routes) && routes.Count > 0)
            {
                return Cell("ok", routes[0].Route);
            }

            return uiKinds.Count > 0 ? Cell("ok", string.Join(", ", uiKinds)) : Cell("missing", "missing");
        }

        if (record.Type == RecordTypes.UseCase)
        {
            var hasUiMark = uiKinds.Count > 0;
            var calledByRoute = model.Screens.Any(s => s.UseCases.Contains(record.Id, StringComparer.Ordinal));

            if (hasUiMark && calledByRoute)
            {
                return Cell("ok", "hook+route");
            }

            if (hasUiMark || calledByRoute)
            {
                return Cell("partial", hasUiMark ? string.Join(", ", uiKinds) : "route-call");
            }

            var offeredByScreen = screensOfferingUseCase.ContainsKey(record.Id);
            return offeredByScreen ? Cell("missing", "missing") : Cell("na", "n/a");
        }

        return uiKinds.Count > 0 ? Cell("ok", string.Join(", ", uiKinds)) : Cell("na", "n/a");
    }

    /// <summary>Evaluates the Refusal cell across declared refusals, backend exceptions, OpenAPI, and frontend switches.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <param name="impls">Implements links on the record.</param>
    /// <param name="ops">Matching OpenAPI operations.</param>
    /// <param name="switches">Extracted frontend refusal switches.</param>
    /// <param name="findingsBySubject">Open findings grouped by subject.</param>
    /// <returns>The Refusal cell object.</returns>
    static JsonObject EvaluateRefusalCell(
        ProjectModel model,
        Record record,
        List<Model.Links.ImplementsLink> impls,
        List<OpenApiOperationMetadata> ops,
        IReadOnlyList<Model.Readers.RefusalSwitchFact> switches,
        Dictionary<string, List<Finding>> findingsBySubject)
    {
        if (record.Type != RecordTypes.UseCase && record.Type != RecordTypes.Screen && record.Type != RecordTypes.Rule)
        {
            return Cell("na", "n/a");
        }

        var hasFrontendRefusalFinding = findingsBySubject.TryGetValue(record.Id, out var ownFindings)
            && ownFindings.Any(f => f.Code is "frontend-refusal-unhandled" or "refusal-unimplemented");

        if (hasFrontendRefusalFinding)
        {
            return Cell("missing", "gap");
        }

        if (record.Type == RecordTypes.UseCase)
        {
            var declaredRefusals = record.Objects(RecordFields.Results)
                .Count(entry => entry.TryGetProperty(RecordFields.Outcome, out var o) && o.ValueKind == JsonValueKind.String && o.GetString() == "refusal");

            if (declaredRefusals == 0)
            {
                return Cell("na", "n/a");
            }

            var hasOpenApi = ops.Any(op => op.Refusals.Count > 0);
            var hasFrontendSwitch = switches.Any(s => s.UseCase == record.Id || (s.Marks?.Any(m => m.StartsWith(record.Id, StringComparison.Ordinal)) ?? false));

            return (hasOpenApi || hasFrontendSwitch)
                ? Cell("ok", declaredRefusals.ToString(CultureInfo.InvariantCulture))
                : Cell("partial", $"{declaredRefusals} declared");
        }

        if (record.Type == RecordTypes.Rule)
        {
            var hasException = impls.Any(l => l.Kind == "rule-exception");
            var hasRefusal = record.Field(RecordFields.Refusal) is { Length: > 0 };
            return hasRefusal ? Cell(hasException ? "ok" : "missing", hasException ? "exception" : "missing") : Cell("na", "n/a");
        }

        return Cell("na", "n/a");
    }

    /// <summary>Evaluates the Permission cell across declared grants, pipeline definitions, OpenAPI, and frontend gates.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <param name="impls">Implements links on the record.</param>
    /// <param name="ops">Matching OpenAPI operations.</param>
    /// <param name="findingsBySubject">Open findings grouped by subject.</param>
    /// <returns>The Permission cell object.</returns>
    static JsonObject EvaluatePermissionCell(
        ProjectModel model,
        Record record,
        List<Model.Links.ImplementsLink> impls,
        List<OpenApiOperationMetadata> ops,
        Dictionary<string, List<Finding>> findingsBySubject)
    {
        if (record.Type == RecordTypes.UseCase)
        {
            var grant = record.Raw.ValueKind == JsonValueKind.Object
                && record.Raw.TryGetProperty(RecordFields.Access, out var access)
                && access.ValueKind == JsonValueKind.Object
                && access.TryGetProperty(RecordFields.Grant, out var g);

            if (!grant)
            {
                return Cell("na", "n/a");
            }

            var hasPipeline = impls.Any(l => l.Kind == "pipeline-definition");
            var hasOpenApi = ops.Any(op => op.HasPermissionsExtension);

            if (hasPipeline || hasOpenApi)
            {
                return Cell("ok", hasPipeline && hasOpenApi ? "pipeline+openapi" : (hasPipeline ? "pipeline" : "openapi"));
            }

            return Cell("partial", "declared");
        }

        if (record.Type == RecordTypes.Screen)
        {
            var perms = record.Ids(RecordFields.Permissions);

            if (perms.Count == 0)
            {
                return Cell("na", "n/a");
            }

            var hasGate = impls.Any(l => l.Facet == "permission-gate");
            var hasPermError = findingsBySubject.TryGetValue(record.Id, out var own)
                && own.Any(f => f.Code == "frontend-permission-unknown");
            return hasPermError ? Cell("missing", "unknown") : Cell(hasGate ? "ok" : "partial", hasGate ? "gate" : $"{perms.Count} declared");
        }

        return Cell("na", "n/a");
    }

    /// <summary>Evaluates the Proof Plane cell from observed proof planes and pass/fail state.</summary>
    /// <param name="recordType">The record type.</param>
    /// <param name="planes">Ordered proof planes.</param>
    /// <param name="proofState">Overall proof state.</param>
    /// <returns>The Proof Plane cell object.</returns>
    static JsonObject EvaluateProofPlaneCell(string recordType, List<string> planes, string proofState)
    {
        var expectsProof = recordType is "use-case" or "rule" or "scenario" or "reaction" or "job";

        if (planes.Count > 0)
        {
            var highest = planes[^1];
            var state = proofState switch
            {
                "passing" => "ok",
                "failing" => "missing",
                _ => "partial",
            };
            return Cell(state, $"{highest} ({proofState})");
        }

        if (proofState == "passing")
        {
            return Cell("ok", "passing");
        }

        if (proofState == "failing")
        {
            return Cell("missing", "failing");
        }

        return expectsProof ? Cell("partial", proofState) : Cell("na", "n/a");
    }

    /// <summary>Loads OpenAPI indexes for all configured contracts.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The non-empty parsed OpenAPI indexes.</returns>
    static List<OpenApiMetadataIndex> OpenApiIndexes(ProjectModel model)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (model.Config.ContractPath is { Length: > 0 } rootContract)
        {
            paths.Add(Path.GetFullPath(rootContract));
        }

        foreach (var fe in model.Config.Frontends)
        {
            if (fe.Client?.Contract is { Length: > 0 } clientContract)
            {
                paths.Add(Path.GetFullPath(clientContract));
            }
        }

        var indexes = new List<OpenApiMetadataIndex>();

        foreach (var path in paths.OrderBy(p => p, StringComparer.Ordinal))
        {
            var index = OpenApiMetadataReader.ForContract(model, path);

            if (index.Operations.Count > 0 || index.TypedIdSchemas.Count > 0 || index.ClosedSetSchemas.Count > 0 || index.RecordSchemas.Count > 0)
            {
                indexes.Add(index);
            }
        }

        return indexes;
    }

    /// <summary>Finds OpenAPI operations matching a use case or offered by a screen.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <param name="contracts">Loaded OpenAPI indexes.</param>
    /// <returns>Matching OpenAPI operations.</returns>
    static List<OpenApiOperationMetadata> FindOpenApiOps(
        ProjectModel model,
        Record record,
        List<OpenApiMetadataIndex> contracts)
    {
        var matched = new List<OpenApiOperationMetadata>();

        if (record.Type == RecordTypes.UseCase)
        {
            foreach (var contract in contracts)
            {
                if (contract.OperationsByUseCase.TryGetValue(record.Id, out var op))
                {
                    matched.Add(op);
                }
            }
        }
        else if (record.Type == RecordTypes.Screen)
        {
            foreach (var ucId in record.Ids(RecordFields.Offers))
            {
                foreach (var contract in contracts)
                {
                    if (contract.OperationsByUseCase.TryGetValue(ucId, out var op))
                    {
                        matched.Add(op);
                    }
                }
            }
        }

        return matched;
    }

    /// <summary>Collects the record id plus any child scenario ids for proof aggregation.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The record.</param>
    /// <returns>The claim ids.</returns>
    static List<string> ClaimIdsForModel(ProjectModel model, Record record)
    {
        var ids = new List<string> { record.Id };

        if (record.Type is RecordTypes.UseCase or RecordTypes.Reaction or RecordTypes.Job)
        {
            foreach (var child in model.Records)
            {
                if (child.Type == RecordTypes.Scenario && string.Equals(child.PageId, record.Id, StringComparison.Ordinal))
                {
                    ids.Add(child.Id);
                }
            }
        }

        return ids;
    }

    /// <summary>Orders distinct proof planes according to <see cref="Identifiers.ProofPlanes"/>.</summary>
    /// <param name="rawPlanes">The raw plane strings.</param>
    /// <returns>Ordered distinct planes.</returns>
    static List<string> OrderPlanes(IEnumerable<string> rawPlanes)
    {
        var set = new HashSet<string>(rawPlanes, StringComparer.Ordinal);
        var ordered = new List<string>();

        foreach (var canonical in Identifiers.ProofPlanes)
        {
            if (set.Contains(canonical))
            {
                ordered.Add(canonical);
            }
        }

        foreach (var extra in set.Where(p => !Identifiers.ProofPlanes.Contains(p)).OrderBy(p => p, StringComparer.Ordinal))
        {
            ordered.Add(extra);
        }

        return ordered;
    }

    /// <summary>Creates a single heatmap cell JSON object.</summary>
    /// <param name="state">The cell status: <c>ok</c>, <c>partial</c>, <c>missing</c>, or <c>na</c>.</param>
    /// <param name="label">The concise display label.</param>
    /// <returns>The cell JSON object.</returns>
    static JsonObject Cell(string state, string label) => new()
    {
        ["state"] = state,
        ["label"] = label,
    };
}

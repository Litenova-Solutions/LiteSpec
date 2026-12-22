using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     Supplies the trace context section of <c>litespec_task_packet</c>: the
///     shortest cross-layer paths from a record across records, code, OpenAPI
///     contracts, screens, and tests, with optional depth, facet, and
///     proof-plane filters.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
static class ServeTraceTools
{
    /// <summary>The most characters of JSON trace context one task packet carries, leaving room for record fields inside <see cref="ServeTools.PacketCap"/>.</summary>
    internal const int PacketTraceCap = 24000;

    /// <summary>The most characters of text trace context one task packet carries before record fields.</summary>
    internal const int TextPacketTraceCap = 12000;

    /// <summary>Default maximum BFS hop depth when none is requested.</summary>
    internal const int DefaultDepth = 4;

    /// <summary>Hard upper bound on BFS hop depth to keep large graphs bounded.</summary>
    internal const int MaxDepth = 16;

    /// <summary>Computes the shortest cross-layer trace from <paramref name="recordId"/>.</summary>
    /// <param name="state">The warm serve model.</param>
    /// <param name="recordId">The starting record identifier.</param>
    /// <param name="depth">The maximum hop depth.</param>
    /// <param name="facet">Optional <c>implements</c> facet filter.</param>
    /// <param name="plane">Optional <c>proves</c> proof-plane filter.</param>
    /// <param name="format">Output format: <c>text</c> or <c>json</c>.</param>
    /// <returns>The rendered trace output and whether the request failed validation.</returns>
    internal static (string Text, bool IsError) TraceText(
        ServeModel state,
        string recordId,
        int? depth,
        string? facet,
        string? plane,
        string format)
    {
        var normalizedFormat = string.IsNullOrWhiteSpace(format) ? "text" : format.Trim().ToLowerInvariant();

        if (normalizedFormat is not ("text" or "json"))
        {
            return ($"Unknown format '{format}': {ServeTools.TaskPacketName} supports text and json.", true);
        }

        var model = state.Model;

        if (string.IsNullOrWhiteSpace(recordId) || !model.ById.TryGetValue(recordId, out var startRecord))
        {
            return ($"No record with id '{recordId}'.", true);
        }

        var resolvedDepth = depth ?? DefaultDepth;

        if (resolvedDepth <= 0)
        {
            return ("Depth must be a positive integer.", true);
        }

        resolvedDepth = Math.Min(resolvedDepth, MaxDepth);

        var normalizedFacet = string.IsNullOrWhiteSpace(facet) ? null : facet.Trim();

        if (normalizedFacet is not null && !IsFacetWord(normalizedFacet))
        {
            return ($"Invalid facet '{facet}': must match ^[a-z][a-z0-9-]*$.", true);
        }

        var normalizedPlane = string.IsNullOrWhiteSpace(plane) ? null : plane.Trim();

        if (normalizedPlane is not null && !Identifiers.IsProofPlane(normalizedPlane))
        {
            return ($"Invalid plane '{plane}': must be one of {string.Join(", ", Identifiers.ProofPlanes)}.", true);
        }

        var graph = BuildGraph(model);
        var startKey = NodeKey("record", startRecord.Id);
        var paths = ShortestPaths(graph, startKey, resolvedDepth, normalizedFacet, normalizedPlane);

        return normalizedFormat == "json"
            ? (RenderJson(startRecord.Id, resolvedDepth, normalizedFacet, normalizedPlane, paths, PacketTraceCap), false)
            : (RenderText(startRecord, resolvedDepth, normalizedFacet, normalizedPlane, paths, TextPacketTraceCap), false);
    }

    /// <summary>Builds the cross-layer adjacency graph over records, code, OpenAPI, screens, and tests.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The graph nodes and adjacency edges.</returns>
    static TraceGraph BuildGraph(ProjectModel model)
    {
        var nodes = new Dictionary<string, TraceNode>(StringComparer.Ordinal);
        var adj = new Dictionary<string, List<TraceEdge>>(StringComparer.Ordinal);

        TraceNode EnsureNode(string layer, string id, string label, string? path = null, int? line = null)
        {
            var key = NodeKey(layer, id);

            if (!nodes.TryGetValue(key, out var node))
            {
                node = new TraceNode(key, layer, id, label, path, line);
                nodes[key] = node;
                adj[key] = [];
            }

            return node;
        }

        void AddBidirectional(string fromKey, string toKey, string edgeLabel, string? facet = null, string? plane = null)
        {
            if (fromKey == toKey)
            {
                return;
            }

            adj[fromKey].Add(new TraceEdge(fromKey, toKey, edgeLabel, facet, plane));
            adj[toKey].Add(new TraceEdge(toKey, fromKey, edgeLabel, facet, plane));
        }

        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0)
            {
                continue;
            }

            var rel = record.File.Length > 0 ? PathText.Relative(model.Config.Root, record.File) : null;
            EnsureNode("record", record.Id, record.Title.Length > 0 ? record.Title : record.Id, rel, record.Line > 0 ? record.Line : null);
        }

        // Record-to-record links and parent/child entries.
        foreach (var record in model.Records)
        {
            if (record.Id.Length == 0)
            {
                continue;
            }

            var fromKey = NodeKey("record", record.Id);

            if (record.PageId is { Length: > 0 } pageId && model.ById.ContainsKey(pageId))
            {
                AddBidirectional(fromKey, NodeKey("record", pageId), "part-of");
            }

            foreach (var (field, targets) in ModelLinks.ResolvedLinks(model, record))
            {
                foreach (var target in targets)
                {
                    var baseTarget = Identifiers.BaseId(target);

                    if (model.ById.ContainsKey(baseTarget))
                    {
                        AddBidirectional(fromKey, NodeKey("record", baseTarget), $"{record.Type}.{field}");
                    }
                }
            }
        }

        // Computed publishes edge: use-case raises domain-event -> module/integration-event translates.
        var raisersByEvent = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var uc in model.RecordsOfType(RecordTypes.UseCase))
        {
            foreach (var raised in uc.Ids(RecordFields.Raises))
            {
                var baseRaised = Identifiers.BaseId(raised);

                if (!raisersByEvent.TryGetValue(baseRaised, out var list))
                {
                    list = [];
                    raisersByEvent[baseRaised] = list;
                }

                list.Add(uc.Id);
            }
        }

        foreach (var evt in model.Records.Where(r => r.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent))
        {
            foreach (var translated in evt.Ids(RecordFields.Translates))
            {
                if (raisersByEvent.TryGetValue(Identifiers.BaseId(translated), out var callers))
                {
                    foreach (var caller in callers)
                    {
                        AddBidirectional(NodeKey("record", caller), NodeKey("record", evt.Id), "publishes");
                    }
                }
            }
        }

        // Code nodes from implements and follows links.
        foreach (var link in model.Implements)
        {
            if (!model.ById.ContainsKey(link.To))
            {
                continue;
            }

            var codeId = link.Facet is { Length: > 0 } ? $"{link.Path}#{link.Facet}" : link.Path;
            var codeNode = EnsureNode("code", codeId, codeId, link.Path);
            var label = link.Facet is { Length: > 0 }
                ? $"implements#{link.Facet} ({link.Kind})"
                : $"implements ({link.Kind})";
            AddBidirectional(NodeKey("record", link.To), codeNode.Key, label, facet: link.Facet);
        }

        foreach (var follow in model.Follows)
        {
            if (!model.ById.ContainsKey(follow.To))
            {
                continue;
            }

            var codeNode = EnsureNode("code", follow.Path, follow.Path, follow.Path);
            AddBidirectional(NodeKey("record", follow.To), codeNode.Key, $"follows ({follow.Kind})");
        }

        // OpenAPI nodes via OpenApiMetadataReader across configured contracts.
        var contractPaths = CollectContractPaths(model);
        var openApiByOperationId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var contractPath in contractPaths)
        {
            var relContract = PathText.Relative(model.Config.Root, contractPath);
            var index = OpenApiMetadataReader.ForContract(model, contractPath);

            foreach (var op in index.Operations)
            {
                var opId = $"{op.Method} {op.Path}";
                var opLabel = op.OperationId.Length > 0 ? $"{opId} ({op.OperationId})" : opId;
                var opNode = EnsureNode("openapi", opId, opLabel, relContract);

                if (op.OperationId.Length > 0)
                {
                    openApiByOperationId.TryAdd(op.OperationId, opNode.Key);
                }

                if (op.UseCaseId is { Length: > 0 } ucId && model.ById.ContainsKey(ucId))
                {
                    AddBidirectional(NodeKey("record", ucId), opNode.Key, "openapi:x-litespec-use-case");
                }

                foreach (var perm in op.Permissions)
                {
                    if (model.ById.ContainsKey(perm))
                    {
                        AddBidirectional(NodeKey("record", perm), opNode.Key, "openapi:x-litespec-permissions");
                    }
                }

                foreach (var inv in op.Invalidates)
                {
                    if (model.ById.ContainsKey(inv))
                    {
                        AddBidirectional(opNode.Key, NodeKey("record", inv), "openapi:x-litespec-invalidates");
                    }
                }
            }

            foreach (var (schemaName, closedSet) in index.ClosedSetSchemas)
            {
                var baseTarget = Identifiers.BaseId(closedSet.ClosedSetAnchor);

                if (model.ById.ContainsKey(baseTarget))
                {
                    var schemaNode = EnsureNode("openapi", $"schema/{schemaName}", $"schema/{schemaName}", relContract);
                    AddBidirectional(NodeKey("record", baseTarget), schemaNode.Key, "openapi:x-litespec-closed-set");
                }
            }

            foreach (var (schemaName, recId) in index.RecordSchemas)
            {
                var baseTarget = Identifiers.BaseId(recId);

                if (model.ById.ContainsKey(baseTarget))
                {
                    var schemaNode = EnsureNode("openapi", $"schema/{schemaName}", $"schema/{schemaName}", relContract);
                    AddBidirectional(NodeKey("record", baseTarget), schemaNode.Key, "openapi:x-litespec-record");
                }
            }

            foreach (var (schemaName, typedIdName) in index.TypedIdSchemas)
            {
                foreach (var aggregate in model.RecordsOfType(RecordTypes.Aggregate))
                {
                    if (Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName)
                        && string.Equals(Naming.Pascal(aggName) + "Id", typedIdName, StringComparison.Ordinal))
                    {
                        var schemaNode = EnsureNode("openapi", $"schema/{schemaName}", $"schema/{schemaName}", relContract);
                        AddBidirectional(NodeKey("record", aggregate.Id), schemaNode.Key, "openapi:x-litespec-id");
                    }
                }
            }
        }

        // Screen nodes from model.Screens and Calls links.
        foreach (var screen in model.Screens)
        {
            var screenRouteId = $"{screen.Frontend}:{screen.Route}";
            var screenFile = ScreenFileRelative(model.Config, screen.Frontend, screen.File);
            var screenNode = EnsureNode("screen", screenRouteId, $"{screen.Frontend} {screen.Route}", screenFile, screen.Line > 0 ? screen.Line : null);

            if (screen.ScreenId is { Length: > 0 } && model.ById.ContainsKey(screen.ScreenId))
            {
                AddBidirectional(NodeKey("record", screen.ScreenId), screenNode.Key, "screen-route");
            }

            foreach (var call in screen.PairedCalls())
            {
                if (model.ById.ContainsKey(call.UseCase))
                {
                    var label = call.Operation.Length > 0 ? $"calls ({call.Operation})" : "calls";
                    AddBidirectional(screenNode.Key, NodeKey("record", call.UseCase), label);
                }

                if (call.Operation.Length > 0 && openApiByOperationId.TryGetValue(call.Operation, out var opKey))
                {
                    AddBidirectional(screenNode.Key, opKey, $"calls-operation ({call.Operation})");
                }
            }
        }

        // Test nodes from proves links and browser tests.
        var testsByScenario = model.Tests
            .GroupBy(t => t.Name, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (var link in model.Proves)
        {
            var claimId = Identifiers.BaseId(link.Claim);

            if (!model.ById.ContainsKey(claimId))
            {
                continue;
            }

            testsByScenario.TryGetValue(link.Scenario, out var testInfo);
            var relFile = testInfo is not null ? PathText.Relative(model.Config.Root, testInfo.File) : null;
            var testId = link.Plane is { Length: > 0 } ? $"{link.Scenario}#{link.Plane}" : link.Scenario;
            var testNode = EnsureNode("test", testId, link.Scenario, relFile, testInfo?.Line);
            var label = link.Plane is { Length: > 0 } ? $"proves#{link.Plane}" : "proves";
            AddBidirectional(NodeKey("record", claimId), testNode.Key, label, plane: link.Plane);
        }

        foreach (var browserTest in model.BrowserTests)
        {
            var relFile = PathText.Relative(model.Config.Root, browserTest.File);
            var testId = $"{relFile}:{browserTest.Line}";
            var testNode = EnsureNode("test", testId, browserTest.Title.Length > 0 ? browserTest.Title : testId, relFile, browserTest.Line);

            foreach (var claim in browserTest.Proves)
            {
                var claimId = Identifiers.BaseId(claim);

                if (model.ById.ContainsKey(claimId))
                {
                    AddBidirectional(NodeKey("record", claimId), testNode.Key, "proves#live", plane: "live");
                }
            }
        }

        foreach (var key in adj.Keys.ToList())
        {
            adj[key] = adj[key]
                .OrderBy(edge => edge.ToKey, StringComparer.Ordinal)
                .ThenBy(edge => edge.Label, StringComparer.Ordinal)
                .ToList();
        }

        return new TraceGraph(nodes, adj);
    }

    /// <summary>Computes shortest BFS paths up to <paramref name="maxDepth"/> respecting optional facet and plane filters.</summary>
    /// <param name="graph">The cross-layer graph.</param>
    /// <param name="startKey">The starting node key.</param>
    /// <param name="maxDepth">The maximum BFS depth.</param>
    /// <param name="facet">Optional facet filter.</param>
    /// <param name="plane">Optional proof-plane filter.</param>
    /// <returns>The shortest paths ordered by distance, layer, and target id.</returns>
    static List<TracePath> ShortestPaths(
        TraceGraph graph,
        string startKey,
        int maxDepth,
        string? facet,
        string? plane)
    {
        var visited = new HashSet<(string NodeKey, bool MatchedFacet, bool MatchedPlane)>
        {
            (startKey, false, false),
        };
        var queue = new Queue<(string NodeKey, bool MatchedFacet, bool MatchedPlane, List<TraceEdge> Path)>();
        queue.Enqueue((startKey, false, false, []));

        var candidates = new List<(TracePath Path, bool MatchedFacet, bool MatchedPlane)>();

        while (queue.Count > 0)
        {
            var (currentKey, curFacet, curPlane, currentPath) = queue.Dequeue();

            if (currentPath.Count >= maxDepth)
            {
                continue;
            }

            if (!graph.Edges.TryGetValue(currentKey, out var edges))
            {
                continue;
            }

            foreach (var edge in edges)
            {
                var nextFacet = curFacet || (facet is not null && string.Equals(edge.Facet, facet, StringComparison.Ordinal));
                var nextPlane = curPlane || (plane is not null && string.Equals(edge.Plane, plane, StringComparison.Ordinal));

                if (!visited.Add((edge.ToKey, nextFacet, nextPlane)))
                {
                    continue;
                }

                var nextPath = new List<TraceEdge>(currentPath.Count + 1);
                nextPath.AddRange(currentPath);
                nextPath.Add(edge);

                var targetNode = graph.Nodes[edge.ToKey];
                candidates.Add((new TracePath(targetNode, nextPath), nextFacet, nextPlane));

                queue.Enqueue((edge.ToKey, nextFacet, nextPlane, nextPath));
            }
        }

        IEnumerable<(TracePath Path, bool MatchedFacet, bool MatchedPlane)> filtered = candidates;

        if (facet is not null && plane is not null)
        {
            filtered = filtered.Where(item => item.MatchedFacet || item.MatchedPlane);
        }
        else if (facet is not null)
        {
            filtered = filtered.Where(item => item.MatchedFacet);
        }
        else if (plane is not null)
        {
            filtered = filtered.Where(item => item.MatchedPlane);
        }

        return filtered
            .GroupBy(item => item.Path.Target.Key, StringComparer.Ordinal)
            .Select(group => group
                .OrderByDescending(item => item.MatchedFacet && item.MatchedPlane)
                .ThenBy(item => item.Path.Distance)
                .First()
                .Path)
            .OrderBy(p => p.Distance)
            .ThenBy(p => LayerOrder(p.Target.Layer))
            .ThenBy(p => p.Target.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Renders the shortest cross-layer paths as JSON inside the stated cap.</summary>
    /// <param name="recordId">The starting record id.</param>
    /// <param name="depth">The maximum hop depth.</param>
    /// <param name="facet">Optional facet filter.</param>
    /// <param name="plane">Optional plane filter.</param>
    /// <param name="paths">The computed shortest paths.</param>
    /// <param name="cap">The most characters the rendered JSON carries.</param>
    /// <returns>The serialized JSON string.</returns>
    static string RenderJson(string recordId, int depth, string? facet, string? plane, List<TracePath> paths, int cap)
    {
        var kept = paths.ToList();
        var truncated = false;

        string Build(List<TracePath> subset)
        {
            var byLayer = new JsonObject();

            foreach (var layerName in new[] { "record", "code", "openapi", "screen", "test" })
            {
                var items = new JsonArray();

                foreach (var entry in subset.Where(p => p.Target.Layer == layerName))
                {
                    items.Add((JsonNode)new JsonObject
                    {
                        ["id"] = entry.Target.Id,
                        ["label"] = entry.Target.Label,
                        ["path"] = entry.Target.FilePath,
                        ["line"] = entry.Target.Line,
                        ["distance"] = entry.Distance,
                    });
                }

                byLayer[layerName] = items;
            }

            var pathArray = new JsonArray();

            foreach (var entry in subset)
            {
                var steps = new JsonArray();

                foreach (var step in entry.Steps)
                {
                    var stepObj = new JsonObject
                    {
                        ["from"] = StripLayerPrefix(step.FromKey),
                        ["edge"] = step.Label,
                        ["to"] = StripLayerPrefix(step.ToKey),
                    };

                    if (step.Facet is not null)
                    {
                        stepObj["facet"] = step.Facet;
                    }

                    if (step.Plane is not null)
                    {
                        stepObj["plane"] = step.Plane;
                    }

                    steps.Add((JsonNode)stepObj);
                }

                pathArray.Add((JsonNode)new JsonObject
                {
                    ["target"] = entry.Target.Id,
                    ["layer"] = entry.Target.Layer,
                    ["distance"] = entry.Distance,
                    ["steps"] = steps,
                });
            }

            return CliJson.Serialize(new JsonObject
            {
                ["recordId"] = recordId,
                ["depth"] = depth,
                ["facet"] = facet,
                ["plane"] = plane,
                ["truncated"] = truncated,
                ["pathCount"] = subset.Count,
                ["layers"] = byLayer,
                ["paths"] = pathArray,
            });
        }

        var json = Build(kept);

        if (json.Length > cap && kept.Count > 0)
        {
            truncated = true;
            var protectedSet = new HashSet<TracePath>();

            // Keep the shallowest path for each layer so deeper record/code fans never starve test/screen/openapi.
            foreach (var group in kept.GroupBy(p => p.Target.Layer, StringComparer.Ordinal))
            {
                protectedSet.Add(group.First());
            }

            while (json.Length > cap && kept.Count > 0)
            {
                var unprotectedIndices = new List<int>();

                for (var i = 0; i < kept.Count; i++)
                {
                    if (!protectedSet.Contains(kept[i]))
                    {
                        unprotectedIndices.Add(i);
                    }
                }

                if (unprotectedIndices.Count > 0)
                {
                    var removeCount = Math.Max(1, unprotectedIndices.Count / 4);

                    for (var i = unprotectedIndices.Count - 1; i >= unprotectedIndices.Count - removeCount; i--)
                    {
                        kept.RemoveAt(unprotectedIndices[i]);
                    }
                }
                else
                {
                    var remove = Math.Max(1, kept.Count / 4);
                    kept.RemoveRange(kept.Count - remove, remove);
                }

                json = Build(kept);
            }
        }

        return json;
    }

    /// <summary>Renders the shortest cross-layer paths as human-readable text capped at the stated cap.</summary>
    /// <param name="startRecord">The starting record.</param>
    /// <param name="depth">The maximum hop depth.</param>
    /// <param name="facet">Optional facet filter.</param>
    /// <param name="plane">Optional plane filter.</param>
    /// <param name="paths">The computed shortest paths.</param>
    /// <param name="cap">The most characters the rendered text carries.</param>
    /// <returns>The rendered text.</returns>
    static string RenderText(Record startRecord, int depth, string? facet, string? plane, List<TracePath> paths, int cap)
    {
        var header = new[]
        {
            $"Trace for {startRecord.Id} ({startRecord.Type}): {startRecord.Title}",
            $"depth: {depth}, facet: {facet ?? "any"}, plane: {plane ?? "any"}, paths: {paths.Count}",
        };

        var layerSpecs = new[]
        {
            (Layer: "record", Heading: "Records"),
            (Layer: "code", Heading: "Code"),
            (Layer: "openapi", Heading: "OpenAPI"),
            (Layer: "screen", Heading: "Screens"),
            (Layer: "test", Heading: "Tests"),
        };

        var sections = new List<(string Heading, List<string> Lines, int TotalChars)>(layerSpecs.Length);

        foreach (var (layer, heading) in layerSpecs)
        {
            var group = paths.Where(p => p.Target.Layer == layer).ToList();
            var sectionLines = new List<string>(group.Count + 1)
            {
                $"{heading} ({group.Count}):",
            };

            foreach (var entry in group)
            {
                var chain = new StringBuilder(startRecord.Id);

                foreach (var step in entry.Steps)
                {
                    chain.Append(" --[").Append(step.Label).Append("]--> ").Append(StripLayerPrefix(step.ToKey));
                }

                var location = entry.Target.FilePath is { Length: > 0 }
                    ? (entry.Target.Line is { } line ? $" ({entry.Target.FilePath}:{line})" : $" ({entry.Target.FilePath})")
                    : "";
                sectionLines.Add($"- d={entry.Distance}: {chain}{location}");
            }

            var chars = sectionLines.Sum(l => l.Length + 1);
            sections.Add((heading, sectionLines, chars));
        }

        var headerChars = header.Sum(l => l.Length + 1);
        var remainingBudget = Math.Max(1024, cap - headerChars);
        var keptByIndex = new List<string>[sections.Count];
        var orderBySize = Enumerable.Range(0, sections.Count)
            .OrderBy(i => sections[i].TotalChars)
            .ToList();

        for (var pos = 0; pos < orderBySize.Count; pos++)
        {
            var idx = orderBySize[pos];
            var sectionLines = sections[idx].Lines;
            var share = remainingBudget / (orderBySize.Count - pos);

            if (sections[idx].TotalChars <= share)
            {
                keptByIndex[idx] = sectionLines;
                remainingBudget -= sections[idx].TotalChars;
                continue;
            }

            var trimmed = new List<string> { sectionLines[0] };
            var used = sectionLines[0].Length + 1;
            const int omitReserve = 48;

            for (var lineIndex = 1; lineIndex < sectionLines.Count; lineIndex++)
            {
                var line = sectionLines[lineIndex];

                if (used + line.Length + 1 + omitReserve > share)
                {
                    var omitted = sectionLines.Count - lineIndex;
                    var marker = $"... (+{omitted} more {sections[idx].Heading.ToLowerInvariant()} paths omitted)";
                    trimmed.Add(marker);
                    used += marker.Length + 1;
                    break;
                }

                trimmed.Add(line);
                used += line.Length + 1;
            }

            keptByIndex[idx] = trimmed;
            remainingBudget = Math.Max(0, remainingBudget - used);
        }

        var allLines = new List<string>(header);

        for (var i = 0; i < sections.Count; i++)
        {
            allLines.AddRange(keptByIndex[i]);
        }

        return ServeTools.CapItems(allLines, cap);
    }

    /// <summary>Collects distinct OpenAPI contract file paths configured on the consumer or its frontends.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>Existing distinct absolute contract paths.</returns>
    static List<string> CollectContractPaths(ProjectModel model)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (model.Config.ContractPath is { Length: > 0 } rootContract)
        {
            paths.Add(Path.GetFullPath(rootContract));
        }

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Client?.Contract is { Length: > 0 } clientContract)
            {
                paths.Add(Path.GetFullPath(clientContract));
            }
        }

        return [.. paths.OrderBy(p => p, StringComparer.Ordinal)];
    }

    /// <summary>Resolves a screen route file relative to the consumer root.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="frontend">The frontend name.</param>
    /// <param name="file">The frontend-relative route path.</param>
    /// <returns>The root-relative path with forward slashes, or the input file when unresolved.</returns>
    static string ScreenFileRelative(Model.Configuration.ConsumerConfig config, string frontend, string file)
    {
        var root = config.Frontends.FirstOrDefault(f => string.Equals(f.Name, frontend, StringComparison.Ordinal))?.Path;

        if (root is null || file.Length == 0)
        {
            return file;
        }

        var full = Path.GetFullPath(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar)));
        return PathText.Relative(config.Root, full).Replace('\\', '/');
    }

    /// <summary>Builds a unique graph node key from layer and id.</summary>
    /// <param name="layer">The layer name.</param>
    /// <param name="id">The identifier within the layer.</param>
    /// <returns>The composite node key.</returns>
    static string NodeKey(string layer, string id) => $"{layer}\0{id}";

    /// <summary>Removes the internal layer prefix from a node key for display.</summary>
    /// <param name="key">The composite node key.</param>
    /// <returns>The display identifier.</returns>
    static string StripLayerPrefix(string key)
    {
        var sep = key.IndexOf('\0');
        return sep >= 0 ? key[(sep + 1)..] : key;
    }

    /// <summary>Sort order for cross-layer grouping.</summary>
    /// <param name="layer">The layer name.</param>
    /// <returns>An ordinal rank.</returns>
    static int LayerOrder(string layer) => layer switch
    {
        "record" => 0,
        "code" => 1,
        "openapi" => 2,
        "screen" => 3,
        "test" => 4,
        _ => 5,
    };

    /// <summary>Whether the string satisfies the closed facet grammar <c>^[a-z][a-z0-9-]*$</c>.</summary>
    /// <param name="text">The candidate facet word.</param>
    /// <returns>True when valid.</returns>
    static bool IsFacetWord(string text)
    {
        if (text.Length == 0 || text[0] < 'a' || text[0] > 'z')
        {
            return false;
        }

        foreach (var ch in text)
        {
            if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One node in the cross-layer trace graph.</summary>
    /// <param name="Key">The internal node key.</param>
    /// <param name="Layer">The layer: record, code, openapi, screen, or test.</param>
    /// <param name="Id">The identifier inside the layer.</param>
    /// <param name="Label">The display label.</param>
    /// <param name="FilePath">Optional root-relative file path.</param>
    /// <param name="Line">Optional 1-based line number.</param>
    sealed record TraceNode(string Key, string Layer, string Id, string Label, string? FilePath, int? Line);

    /// <summary>One directed edge in the cross-layer trace graph.</summary>
    /// <param name="FromKey">The source node key.</param>
    /// <param name="ToKey">The target node key.</param>
    /// <param name="Label">The edge label.</param>
    /// <param name="Facet">Optional implements facet.</param>
    /// <param name="Plane">Optional proves proof plane.</param>
    sealed record TraceEdge(string FromKey, string ToKey, string Label, string? Facet, string? Plane);

    /// <summary>One shortest path discovered by BFS.</summary>
    /// <param name="Target">The destination node.</param>
    /// <param name="Steps">The sequence of traversed edges.</param>
    sealed record TracePath(TraceNode Target, IReadOnlyList<TraceEdge> Steps)
    {
        /// <summary>Gets the hop count from the start record.</summary>
        public int Distance => Steps.Count;
    }

    /// <summary>The constructed cross-layer graph.</summary>
    /// <param name="Nodes">All nodes indexed by key.</param>
    /// <param name="Edges">Adjacency lists indexed by source node key.</param>
    sealed record TraceGraph(
        Dictionary<string, TraceNode> Nodes,
        Dictionary<string, List<TraceEdge>> Edges);
}

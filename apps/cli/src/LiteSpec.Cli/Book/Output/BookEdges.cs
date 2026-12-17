using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Details;
using LiteSpec.Model;

namespace LiteSpec.Cli.Book.Output;

/// <summary>
///     The edges of every record: schema-driven outgoing edges from declared link
///     fields and computed calls, incoming edges inverting them with implements,
///     proves and follows metadata, plus facet and proof-plane badge enrichment.
/// </summary>
/// <follows>litespec/core/model#point-every-book-entry-to-its-source</follows>
static class BookEdges
{
    /// <summary>The child entry arrays a parent holds: they sit below it in the outline and carry their own links.</summary>
    static readonly HashSet<string> ChildKeys = new(StringComparer.Ordinal)
    {
        "results", "scenarios", "refusals", "permissions", "entryPoints",
    };

    /// <summary>
    ///     Schema-declared leaf field names whose scalar or array values carry record identifiers.
    ///     Prose fields are excluded so record-id shapes inside prose never create edges.
    /// </summary>
    static readonly HashSet<string> LeafLinkKeys = BuildLeafLinkKeys();

    /// <summary>
    ///     Schema-declared container field names whose nested objects or arrays hold link fields.
    /// </summary>
    static readonly HashSet<string> ContainerLinkKeys = new(StringComparer.Ordinal)
    {
        "effects", "onFailure", "deadLetter", "inputs", "fields", "items",
        "outputs", "parameters", "operations", "processes", "steps", "branches",
        "holds", "transitions", "servedContent", "companion", "access",
        "dataClasses", "erasure", "parts", "idempotency", "consistency",
        "audit", "failureCases", "edgeCases",
    };

    /// <summary>The outgoing edges of every record from schema-declared link fields and computed calls, plus facet and proof-plane badge enrichment.</summary>
    /// <param name="index">The model index.</param>
    /// <param name="details">The details built so far, per record id.</param>
    /// <param name="calls">The called ids per screen key.</param>
    /// <param name="routes">The screens entry per screen id.</param>
    /// <returns>The outgoing edges per record id.</returns>
    public static Dictionary<string, List<BookEdge>> OutEdges(
        BookIndex index,
        Dictionary<string, JsonObject> details,
        Dictionary<string, List<string>> calls,
        Dictionary<string, JsonObject> routes)
    {
        var outs = new Dictionary<string, List<BookEdge>>(StringComparer.Ordinal);
        foreach (var pair in details)
        {
            var id = pair.Key;
            var rawRecord = index.ById.GetValueOrDefault(id);
            var type = BookRender.StrProp(rawRecord, "type")
                ?? BookRender.StrProp(pair.Value, "type")
                ?? "";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<BookEdge>();
            outs[id] = list;
            void Add(string to, string key)
            {
                if (to == id || !seen.Add(to + "\0" + key))
                {
                    return;
                }

                list.Add(new BookEdge(to, key));
            }

            if (!string.IsNullOrEmpty(type) && pair.Value["fields"] is JsonObject fields)
            {
                // A record's child entries sit below it in the outline and
                // carry their own links, so the record does not link to them.
                foreach (var field in fields.Where(field => !ChildKeys.Contains(field.Key)))
                {
                    if (LeafLinkKeys.Contains(field.Key) || ContainerLinkKeys.Contains(field.Key))
                    {
                        ScanSchemaField(field.Value, type + "." + field.Key, field.Key, id, index, Add);
                    }
                }
            }

            // Include any schema-resolved links carried on rawRecord["links"] that were not already emitted from fields.
            if (!string.IsNullOrEmpty(type) && rawRecord?["links"] is JsonObject linkMap)
            {
                foreach (var linkField in linkMap.Where(entry => !ChildKeys.Contains(entry.Key)))
                {
                    if (linkField.Value is JsonArray targets)
                    {
                        foreach (var target in targets)
                        {
                            if (target is JsonValue scalar && scalar.TryGetValue<string>(out var rawTarget) && !string.IsNullOrEmpty(rawTarget))
                            {
                                var resolved = ResolveTargetId(rawTarget);
                                if (resolved != id && index.ById.ContainsKey(resolved))
                                {
                                    Add(resolved, type + "." + linkField.Key);
                                }
                            }
                        }
                    }
                }
            }

            if (type == "screen" && routes.TryGetValue(id, out var route))
            {
                var key = (BookRender.StrProp(route, "frontend") ?? "") + " " + (BookRender.StrProp(route, "route") ?? "");
                if (calls.TryGetValue(key, out var called))
                {
                    foreach (var target in called)
                    {
                        if (index.ById.ContainsKey(target))
                        {
                            Add(target, "calls");
                        }
                    }
                }
            }
        }

        AddPublishEdges(index, outs);
        EnrichBadges(index, details);
        return outs;
    }

    /// <summary>Walks one schema-declared link field or container node, emitting edges only for declared link leaf keys.</summary>
    /// <param name="node">The JSON node, or null.</param>
    /// <param name="path">The dotted field path so far.</param>
    /// <param name="keyName">The current schema key name.</param>
    /// <param name="from">The source record id.</param>
    /// <param name="index">The model index.</param>
    /// <param name="add">Adds one resolved outgoing edge.</param>
    static void ScanSchemaField(
        JsonNode? node,
        string path,
        string keyName,
        string from,
        BookIndex index,
        Action<string, string> add)
    {
        if (node is JsonValue scalar && scalar.TryGetValue<string>(out var text) && !string.IsNullOrEmpty(text))
        {
            if (!LeafLinkKeys.Contains(keyName))
            {
                return;
            }

            var target = ResolveTargetId(text);
            if (target != from && index.ById.ContainsKey(target))
            {
                add(target, path);
            }
        }
        else if (node is JsonArray items)
        {
            foreach (var item in items)
            {
                ScanSchemaField(item, path, keyName, from, index, add);
            }
        }
        else if (node is JsonObject obj)
        {
            foreach (var pair in obj)
            {
                if (LeafLinkKeys.Contains(pair.Key) || ContainerLinkKeys.Contains(pair.Key))
                {
                    ScanSchemaField(pair.Value, path + "." + pair.Key, pair.Key, from, index, add);
                }
            }
        }
    }

    /// <summary>Enriches record details with <c>facetBadges</c> and <c>proofPlanes</c> from implements and proves links.</summary>
    /// <param name="index">The model index.</param>
    /// <param name="details">The record details keyed by id.</param>
    static void EnrichBadges(BookIndex index, Dictionary<string, JsonObject> details)
    {
        foreach (var (id, detail) in details)
        {
            var facets = new SortedSet<string>(StringComparer.Ordinal);

            if (index.ImplementsByTarget.TryGetValue(id, out var implLinks))
            {
                foreach (var link in implLinks)
                {
                    if (BookRender.StrProp(link, "facet") is { Length: > 0 } facet)
                    {
                        facets.Add(facet);
                    }
                }
            }

            if (detail["impl"] is JsonArray implArr)
            {
                foreach (var item in implArr.OfType<JsonObject>())
                {
                    if (BookRender.StrProp(item, "facet") is { Length: > 0 } facet)
                    {
                        facets.Add(facet);
                    }
                }
            }

            detail["facetBadges"] = new JsonArray([.. facets.Select(f => (JsonNode?)f)]);

            var claimIds = new HashSet<string>(StringComparer.Ordinal) { id };
            var type = BookRender.StrProp(detail, "type") ?? "";

            if (type is "use-case" or "reaction" or "job")
            {
                foreach (var scenario in BookModelQueries.UseCaseChildren(index, id).Scenarios)
                {
                    if (BookRender.StrProp(scenario, "id") is { Length: > 0 } scenarioId)
                    {
                        claimIds.Add(scenarioId);
                    }
                }
            }

            var planes = new HashSet<string>(StringComparer.Ordinal);
            var planeByScenario = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var claimId in claimIds)
            {
                if (!index.ProvesByClaim.TryGetValue(claimId, out var provesLinks))
                {
                    continue;
                }

                foreach (var link in provesLinks)
                {
                    if (BookRender.StrProp(link, "plane") is { Length: > 0 } plane)
                    {
                        planes.Add(plane);

                        if (BookRender.StrProp(link, "scenario") is { Length: > 0 } scenario)
                        {
                            planeByScenario[BookDetailValues.HumanTestName(scenario)] = plane;
                            planeByScenario[scenario] = plane;
                        }
                    }
                }
            }

            var orderedPlanes = OrderProofPlanes(planes);
            detail["proofPlanes"] = new JsonArray([.. orderedPlanes.Select(p => (JsonNode?)p)]);

            if (detail["proof"] is JsonObject proofObj)
            {
                proofObj["planes"] = new JsonArray([.. orderedPlanes.Select(p => (JsonNode?)p)]);
                proofObj["plane"] = orderedPlanes.Count > 0 ? orderedPlanes[^1] : null;
            }

            if (detail["tests"] is JsonArray testsArr)
            {
                foreach (var testEntry in testsArr.OfType<JsonObject>())
                {
                    var name = BookRender.StrProp(testEntry, "name") ?? "";

                    if (planeByScenario.TryGetValue(name, out var plane))
                    {
                        testEntry["plane"] = plane;
                    }
                }
            }
        }
    }

    /// <summary>Orders proof planes from narrowest to widest according to <see cref="Identifiers.ProofPlanes"/>.</summary>
    /// <param name="planes">The unordered proof planes.</param>
    /// <returns>The ordered proof planes.</returns>
    static List<string> OrderProofPlanes(HashSet<string> planes)
    {
        var ordered = new List<string>();

        foreach (var canonical in Identifiers.ProofPlanes)
        {
            if (planes.Contains(canonical))
            {
                ordered.Add(canonical);
            }
        }

        foreach (var extra in planes.Where(p => !Identifiers.ProofPlanes.Contains(p)).OrderBy(p => p, StringComparer.Ordinal))
        {
            ordered.Add(extra);
        }

        return ordered;
    }

    /// <summary>
    ///     Adds the publish edge from each use case to every module event and outbound
    ///     integration event that translates a domain event the use case raises. The edge
    ///     is computed from <c>raises</c> and <c>translates</c>; no record writes it.
    /// </summary>
    /// <param name="index">The model index.</param>
    /// <param name="outs">The outgoing edges per record id, extended in place.</param>
    /// <follows>litespec/core/edges#publish-every-outbound-integration-event-from-the-event-it-translates</follows>
    static void AddPublishEdges(BookIndex index, Dictionary<string, List<BookEdge>> outs)
    {
        var publishers = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var pair in index.ById)
        {
            if (BookRender.StrProp(pair.Value, "type") != "use-case" || BookRender.Fields(pair.Value)?["raises"] is not JsonArray raised)
            {
                continue;
            }

            foreach (var raisedEvent in RecordIds(raised))
            {
                if (!publishers.TryGetValue(raisedEvent, out var useCases))
                {
                    useCases = [];
                    publishers[raisedEvent] = useCases;
                }

                useCases.Add(pair.Key);
            }
        }

        foreach (var pair in index.ById)
        {
            if (BookRender.StrProp(pair.Value, "type") is not ("module-event" or "integration-event") || BookRender.Fields(pair.Value)?["translates"] is not JsonArray translated)
            {
                continue;
            }

            foreach (var domainEvent in RecordIds(translated))
            {
                foreach (var useCase in publishers.GetValueOrDefault(domainEvent) ?? [])
                {
                    if (outs.TryGetValue(useCase, out var list) && !list.Exists(edge => edge.Id == pair.Key && edge.Key == "publishes"))
                    {
                        list.Add(new BookEdge(pair.Key, "publishes"));
                    }
                }
            }
        }
    }

    /// <summary>The record ids a string array holds, with any step fragment stripped.</summary>
    /// <param name="items">The array of id strings.</param>
    /// <returns>The base record ids, skipping entries that are not strings.</returns>
    static IEnumerable<string> RecordIds(JsonArray items)
    {
        foreach (var item in items)
        {
            if (item is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrEmpty(text))
            {
                yield return BookDetailValues.BaseId(text);
            }
        }
    }

    /// <summary>The incoming edges of every record, inverting outgoing and adding computed ones.</summary>
    /// <param name="model">The parsed model.</param>
    /// <param name="index">The model index.</param>
    /// <param name="outs">The outgoing edges per record id.</param>
    /// <returns>The incoming edges per record id.</returns>
    public static Dictionary<string, List<BookEdge>> InEdges(JsonObject model, BookIndex index, Dictionary<string, List<BookEdge>> outs)
    {
        var ins = new Dictionary<string, List<BookEdge>>(StringComparer.Ordinal);
        foreach (var id in index.ById.Keys)
        {
            ins[id] = [];
        }

        foreach (var pair in outs)
        {
            foreach (var edge in pair.Value)
            {
                if (!ins.TryGetValue(edge.Id, out var list))
                {
                    list = [];
                    ins[edge.Id] = list;
                }

                list.Add(new BookEdge(pair.Key, edge.Key));
            }
        }

        foreach (var key in ins.Keys.ToList())
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var unique = new List<BookEdge>();
            foreach (var edge in ins[key])
            {
                if (seen.Add(edge.Id + "\0" + edge.Key))
                {
                    unique.Add(edge);
                }
            }

            ins[key] = unique;
        }

        var links = model["links"] as JsonObject ?? new JsonObject();
        foreach (var link in links["implements"] as JsonArray ?? [])
        {
            if (link is not JsonObject entry)
            {
                continue;
            }

            var to = BookRender.StrProp(entry, "to");
            var path = BookRender.StrProp(entry, "path");
            var facet = BookRender.StrProp(entry, "facet");
            if (!string.IsNullOrEmpty(to) && !string.IsNullOrEmpty(path) && ins.TryGetValue(to, out var list))
            {
                list.Add(new BookEdge("code/" + path, "implements", Facet: facet));
            }
        }

        foreach (var link in links["proves"] as JsonArray ?? [])
        {
            if (link is not JsonObject entry)
            {
                continue;
            }

            var claim = BookRender.StrProp(entry, "claim");
            var scenario = BookRender.StrProp(entry, "scenario");
            var plane = BookRender.StrProp(entry, "plane");
            if (!string.IsNullOrEmpty(claim) && !string.IsNullOrEmpty(scenario) && ins.TryGetValue(BookDetailValues.BaseId(claim), out var list))
            {
                list.Add(new BookEdge("test/" + scenario, "proves", Plane: plane));
            }
        }

        foreach (var link in links["follows"] as JsonArray ?? [])
        {
            if (link is not JsonObject entry)
            {
                continue;
            }

            var to = BookRender.StrProp(entry, "to");
            var path = BookRender.StrProp(entry, "path");
            if (!string.IsNullOrEmpty(to) && !string.IsNullOrEmpty(path) && ins.TryGetValue(to, out var list))
            {
                list.Add(new BookEdge("code/" + path, "follows"));
            }
        }

        return ins;
    }

    /// <summary>One edge list as id, key, and optional facet or plane objects.</summary>
    /// <param name="edges">The edges.</param>
    /// <returns>The edge list.</returns>
    public static JsonArray EdgeList(List<BookEdge> edges)
    {
        var list = new JsonArray();
        foreach (var edge in edges)
        {
            var obj = new JsonObject
            {
                ["id"] = edge.Id,
                ["key"] = edge.Key,
            };

            if (edge.Facet is { Length: > 0 })
            {
                obj["facet"] = edge.Facet;
            }

            if (edge.Plane is { Length: > 0 })
            {
                obj["plane"] = edge.Plane;
            }

            list.Add((JsonNode)obj);
        }

        return list;
    }

    /// <summary>Unwraps <c>self(...)</c> and strips any <c>#fragment</c> from a schema link target.</summary>
    /// <param name="raw">The raw link string.</param>
    /// <returns>The resolved base record identifier.</returns>
    static string ResolveTargetId(string raw)
    {
        var trimmed = raw.Trim();

        if (trimmed.StartsWith("self(", StringComparison.Ordinal) && trimmed.EndsWith(')') && trimmed.Length > 6)
        {
            trimmed = trimmed[5..^1].Trim();
        }

        return BookDetailValues.BaseId(trimmed);
    }

    /// <summary>Builds the closed set of schema link leaf field names from <see cref="RecordTypes"/> and nested schema link fields.</summary>
    /// <returns>The schema link leaf keys.</returns>
    static HashSet<string> BuildLeafLinkKeys()
    {
        var keys = new HashSet<string>(RecordTypes.LinkTargets.Keys, StringComparer.Ordinal);
        keys.UnionWith(RecordTypes.NestedLinkFields);

        foreach (var nested in new[]
        {
            "refusal", "provision", "exercises", "surfacesIn", "of", "identifies",
            "onRefusal", "compensatedBy", "carries", "grant", "useCase", "events",
            "role", "authority", "operation", "event", "boundBy", "widenedBy",
            "verifiedBy", "deliveredThrough", "arrivesThrough", "through",
            "aggregate", "commands", "rule", "invalidates",
        })
        {
            keys.Add(nested);
        }

        return keys;
    }
}

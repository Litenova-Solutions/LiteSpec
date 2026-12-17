using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using LiteSpec.Model;

namespace LiteSpec.Analyzers.Generation;

/// <summary>
/// Reads refusal catalog entries, use-case operation facts, and domain-event translations from
/// raw record YAML files so compile-time host operation maps stay complete without runtime
/// assembly scanning.
/// </summary>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
internal static class HostRecordReader
{
    /// <summary>Matches every <c>permission/...</c> identifier inside an access grant expression.</summary>
    private static readonly Regex PermissionPattern = new(
        @"permission/[a-z][a-z0-9-]*(?:\.[a-z][a-z0-9-]*)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Collects refusal catalog entries, raw use-case definitions, and domain-event translation links from one YAML record file.</summary>
    /// <param name="text">The YAML file text.</param>
    /// <param name="refusalCatalog">The accumulated refusal catalog keyed by refusal record ID.</param>
    /// <param name="useCases">The accumulated raw use-case records keyed by use-case ID.</param>
    /// <param name="translations">The accumulated translation map from domain-event ID to contract-event IDs.</param>
    public static void Collect(
        string text,
        Dictionary<string, OperationRefusalFacts> refusalCatalog,
        Dictionary<string, RawUseCase> useCases,
        Dictionary<string, HashSet<string>> translations)
    {
        JsonText root;

        try
        {
            root = YamlText.Parse(text);
        }
        catch (JsonTextException)
        {
            return;
        }

        if (root.Kind != JsonKind.Object)
        {
            return;
        }

        CollectNode(root, refusalCatalog, useCases, translations);

        if (root.TryGetProperty("records", out var entries) && entries.Kind == JsonKind.Array)
        {
            foreach (var entry in entries.Items)
            {
                if (entry.Kind == JsonKind.Object)
                {
                    CollectNode(entry, refusalCatalog, useCases, translations);
                }
            }
        }
    }

    /// <summary>Builds sorted compile-time operation facts from collected raw use-case records and refusal catalog entries.</summary>
    /// <param name="useCases">The raw use cases collected across the project.</param>
    /// <param name="refusalCatalog">The refusal catalog entries collected from refusal-set files.</param>
    /// <returns>The sorted operation facts.</returns>
    public static ImmutableArray<UseCaseOperationFacts> BuildOperations(
        Dictionary<string, RawUseCase> useCases,
        Dictionary<string, OperationRefusalFacts> refusalCatalog)
    {
        var queriesByRead = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var raw in useCases.Values)
        {
            if (!string.Equals(raw.Kind, "query", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var readTarget in raw.Reads)
            {
                if (!queriesByRead.TryGetValue(readTarget, out var queries))
                {
                    queries = new HashSet<string>(StringComparer.Ordinal);
                    queriesByRead[readTarget] = queries;
                }

                queries.Add(raw.UseCaseId);
            }
        }

        var byOperation = new Dictionary<string, UseCaseOperationFacts>(StringComparer.Ordinal);

        foreach (var raw in useCases.Values.OrderBy(static item => item.UseCaseId, StringComparer.Ordinal))
        {
            var operation = Sources.RegistryWriter.OperationName(raw.UseCaseId);

            if (operation is null || byOperation.ContainsKey(operation))
            {
                continue;
            }

            var permissions = new SortedSet<string>(StringComparer.Ordinal);

            if (raw.Grant.Length > 0)
            {
                foreach (Match match in PermissionPattern.Matches(raw.Grant))
                {
                    permissions.Add(match.Value);
                }
            }

            var refusalsByCode = new Dictionary<string, OperationRefusalFacts>(StringComparer.Ordinal);

            foreach (var refusalRef in raw.Refusals)
            {
                if (refusalCatalog.TryGetValue(refusalRef, out var catalogEntry))
                {
                    if (!refusalsByCode.ContainsKey(catalogEntry.Code))
                    {
                        refusalsByCode.Add(catalogEntry.Code, catalogEntry);
                    }
                }
                else
                {
                    var code = RefusalCode.CodeOf(refusalRef);

                    if (code is { Length: > 0 } && !refusalsByCode.ContainsKey(code))
                    {
                        refusalsByCode.Add(code, new OperationRefusalFacts(code, 422, "business"));
                    }
                }
            }

            var refusals = refusalsByCode.Values
                .OrderBy(static item => item.Code, StringComparer.Ordinal)
                .ToImmutableArray();

            var invalidates = new SortedSet<string>(StringComparer.Ordinal);

            if (string.Equals(raw.Kind, "command", StringComparison.Ordinal))
            {
                foreach (var writeTarget in raw.Writes)
                {
                    if (queriesByRead.TryGetValue(writeTarget, out var queries))
                    {
                        foreach (var queryId in queries)
                        {
                            invalidates.Add(queryId);
                        }
                    }
                }
            }

            byOperation.Add(
                operation,
                new UseCaseOperationFacts(
                    operation,
                    raw.UseCaseId,
                    raw.Kind,
                    ImmutableArray.CreateRange(permissions),
                    refusals,
                    ImmutableArray.CreateRange(invalidates)));
        }

        var ordered = byOperation.Values.ToList();
        ordered.Sort(static (left, right) => string.Compare(left.Operation, right.Operation, StringComparison.Ordinal));
        return ImmutableArray.CreateRange(ordered);
    }

    /// <summary>Builds sorted domain-event translation facts from collected translation links.</summary>
    /// <param name="translations">The accumulated domain-event to contract-event map.</param>
    /// <returns>The sorted translation facts.</returns>
    public static ImmutableArray<DomainEventTranslationFacts> BuildTranslations(
        Dictionary<string, HashSet<string>> translations)
    {
        var items = new List<DomainEventTranslationFacts>(translations.Count);

        foreach (var pair in translations)
        {
            var contracts = pair.Value.ToList();
            contracts.Sort(StringComparer.Ordinal);
            items.Add(new DomainEventTranslationFacts(pair.Key, ImmutableArray.CreateRange(contracts)));
        }

        items.Sort(static (left, right) => string.Compare(left.DomainEventId, right.DomainEventId, StringComparison.Ordinal));
        return ImmutableArray.CreateRange(items);
    }

    /// <summary>Inspects one YAML object node and extracts refusal-set, use-case, or contract-event facts.</summary>
    /// <param name="node">The parsed YAML object node.</param>
    /// <param name="refusalCatalog">The accumulated refusal catalog.</param>
    /// <param name="useCases">The accumulated raw use cases.</param>
    /// <param name="translations">The accumulated domain-event translations.</param>
    private static void CollectNode(
        JsonText node,
        Dictionary<string, OperationRefusalFacts> refusalCatalog,
        Dictionary<string, RawUseCase> useCases,
        Dictionary<string, HashSet<string>> translations)
    {
        if (!node.TryGetProperty("type", out var typeProp) || typeProp.GetString() is not { Length: > 0 } recordType)
        {
            return;
        }

        if (string.Equals(recordType, "refusal-set", StringComparison.Ordinal))
        {
            CollectRefusalSet(node, refusalCatalog);
            return;
        }

        if (string.Equals(recordType, "use-case", StringComparison.Ordinal))
        {
            CollectUseCase(node, useCases);
            return;
        }

        if (string.Equals(recordType, "module-event", StringComparison.Ordinal)
            || string.Equals(recordType, "integration-event", StringComparison.Ordinal))
        {
            CollectTranslation(node, translations);
        }
    }

    /// <summary>Collects refusal entries from a <c>refusal-set</c> file.</summary>
    /// <param name="node">The parsed refusal-set node.</param>
    /// <param name="refusalCatalog">The accumulated refusal catalog.</param>
    private static void CollectRefusalSet(JsonText node, Dictionary<string, OperationRefusalFacts> refusalCatalog)
    {
        if (!node.TryGetProperty("refusals", out var refusalsProp) || refusalsProp.Kind != JsonKind.Array)
        {
            return;
        }

        foreach (var entry in refusalsProp.Items)
        {
            if (entry.Kind != JsonKind.Object
                || !entry.TryGetProperty("id", out var idProp)
                || idProp.GetString() is not { Length: > 0 } refusalId
                || refusalCatalog.ContainsKey(refusalId))
            {
                continue;
            }

            var code = RefusalCode.CodeOf(refusalId);

            if (code is not { Length: > 0 })
            {
                continue;
            }

            var status = ReadStatus(entry);
            var category = entry.TryGetProperty("category", out var categoryProp)
                && categoryProp.GetString() is { Length: > 0 } cat
                    ? cat
                    : "business";
            refusalCatalog.Add(refusalId, new OperationRefusalFacts(code, status, category));
        }
    }

    /// <summary>Collects raw operation metadata from a <c>use-case</c> node.</summary>
    /// <param name="node">The parsed use-case node.</param>
    /// <param name="useCases">The accumulated raw use cases.</param>
    private static void CollectUseCase(JsonText node, Dictionary<string, RawUseCase> useCases)
    {
        if (!node.TryGetProperty("id", out var idProp)
            || idProp.GetString() is not { Length: > 0 } useCaseId
            || useCases.ContainsKey(useCaseId))
        {
            return;
        }

        var kind = node.TryGetProperty("kind", out var kindProp)
            && kindProp.GetString() is { Length: > 0 } kindValue
                ? kindValue
                : string.Empty;

        var grant = string.Empty;

        if (node.TryGetProperty("access", out var accessProp)
            && accessProp.Kind == JsonKind.Object
            && accessProp.TryGetProperty("grant", out var grantProp)
            && grantProp.GetString() is { Length: > 0 } grantValue)
        {
            grant = grantValue;
        }

        var refusals = new List<string>();

        if (node.TryGetProperty("results", out var resultsProp) && resultsProp.Kind == JsonKind.Array)
        {
            foreach (var result in resultsProp.Items)
            {
                if (result.Kind != JsonKind.Object)
                {
                    continue;
                }

                if (result.TryGetProperty("outcome", out var outcomeProp)
                    && string.Equals(outcomeProp.GetString(), "refusal", StringComparison.Ordinal))
                {
                    if (result.TryGetProperty("refusal", out var refusalProp)
                        && refusalProp.GetString() is { Length: > 0 } refusalRef)
                    {
                        refusals.Add(refusalRef);
                    }
                    else if (result.TryGetProperty("code", out var codeProp)
                        && codeProp.GetString() is { Length: > 0 } rawCode)
                    {
                        refusals.Add(rawCode);
                    }
                }
            }
        }

        if (node.TryGetProperty("conflicts", out var conflictsProp)
            && conflictsProp.Kind == JsonKind.Object
            && conflictsProp.TryGetProperty("refusal", out var conflictRefusal)
            && conflictRefusal.GetString() is { Length: > 0 } conflictRef)
        {
            refusals.Add(conflictRef);
        }

        var writes = ReadStringArray(node, "writes");
        var reads = ReadStringArray(node, "reads");
        useCases.Add(useCaseId, new RawUseCase(useCaseId, kind, grant, refusals, writes, reads));
    }

    /// <summary>Collects a <c>translates</c> mapping from a <c>module-event</c> or <c>integration-event</c> node.</summary>
    /// <param name="node">The parsed contract-event node.</param>
    /// <param name="translations">The accumulated domain-event translations.</param>
    private static void CollectTranslation(JsonText node, Dictionary<string, HashSet<string>> translations)
    {
        if (!node.TryGetProperty("id", out var idProp)
            || idProp.GetString() is not { Length: > 0 } contractEventId
            || !node.TryGetProperty("translates", out var translatesProp)
            || translatesProp.GetString() is not { Length: > 0 } domainEventId)
        {
            return;
        }

        if (!translations.TryGetValue(domainEventId, out var targets))
        {
            targets = new HashSet<string>(StringComparer.Ordinal);
            translations[domainEventId] = targets;
        }

        targets.Add(contractEventId);
    }

    /// <summary>Reads an integer HTTP status field from a refusal entry, defaulting to 422.</summary>
    /// <param name="entry">The refusal entry node.</param>
    /// <returns>The parsed HTTP status code.</returns>
    private static int ReadStatus(JsonText entry)
    {
        if (!entry.TryGetProperty("status", out var statusProp))
        {
            return 422;
        }

        if (statusProp.GetNumber() is { Length: > 0 } numericText && int.TryParse(numericText, out var numeric))
        {
            return numeric;
        }

        if (statusProp.GetString() is { Length: > 0 } text && int.TryParse(text, out var parsed))
        {
            return parsed;
        }

        return 422;
    }

    /// <summary>Reads a YAML string list property from a node.</summary>
    /// <param name="node">The parent object node.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The non-empty string values in array order.</returns>
    private static List<string> ReadStringArray(JsonText node, string property)
    {
        var values = new List<string>();

        if (!node.TryGetProperty(property, out var listProp) || listProp.Kind != JsonKind.Array)
        {
            return values;
        }

        foreach (var item in listProp.Items)
        {
            if (item.GetString() is { Length: > 0 } value)
            {
                values.Add(value);
            }
        }

        return values;
    }

    /// <summary>Intermediate use-case facts before refusal catalog and query invalidation resolution.</summary>
    internal sealed class RawUseCase
    {
        /// <summary>Initializes a new instance of the <see cref="RawUseCase" /> class.</summary>
        /// <param name="useCaseId">The use-case record identifier.</param>
        /// <param name="kind">The use-case kind.</param>
        /// <param name="grant">The raw access grant expression.</param>
        /// <param name="refusals">The referenced refusal IDs or codes.</param>
        /// <param name="writes">The aggregate or model IDs written.</param>
        /// <param name="reads">The aggregate or model IDs read.</param>
        public RawUseCase(
            string useCaseId,
            string kind,
            string grant,
            List<string> refusals,
            List<string> writes,
            List<string> reads)
        {
            UseCaseId = useCaseId;
            Kind = kind;
            Grant = grant;
            Refusals = refusals;
            Writes = writes;
            Reads = reads;
        }

        /// <summary>Gets the use-case record identifier.</summary>
        public string UseCaseId { get; }

        /// <summary>Gets the use-case kind.</summary>
        public string Kind { get; }

        /// <summary>Gets the raw access grant expression.</summary>
        public string Grant { get; }

        /// <summary>Gets the referenced refusal IDs or codes.</summary>
        public List<string> Refusals { get; }

        /// <summary>Gets the written record identifiers.</summary>
        public List<string> Writes { get; }

        /// <summary>Gets the read record identifiers.</summary>
        public List<string> Reads { get; }
    }
}

using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Shared naming and OpenAPI operation lookup conventions used across model bridge
///     rendering and implementation checks.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncConventions
{
    /// <summary>
    ///     The C# type name of one domain event: the aggregate name and the event name in
    ///     PascalCase with the <c>DomainEvent</c> suffix, such as <c>InvoiceIssuedDomainEvent</c>.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the home segment of the event identifier.</param>
    /// <param name="eventName">The event name in kebab-case, the name segment of the event identifier.</param>
    /// <returns>The domain event type name.</returns>
    public static string DomainEventTypeNameOf(string aggregate, string eventName) =>
        SyncNaming.AppendSuffixOnce(
            SyncNaming.JoinPascalNames(SyncNaming.ModulePascal(aggregate), SyncNaming.ModulePascal(eventName)),
            "DomainEvent");

    /// <summary>
    ///     The C# exception class name of one aggregate refusal: the singular aggregate root name
    ///     and refusal name in PascalCase with the <c>DomainException</c> suffix.
    /// </summary>
    /// <param name="root">The aggregate root name, in either number.</param>
    /// <param name="refusalName">The refusal name after its module home.</param>
    /// <returns>The domain exception class name.</returns>
    public static string DomainExceptionNameOf(string root, string refusalName)
    {
        var refusal = SyncNaming.ConstName(refusalName);
        var prefix = SyncNaming.ConstName(SingularKebab(root));

        return SyncNaming.JoinPascalNames(prefix, refusal) + "DomainException";
    }

    /// <summary>
    ///     The CLR type name of one module event or integration event record: derived from the
    ///     translated domain event when it is the sole contract event of its kind translating that
    ///     fact, or from the contract event's own record name otherwise.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The module-event or integration-event record.</param>
    /// <param name="aggregate">The translated domain event's aggregate segment, or null.</param>
    /// <param name="domainEventName">The translated domain event's name segment, or null.</param>
    /// <param name="recordName">The contract event's own record name segment.</param>
    /// <param name="isIntegrationEvent">Whether the contract event is an integration event.</param>
    /// <returns>The non-colliding CLR type name.</returns>
    public static string ResolveContractEventTypeName(
        ProjectModel model,
        Record record,
        string? aggregate,
        string? domainEventName,
        string recordName,
        bool isIntegrationEvent)
    {
        if (aggregate is null || domainEventName is null)
        {
            return ContractEventTypeNameOf(recordName, null, isIntegrationEvent);
        }

        var translates = record.Field(RecordFields.Translates);
        if (translates is { Length: > 0 })
        {
            var bare = Naming.StripFragment(translates);
            var peers = 0;
            foreach (var candidate in model.Records)
            {
                if (candidate.Derived || candidate.Type != record.Type)
                {
                    continue;
                }

                var otherTranslates = candidate.Field(RecordFields.Translates);
                if (otherTranslates is { Length: > 0 }
                    && string.Equals(Naming.StripFragment(otherTranslates), bare, StringComparison.Ordinal))
                {
                    peers++;
                    if (peers > 1)
                    {
                        return ContractEventTypeNameOf(recordName, null, isIntegrationEvent);
                    }
                }
            }
        }

        return ContractEventTypeNameOf(aggregate, domainEventName, isIntegrationEvent);
    }

    /// <summary>
    ///     The contract event type name of one or two name segments, joined without duplicating
    ///     a shared seam word and ending with <c>ModuleEvent</c> or <c>IntegrationEvent</c>.
    /// </summary>
    /// <param name="firstSegment">The first name segment in kebab-case.</param>
    /// <param name="secondSegment">The optional second name segment in kebab-case.</param>
    /// <param name="isIntegrationEvent">Whether the contract event is an integration event.</param>
    /// <returns>The contract event type name.</returns>
    public static string ContractEventTypeNameOf(string firstSegment, string? secondSegment, bool isIntegrationEvent)
    {
        var stem = secondSegment is { Length: > 0 } second
            ? SyncNaming.JoinPascalNames(SyncNaming.ModulePascal(firstSegment), SyncNaming.ModulePascal(second))
            : SyncNaming.ModulePascal(firstSegment);
        var suffix = isIntegrationEvent ? "IntegrationEvent" : "ModuleEvent";

        return SyncNaming.AppendSuffixOnce(SyncNaming.JoinPascalNames(stem, suffix), suffix);
    }

    /// <summary>The stable message contract wire name of one contract event.</summary>
    /// <param name="recordId">The contract event identifier.</param>
    /// <param name="typeName">The fallback CLR type name.</param>
    /// <param name="isIntegrationEvent">Whether the contract event is an integration event.</param>
    /// <param name="namespace">The C# namespace used as module fallback.</param>
    /// <returns>The wire contract name.</returns>
    public static string ContractEventWireNameOf(string recordId, string typeName, bool isIntegrationEvent, string @namespace)
    {
        Identifiers.TrySplit(recordId, out _, out var home, out var name);
        var module = home is { Length: > 0 } ? home : ModuleOfNamespace(@namespace);
        var kebab = name.Length > 0 ? name : Naming.Kebab(typeName);

        return isIntegrationEvent ? $"{module}.{kebab}" : $"{module}.{kebab}.module";
    }

    /// <summary>
    ///     The merged OpenAPI index of every declared client contract and the declared contract path,
    ///     first operation per use case wins in frontend declaration order.
    /// </summary>
    /// <param name="model">The built project model holding the declared frontends.</param>
    /// <returns>The merged operation index, empty when no contract declares an operation.</returns>
    public static OpenApiMetadataIndex OperationsIndexOf(ProjectModel model)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Client is { } client && seen.Add(Path.GetFullPath(client.Contract)))
            {
                paths.Add(client.Contract);
            }
        }

        if (model.Config.ContractPath is { Length: > 0 } contractPath && seen.Add(Path.GetFullPath(contractPath)))
        {
            paths.Add(contractPath);
        }

        if (paths.Count == 0)
        {
            return OpenApiMetadataIndex.Empty;
        }

        var operations = new List<OpenApiOperationMetadata>();
        var byUseCase = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.Ordinal);
        var byOperationId = new Dictionary<string, OpenApiOperationMetadata>(StringComparer.OrdinalIgnoreCase);
        var typedIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var closedSets = new Dictionary<string, OpenApiClosedSetMetadata>(StringComparer.Ordinal);
        var records = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var path in paths)
        {
            var index = OpenApiMetadataReader.ForContract(model, path);
            operations.AddRange(index.Operations);

            foreach (var entry in index.OperationsByUseCase)
            {
                byUseCase.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.OperationsByOperationId)
            {
                byOperationId.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.TypedIdSchemas)
            {
                typedIds.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.ClosedSetSchemas)
            {
                closedSets.TryAdd(entry.Key, entry.Value);
            }

            foreach (var entry in index.RecordSchemas)
            {
                records.TryAdd(entry.Key, entry.Value);
            }
        }

        return new OpenApiMetadataIndex(operations, byUseCase, byOperationId, typedIds, closedSets, records);
    }

    /// <summary>The module segment of a Contracts namespace: its second segment in kebab-case, or the first segment when it holds no second.</summary>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The module name in kebab-case.</returns>
    private static string ModuleOfNamespace(string @namespace)
    {
        var segments = @namespace.Split('.');

        return Naming.Kebab(segments.Length > 1 ? segments[1] : segments[0]);
    }

    /// <summary>The singular kebab-case form of an aggregate name in either number.</summary>
    /// <param name="name">The aggregate name as written.</param>
    /// <returns>The singular aggregate name in kebab-case, or empty when it names none.</returns>
    private static string SingularKebab(string name)
    {
        var words = Naming.Kebab(name).Split('-', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            return string.Empty;
        }

        var of = Array.IndexOf(words, "of");
        var at = of > 0 ? of - 1 : words.Length - 1;
        words[at] = SingularWord(words[at]);

        return string.Join("-", words);
    }

    /// <summary>The singular of one lowercase word, by the rules the folder names follow.</summary>
    /// <param name="word">The lowercase word.</param>
    /// <returns>The singular word.</returns>
    private static string SingularWord(string word)
    {
        if (word == "people")
        {
            return "person";
        }

        if (word is "settings" or "series" or "news")
        {
            return word;
        }

        if (word.Length > 3 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        if (word.Length > 4
            && (word.EndsWith("sses", StringComparison.Ordinal)
                || word.EndsWith("shes", StringComparison.Ordinal)
                || word.EndsWith("ches", StringComparison.Ordinal)
                || word.EndsWith("xes", StringComparison.Ordinal)
                || word.EndsWith("zes", StringComparison.Ordinal)))
        {
            return word[..^2];
        }

        if (word.Length > 1 && word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal))
        {
            return word[..^1];
        }

        return word;
    }
}

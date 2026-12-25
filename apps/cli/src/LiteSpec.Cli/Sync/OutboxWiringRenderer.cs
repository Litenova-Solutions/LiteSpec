using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Settings;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders continuous outbox and LiteBus module wiring from the records:
///     one <c>IDomainEventTranslator&lt;T&gt;</c> class per translated domain event
///     under <c>Infrastructure/Messaging/{DomainEvent}Translator.generated.cs</c>
///     delegating to <see cref="ContractEventsRenderer"/>'s <c>From</c> factory while
///     preserving domain-event or deterministic message identities across retries, plus
///     per module the sealed generated outbox wiring class carrying harvest entries,
///     outbox decisions, and contract registrations, the recurring job wiring class
///     carrying failure policies and job registration, and the three standalone
///     messaging entry records. Refusal registration lives only in the refusal
///     wiring class, and DI registration and LiteBus mediation live only in the
///     module wiring class.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class OutboxWiringRenderer
{
    /// <summary>Per-model caches of normalized source-tree lookups and command-type indexes, built once per model so every recurring job lookup reuses them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, CommandTypeModelCache> CommandTypeCaches = new();

    /// <summary>Holds the per-model command-type caches: the normalized source-tree snapshot and the disk root indexes built from it.</summary>
    private sealed class CommandTypeModelCache
    {
        /// <summary>Gets the gate guarding snapshot rebuilds.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets or sets the normalized source-tree snapshot, replaced when the model's source trees change.</summary>
        public CommandTypeSnapshot? Snapshot { get; set; }

        /// <summary>Gets the disk command-type index of each scanned root by its normalized full path.</summary>
        public ConcurrentDictionary<string, CommandDiskRootIndex> DiskRoots { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The normalized source-tree snapshot of one model: its lookup by normalized path and its top-level types by type name.</summary>
    /// <param name="SourceTrees">The source-tree set the snapshot was built from.</param>
    /// <param name="SourceTreeCount">The source-tree count when the snapshot was built.</param>
    /// <param name="TreeLookup">Every source tree by normalized file path, the first entry in ordinal key order winning a shared path.</param>
    /// <param name="TypesByName">Every top-level type declaration of every source tree by its simple type name, in ordinal key order.</param>
    private sealed record CommandTypeSnapshot(
        IReadOnlyDictionary<string, SyntaxTree> SourceTrees,
        int SourceTreeCount,
        Dictionary<string, SyntaxTree> TreeLookup,
        Dictionary<string, List<CommandTypeDeclaration>> TypesByName);

    /// <summary>One top-level type declaration found in a source tree or a disk file, with the namespace and generated flag its inspection needs.</summary>
    /// <param name="Type">The type declaration syntax.</param>
    /// <param name="Namespace">The enclosing namespace of the declaration, or null when none wraps it.</param>
    /// <param name="IsGenerated">Whether the declaring file is a <c>*.generated.cs</c> file.</param>
    /// <param name="FilePath">The normalized path of the declaring file.</param>
    private sealed record CommandTypeDeclaration(
        TypeDeclarationSyntax Type,
        string? Namespace,
        bool IsGenerated,
        string FilePath);

    /// <summary>The top-level types found on disk under one root that the model's source trees do not hold, by simple type name.</summary>
    /// <param name="TypesByName">Every top-level type declaration of the root's disk files by its simple type name, in walk order.</param>
    private sealed record CommandDiskRootIndex(Dictionary<string, List<CommandTypeDeclaration>> TypesByName);

    /// <summary>One translated contract event targeting a domain event.</summary>
    /// <param name="RecordId">The module-event or integration-event record identifier.</param>
    /// <param name="TypeName">The C# contract event type name.</param>
    /// <param name="Namespace">The C# namespace declaring <paramref name="TypeName"/>.</param>
    /// <param name="ContractName">The stable message contract name.</param>
    /// <param name="IsIntegrationEvent">Whether the target is an integration event carrying envelope properties.</param>
    /// <param name="HasFromFactory">Whether <see cref="ContractEventsRenderer"/> emitted a <c>From</c> factory for this target.</param>
    /// <param name="HasZeroFields">Whether the contract event carries zero fields.</param>
    /// <param name="MatchedAllFields">Whether every field on the contract event matched a domain-event field.</param>
    public sealed record TranslationTarget(
        string RecordId,
        string TypeName,
        string Namespace,
        string ContractName,
        bool IsIntegrationEvent,
        bool HasFromFactory,
        bool HasZeroFields,
        bool MatchedAllFields);

    /// <summary>One domain-event translator specification grouping every contract event translated from one domain event.</summary>
    /// <param name="DomainEventId">The source domain-event identifier.</param>
    /// <param name="Module">The owning module name.</param>
    /// <param name="DomainEventType">The source domain-event C# type name.</param>
    /// <param name="DomainEventNamespace">The namespace declaring <paramref name="DomainEventType"/>.</param>
    /// <param name="TranslatorTypeName">The generated translator C# class name.</param>
    /// <param name="TranslatorNamespace">The namespace declaring <paramref name="TranslatorTypeName"/>.</param>
    /// <param name="MessageIdProperty">The PascalCase <c>Guid</c> or typed-ID message/event identity property on the domain event, or null.</param>
    /// <param name="MessageIdIsTypedId">Whether <paramref name="MessageIdProperty"/> is a typed identifier exposing <c>.Value</c>.</param>
    /// <param name="OccurredAtProperty">The PascalCase <c>DateTimeOffset</c> timestamp property on the domain event, or null.</param>
    /// <param name="Targets">The translated contract events emitted when the domain event is translated.</param>
    /// <param name="ExtraUsings">Optional extra namespaces required by <c>ModuleEventMapping</c> extension blocks.</param>
    public sealed record TranslatorSpec(
        string DomainEventId,
        string Module,
        string DomainEventType,
        string DomainEventNamespace,
        string TranslatorTypeName,
        string TranslatorNamespace,
        string? MessageIdProperty,
        bool MessageIdIsTypedId,
        string? OccurredAtProperty,
        IReadOnlyList<TranslationTarget> Targets,
        IReadOnlyList<string>? ExtraUsings = null);

    /// <summary>
    ///     Collects generated <c>IDomainEventTranslator&lt;T&gt;</c> files and per-module
    ///     LiteBus/outbox wiring classes for the <c>outbox-wiring</c> sync target.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(errors);

        var translatorsByDomainEvent = CollectTranslators(model, target, files, errors);
        CollectModuleOutboxWiring(model, target, translatorsByDomainEvent, files);
    }

    /// <summary>Renders one sealed <c>IDomainEventTranslator&lt;T&gt;</c> class delegating to <c>From</c> factories and preserving message identities.</summary>
    /// <param name="spec">The translator specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderTranslatorDotnet(TranslatorSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var hasIntegration = spec.Targets.Any(item => item.IsIntegrationEvent);
        var needsDeterministicId = hasIntegration && spec.MessageIdProperty is null;
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.CodeDom.Compiler",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            "LiteBus.Messaging.Abstractions",
            spec.DomainEventNamespace,
        };

        if (needsDeterministicId)
        {
            usings.Add("System.Buffers.Binary");
            usings.Add("System.Text");
        }

        foreach (var target in spec.Targets)
        {
            if (target.Namespace.Length > 0)
            {
                usings.Add(target.Namespace);
            }
        }

        if (spec.ExtraUsings is { Count: > 0 })
        {
            foreach (var extra in spec.ExtraUsings)
            {
                if (extra.Length > 0)
                {
                    usings.Add(extra);
                }
            }
        }

        usings.Remove(spec.TranslatorNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.AddRange([
            "",
            $"namespace {spec.TranslatorNamespace};",
            "",
            $"/// <summary>Translates <see cref=\"{SyncNaming.EscapeXml(spec.DomainEventType)}\"/> into the module and integration contract events",
            "/// declared for it.</summary>",
            SyncNaming.ImplementsLine(spec.DomainEventId, "translation"),
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]",
            $"internal sealed class {spec.TranslatorTypeName} : IDomainEventTranslator<{spec.DomainEventType}>",
            "{",
            $"    /// <summary>Translates a <see cref=\"{SyncNaming.EscapeXml(spec.DomainEventType)}\"/> into its outbound contract events while preserving message.",
            "    /// message identities across retries.</summary>",
            "    /// <param name=\"domainEvent\">The raised domain event.</param>",
            "    /// <param name=\"context\">The LiteBus translation context.</param>",
            "    /// <param name=\"cancellationToken\">The cancellation token.</param>",
            "    /// <returns>The translated contract events.</returns>",
            $"    public ValueTask<IReadOnlyList<object>> TranslateAsync(",
            $"        {spec.DomainEventType} domainEvent,",
            "        DomainEventTranslationContext context,",
            "        CancellationToken cancellationToken = default)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(domainEvent);",
            "        ArgumentNullException.ThrowIfNull(context);",
            "        cancellationToken.ThrowIfCancellationRequested();",
            "",
            $"        var translated = new List<object>({spec.Targets.Count.ToString(CultureInfo.InvariantCulture)});",
        ]);

        foreach (var item in spec.Targets.OrderBy(entry => entry.RecordId, StringComparer.Ordinal))
        {
            var construction = item.HasFromFactory
                ? $"{item.TypeName}.From(domainEvent)"
                : $"new {item.TypeName}()";

            if (!item.IsIntegrationEvent)
            {
                lines.Add($"        translated.Add({construction});");
                continue;
            }

            var messageIdExpr = spec.MessageIdProperty is { Length: > 0 } idProp
                ? spec.MessageIdIsTypedId ? $"domainEvent.{idProp}.Value" : $"domainEvent.{idProp}"
                : $"DeterministicMessageId(domainEvent, context, \"{SyncNaming.EscapeLiteral(item.ContractName)}\")";

            if (spec.OccurredAtProperty is { Length: > 0 } occurredProp)
            {
                lines.Add($"        translated.Add({construction}.WithEnvelope(");
                lines.Add($"            {messageIdExpr},");
                lines.Add($"            domainEvent.{occurredProp}));");
            }
            else
            {
                lines.Add($"        translated.Add({construction}.WithEnvelope({messageIdExpr}));");
            }
        }

        lines.Add("");
        lines.Add("        return ValueTask.FromResult<IReadOnlyList<object>>(translated);");
        lines.Add("    }");

        if (needsDeterministicId)
        {
            lines.Add("");
            lines.Add("    /// <summary>Derives a deterministic message identifier so outbox retries never mint a new");
            lines.Add("    /// <c>Guid.CreateVersion7()</c>.</summary>");
            lines.Add("    /// <param name=\"domainEvent\">The raised domain event.</param>");
            lines.Add("    /// <param name=\"context\">The translation context carrying correlation and causation identifiers.</param>");
            lines.Add("    /// <param name=\"contractName\">The stable contract name of the translated event.</param>");
            lines.Add("    /// <returns>A deterministic RFC 9562 v4-formatted UUID derived from the event and translation context.</returns>");
            lines.AddRange(SyncNaming.WrapArguments(
                $"    private static Guid DeterministicMessageId(",
                [
                    $"{spec.DomainEventType} domainEvent",
                    "DomainEventTranslationContext context",
                    "string contractName",
                ],
                ")",
                ""));
            lines.Add("    {");
            lines.AddRange(SyncNaming.WrapArguments(
                "        var material = string.Join('|',",
                [
                    "contractName",
                    "context.CausationId ?? string.Empty",
                    "context.CorrelationId ?? string.Empty",
                    "context.TenantId ?? string.Empty",
                    "domainEvent.ToString()",
                ],
                ");",
                ""));
            lines.Add("        var utf8 = Encoding.UTF8.GetBytes(material);");
            lines.Add("        ulong high = 14695981039346656037UL;");
            lines.Add("        ulong low = 1099511628211UL;");
            lines.Add("");
            lines.Add("        unchecked");
            lines.Add("        {");
            lines.Add("            for (var index = 0; index < utf8.Length; index++)");
            lines.Add("            {");
            lines.Add("                high = (high ^ utf8[index]) * 1099511628211UL;");
            lines.Add("                low = ((low << 7) | (low >> 57)) ^ (uint)(utf8[index] + (index * 31));");
            lines.Add("                low *= 6364136223846793005UL;");
            lines.Add("            }");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        Span<byte> bytes = stackalloc byte[16];");
            lines.Add("        BinaryPrimitives.WriteUInt64BigEndian(bytes[..8], high);");
            lines.Add("        BinaryPrimitives.WriteUInt64BigEndian(bytes[8..], low);");
            lines.Add("        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x40);");
            lines.Add("        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);");
            lines.Add("        return new Guid(bytes, bigEndian: true);");
            lines.Add("    }");
        }

        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Builds and renders all <c>IDomainEventTranslator&lt;T&gt;</c> files, returning the active translators indexed by domain-event identifier.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="files">The output list to append generated translator files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <returns>The rendered translator specifications indexed by domain-event identifier.</returns>
    private static Dictionary<string, TranslatorSpec> CollectTranslators(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        var translators = new Dictionary<string, TranslatorSpec>(StringComparer.Ordinal);
        var groupedTargets = new Dictionary<string, (Record DomainEvent, string Module, string Aggregate, string EventName, List<(TranslationTarget Target, string ContractModule, string Plural)> Targets)>(StringComparer.Ordinal);

        var explicitContractTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "contract-events" && item.Stack == "dotnet");
        var hasContractEventsTarget = explicitContractTarget is not null;
        var contractTarget = explicitContractTarget ?? target;
        var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet")
            ?? target;

        foreach (var record in model.Records
            .Where(candidate => candidate.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var isIntegration = record.Type == RecordTypes.IntegrationEvent;

            if (isIntegration && string.Equals(record.Field(RecordFields.Direction), "receive", StringComparison.Ordinal))
            {
                continue;
            }

            if (!isIntegration && !ReactionDispatchRenderer.ShouldStageModuleEvent(model, record))
            {
                continue;
            }

            var translates = record.Field(RecordFields.Translates);

            if (translates is not { Length: > 0 })
            {
                continue;
            }

            var bareDomainId = Naming.StripFragment(translates);

            if (!model.ById.TryGetValue(bareDomainId, out var domainEvent)
                || domainEvent.Derived
                || domainEvent.Type != RecordTypes.DomainEvent
                || !Identifiers.TrySplit(bareDomainId, out _, out var eventHome, out var eventName)
                || eventHome is not { Length: > 0 }
                || eventName.Length == 0)
            {
                errors.Add($"Contract event '{record.Id}' translates unknown domain event '{translates}'.");
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var contractHome, out var contractNameSegment)
                || contractNameSegment.Length == 0)
            {
                continue;
            }

            var contractModule = record.Module ?? contractHome ?? ResolveDomainEventModule(model, domainEvent, eventHome) ?? contractNameSegment;
            var domainModule = ResolveDomainEventModule(model, domainEvent, eventHome) ?? contractModule;

            if (!SyncPlan.MatchesModuleFilter(domainModule))
            {
                continue;
            }
            var domainEventType = DomainEventsRenderer.TypeNameOf(eventHome, eventName);
            var domainFields = DomainEventsRenderer.FieldsOf(domainEvent.Objects(RecordFields.Fields), domainEventType);
            var contractModuleNs = SyncNaming.ResolveModule(contractTarget.Namespace, contractModule);
            var plural = Naming.PluralPascal(eventHome);
            var contractModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, contractModule);
            var contractContractsFolder = SyncPlan.ResolveContractsFolder(contractModuleFolder);
            string defaultTypeName;
            bool matchedAll;
            int fieldCount;

            if (isIntegration)
            {
                Identifiers.TrySplit(record.Id, out _, out _, out var integrationName);
                defaultTypeName = ContractEventsRenderer.ResolveTypeName(model, record, eventHome, eventName, integrationName, isIntegrationEvent: true);
                var fields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), defaultTypeName);
                fieldCount = fields.Count;
                matchedAll = fields.Count > 0 && fields.All(field => domainFields.Any(domain => SameField(domain.Name, field.Name)));
            }
            else
            {
                Identifiers.TrySplit(record.Id, out _, out _, out var moduleEventName);
                defaultTypeName = ContractEventsRenderer.ResolveTypeName(model, record, eventHome, eventName, moduleEventName, isIntegrationEvent: false);
                var listed = ContractModuleFieldNamesOf(record);
                fieldCount = listed.Count;
                matchedAll = listed.Count > 0 && listed.All(fieldName => domainFields.Any(domain => SameField(domain.Name, fieldName)));
            }

            var defaultNamespace = $"{contractModuleNs}.Contracts.{plural}.Events";
            var wireContractName = ContractEventsRenderer.ContractNameOf(record.Id, defaultTypeName, isIntegration, defaultNamespace);
            var declaredContract = SyncPlan.FindDeclaredMessageContract(model, contractModuleFolder, contractContractsFolder, wireContractName);
            var contractTypeName = declaredContract?.TypeName ?? defaultTypeName;
            var contractNs = declaredContract?.Namespace
                ?? SyncPlan.FindDeclaredTypeNamespace(model, contractModuleFolder, contractContractsFolder, defaultTypeName)
                ?? defaultNamespace;

            if (!groupedTargets.TryGetValue(bareDomainId, out var group))
            {
                group = (domainEvent, domainModule, eventHome, eventName, new List<(TranslationTarget, string, string)>());
                groupedTargets[bareDomainId] = group;
            }

            group.Targets.Add((new TranslationTarget(
                record.Id,
                contractTypeName,
                contractNs,
                wireContractName,
                isIntegration,
                HasFromFactory: matchedAll && fieldCount > 0,
                HasZeroFields: fieldCount == 0,
                MatchedAllFields: matchedAll || fieldCount == 0), contractModule, plural));
        }

        foreach (var (_, group) in groupedTargets.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (group.Targets.Count == 0)
            {
                continue;
            }

            var domainEvent = group.DomainEvent;
            var module = group.Module;
            var domainModuleNs = SyncNaming.ResolveModule(domainTarget.Namespace, module);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var domainModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, module);
            var (domainEventType, domainEventNs) = SyncPlan.ResolveDomainEventType(
                model,
                domainModuleFolder,
                domainEvent.Id,
                group.Aggregate,
                group.EventName,
                $"{domainModuleNs}.Domain.{Naming.PluralPascal(group.Aggregate)}.Events");
            var translatorTypeName = SyncNaming.AppendSuffixOnce(
                SyncNaming.JoinPascalNames(SyncNaming.ModulePascal(group.Aggregate), SyncNaming.ModulePascal(group.EventName)),
                "Translator");
            var moduleNs = SyncNaming.ResolveModule(target.Namespace, module);
            var translatorNs = $"{moduleNs}.Infrastructure.Messaging";
            var dir = Path.Combine(moduleFolder, "Infrastructure", "Messaging");
            var handFile = Path.Combine(dir, translatorTypeName + ".cs");
            var handOverrides = ReactionDispatchRenderer.HandWrittenTypeOverrides(handFile, translatorTypeName, ["TranslateAsync"]);

            var unmatched = group.Targets.Where(item => !item.Target.MatchedAllFields).ToList();

            if (unmatched.Count > 0 && !handOverrides)
            {
                foreach (var bad in unmatched)
                {
                    errors.Add(
                        $"Contract event '{bad.Target.RecordId}' translates '{domainEvent.Id}', but carries unmatched fields that require a hand-written '{translatorTypeName}.cs' or matching domain-event fields.");
                }

                continue;
            }

            var extraUsings = new SortedSet<string>(StringComparer.Ordinal);
            var missingFromFactory = false;

            if (!handOverrides)
            {
                foreach (var entry in group.Targets)
                {
                    if (!entry.Target.HasFromFactory)
                    {
                        continue;
                    }

                    var contractModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, entry.ContractModule);
                    var contractContractsFolder = SyncPlan.ResolveContractsFolder(contractModuleFolder);
                    var separateContracts = SyncPlan.HasSeparateContractsProject(contractModuleFolder)
                        || SyncPlan.HasSeparateContractsProject(model, entry.ContractModule);
                    var eventsFolder = SyncPlan.ResolveCaseInsensitivePath(contractContractsFolder, entry.Plural, "Events");
                    var hasHandWrittenEventFile = File.Exists(Path.Combine(eventsFolder, $"{entry.Target.TypeName}.cs"))
                        || SyncPlan.FindDeclaredType(model, contractModuleFolder, contractContractsFolder, entry.Target.TypeName) is not null;
                    var isGeneratedWithFrom = hasContractEventsTarget && !separateContracts && !hasHandWrittenEventFile;

                    if (isGeneratedWithFrom)
                    {
                        continue;
                    }

                    if (!ContractEventsRenderer.HasMatchingFromFactory(
                        model,
                        contractModuleFolder,
                        contractContractsFolder,
                        moduleFolder,
                        entry.Target.TypeName,
                        argumentCount: 1,
                        out var mappingNamespace))
                    {
                        missingFromFactory = true;
                        break;
                    }

                    if (mappingNamespace is { Length: > 0 })
                    {
                        extraUsings.Add(mappingNamespace);
                    }
                }
            }

            if (missingFromFactory)
            {
                continue;
            }

            var domainFields = DomainEventsRenderer.FieldsOf(domainEvent.Objects(RecordFields.Fields), domainEventType);
            var (msgIdProp, msgIdIsTyped) = FindMessageIdField(domainFields);
            var occurredAtProp = FindOccurredAtField(domainFields);

            var spec = new TranslatorSpec(
                domainEvent.Id,
                module,
                domainEventType,
                domainEventNs,
                translatorTypeName,
                translatorNs,
                msgIdProp,
                msgIdIsTyped,
                occurredAtProp,
                [.. group.Targets.Select(item => item.Target)],
                extraUsings.Count > 0 ? [.. extraUsings] : null);

            translators[domainEvent.Id] = spec;

            if (!handOverrides)
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(dir, $"{translatorTypeName}.generated.cs"),
                    RenderTranslatorDotnet(spec)));
            }
        }

        return translators;
    }

    /// <summary>Collects per-module outbox wiring, recurring job wiring, and messaging entry record files under <c>Infrastructure/Messaging/</c> from outbox decisions, contracts, failure policies, jobs, and services.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="translatorsByDomainEvent">The active translators keyed by domain-event identifier.</param>
    /// <param name="files">The output list to append generated wiring files to.</param>
    private static void CollectModuleOutboxWiring(
        ProjectModel model,
        SyncTarget target,
        Dictionary<string, TranslatorSpec> translatorsByDomainEvent,
        List<SyncPlan.SyncedFile> files)
    {
        var refusalsByModule = model.RefusalSets
            .GroupBy(entry => entry.Module, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<RefusalEntry>)[.. group], StringComparer.Ordinal);
        var categories = ReadRefusalCategories(model);
        var consumers = RecordEntries.DomainEventConsumers(model);

        var modules = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var module in refusalsByModule.Keys)
        {
            modules.Add(module);
        }

        foreach (var record in model.Records.Where(candidate => !candidate.Derived))
        {
            if (record.Type is RecordTypes.UseCase
                or RecordTypes.DomainEvent
                or RecordTypes.ModuleEvent
                or RecordTypes.IntegrationEvent
                or RecordTypes.Reaction
                or RecordTypes.Job
                && record.Module is { Length: > 0 } module)
            {
                modules.Add(module);
            }
        }

        if (modules.Count == 0)
        {
            return;
        }

        var moduleList = modules.Where(SyncPlan.MatchesModuleFilter).ToList();

        if (moduleList.Count == 0)
        {
            return;
        }
        var servicesByModule = ReadGeneratedServices(model, moduleList, refusalsByModule, categories);
        var refusalTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "refusal-codes" && item.Stack == "dotnet");
        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet") ?? target;
        var contractTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "contract-events" && item.Stack == "dotnet") ?? target;
        var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet") ?? target;

        foreach (var module in moduleList)
        {
            var moduleName = SyncNaming.ModulePascal(module);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var moduleNs = SyncNaming.ResolveModule(target.Namespace, module);
            var wiringNs = moduleNs;
            var moduleRefusals = refusalsByModule.TryGetValue(module, out var heldRefusals) ? heldRefusals : [];
            var useCases = model.Records
                .Where(record => record.Type == RecordTypes.UseCase && !record.Derived && string.Equals(record.Module, module, StringComparison.Ordinal))
                .Select(record => new ModuleWiringRenderer.WiredUseCase(record.Id, record.Field(RecordFields.Kind) ?? "command"))
                .OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal)
                .ToList();

            var commandContracts = CollectCommandContracts(model, messagesTarget, module);
            var (outboxDecisions, recordHarvests) = CollectOutboxDecisionsAndHarvest(model, domainTarget, module, consumers, translatorsByDomainEvent);
            var (contractEvents, inboundEvents) = CollectContractAndInboundEvents(model, contractTarget, module);
            var translatorRegs = translatorsByDomainEvent.Values
                .Where(translator => string.Equals(translator.Module, module, StringComparison.Ordinal))
                .Select(translator => new ModuleWiringRenderer.TranslatorRegistrationEntry(
                    translator.DomainEventType,
                    translator.TranslatorTypeName,
                    translator.DomainEventNamespace,
                    translator.TranslatorNamespace))
                .ToList();
            var failurePolicies = CollectFailurePolicies(model, module);
            var recurringJobs = CollectRecurringJobs(model, target, module);

            var refusalCodesNs = ResolveRefusalCodesNamespace(refusalTarget, target, moduleFolder, moduleName, module);
            var refusalConstNames = RefusalCodesRenderer.ConstNamesOf(moduleRefusals);
            var refusalContributions = new List<ModuleWiringRenderer.RefusalContributionEntry>(moduleRefusals.Count);

            foreach (var refusal in moduleRefusals.OrderBy(entry => entry.Code, StringComparer.Ordinal))
            {
                categories.TryGetValue(refusal.Code, out var category);
                var status = refusal.Status ?? (category is { Length: > 0 } ? CategoryStatusOf(category) : null);
                var (kind, retryable) = ModuleWiringRenderer.RefusalKindOf(category, status);

                refusalContributions.Add(new ModuleWiringRenderer.RefusalContributionEntry(
                    refusal.Code,
                    kind,
                    refusal.Meaning,
                    retryable,
                    status,
                    refusalConstNames[refusal.Code],
                    refusal.Module));
            }

            var baseServices = servicesByModule[module];
            var combinedHarvest = baseServices.OutboxHarvest
                .Concat(recordHarvests.Select(item => new ModuleWiringRenderer.OutboxHarvestEntry(item.TypeName)))
                .GroupBy(item => SimpleAggregateNameOf(item.AggregateName), StringComparer.Ordinal)
                .Select(group => group
                    .OrderByDescending(item => item.AggregateName.Contains('.', StringComparison.Ordinal))
                    .ThenBy(item => item.AggregateName, StringComparer.Ordinal)
                    .First())
                .OrderBy(item => item.AggregateName, StringComparer.Ordinal)
                .ToList();
            var combinedUsings = new SortedSet<string>(baseServices.Usings ?? [], StringComparer.Ordinal);

            foreach (var item in recordHarvests)
            {
                if (item.Namespace.Length > 0)
                {
                    combinedUsings.Add(item.Namespace);
                }
            }

            var mergedServices = baseServices with
            {
                OutboxHarvest = combinedHarvest,
                Usings = [.. combinedUsings],
            };
            var spec = new ModuleWiringRenderer.LiteBusWiringSpec(
                outboxDecisions,
                contractEvents,
                commandContracts,
                refusalContributions,
                translatorRegs,
                failurePolicies,
                recurringJobs,
                inboundEvents,
                refusalCodesNs);

            var messagingFolder = Path.Combine(moduleFolder, "Infrastructure", "Messaging");

            // A tree declaring no aggregate root keeps the staged harvest; only a declared root exposing DomainEvents without StagedDomainEvents switches it.
            var stagedOnAggregateRoot = PlatformTypeLocator.HasTypeMember(model, "IAggregateRoot", "StagedDomainEvents");
            var stagedOnRoot = PlatformTypeLocator.HasTypeMember(model, "AggregateRoot", "StagedDomainEvents");
            var domainEventsOnAggregateRoot = PlatformTypeLocator.HasTypeMember(model, "IAggregateRoot", "DomainEvents");
            var domainEventsOnRoot = PlatformTypeLocator.HasTypeMember(model, "AggregateRoot", "DomainEvents");
            var declaresAggregateRoot = stagedOnAggregateRoot is not null || stagedOnRoot is not null
                || domainEventsOnAggregateRoot is not null || domainEventsOnRoot is not null;
            var useStagedDomainEvents = !declaresAggregateRoot
                || stagedOnAggregateRoot == true || stagedOnRoot == true
                || !(domainEventsOnAggregateRoot == true || domainEventsOnRoot == true);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(messagingFolder, $"{moduleName}OutboxWiring.generated.cs"),
                ModuleWiringRenderer.RenderOutboxWiringDotnet(module, wiringNs, mergedServices, spec, useStagedDomainEvents)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(messagingFolder, $"{moduleName}RecurringJobWiring.generated.cs"),
                ModuleWiringRenderer.RenderRecurringJobWiringDotnet(module, wiringNs, spec)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(messagingFolder, $"{moduleName}OutboxHarvestEntry.generated.cs"),
                ModuleWiringRenderer.RenderOutboxHarvestEntryRecordDotnet(module, wiringNs)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(messagingFolder, $"{moduleName}ReactionFailurePolicyEntry.generated.cs"),
                ModuleWiringRenderer.RenderReactionFailurePolicyEntryRecordDotnet(module, wiringNs)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(messagingFolder, $"{moduleName}RecurringJobPolicyEntry.generated.cs"),
                ModuleWiringRenderer.RenderRecurringJobPolicyEntryRecordDotnet(module, wiringNs)));
        }
    }

    /// <summary>Resolves the command contracts a module defines from its command use-case records.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="messagesTarget">The resolved <c>use-case-messages</c> or fallback target.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>The command contract entries for the module.</returns>
    private static List<ModuleWiringRenderer.CommandContractEntry> CollectCommandContracts(
        ProjectModel model,
        SyncTarget messagesTarget,
        string module)
    {
        var contracts = new List<ModuleWiringRenderer.CommandContractEntry>();
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var hasModuleCode = SyncPlan.HasModuleCode(model, moduleFolder, contractsFolder);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase
                && !candidate.Derived
                && string.Equals(candidate.Module, module, StringComparison.Ordinal)
                && string.Equals(candidate.Field(RecordFields.Kind), "command", StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var useCaseName) || useCaseName.Length == 0)
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, "command");
            var declaredNs = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, messageName);

            if (declaredNs is null
                && hasModuleCode
                && !SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName, includeGeneratedOnDisk: true))
            {
                continue;
            }

            var aggregate = UseCaseQueries.AggregateOf(model, record);
            string? segment = aggregate is not null
                && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
                && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
            var (yamlInputsNs, _) = SyncPlan.MessageNamespacesOf(model, messagesTarget, record, module, segment, stem);

            contracts.Add(new ModuleWiringRenderer.CommandContractEntry(
                messageName,
                UseCaseMessagesRenderer.ContractNameOf(record.Id),
                Version: 1,
                Namespace: declaredNs ?? yamlInputsNs));
        }

        return contracts;
    }

    /// <summary>Collects domain-event outbox decisions and record-derived aggregate harvest entries for one module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="domainTarget">The resolved <c>domain-events</c> or fallback target.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="consumers">The domain-event consumer lookup.</param>
    /// <param name="translatorsByDomainEvent">The active translators keyed by domain-event identifier.</param>
    /// <returns>The outbox decisions and record-derived aggregate harvest pairs.</returns>
    private static (
        List<ModuleWiringRenderer.OutboxDecisionEntry> Decisions,
        List<(string TypeName, string Namespace)> Harvests) CollectOutboxDecisionsAndHarvest(
        ProjectModel model,
        SyncTarget domainTarget,
        string module,
        IReadOnlyDictionary<string, IReadOnlyList<string>> consumers,
        Dictionary<string, TranslatorSpec> translatorsByDomainEvent)
    {
        var decisions = new List<ModuleWiringRenderer.OutboxDecisionEntry>();
        var harvests = new Dictionary<string, string>(StringComparer.Ordinal);
        var domainModuleNs = SyncNaming.ResolveModule(domainTarget.Namespace, module);
        var domainModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, module);
        var domainContractsFolder = SyncPlan.ResolveContractsFolder(domainModuleFolder);

        foreach (var domainEvent in model.Records
            .Where(candidate => candidate.Type == RecordTypes.DomainEvent && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(domainEvent.Id, out _, out var eventHome, out var eventName)
                || eventHome is not { Length: > 0 }
                || eventName.Length == 0)
            {
                continue;
            }

            var ownerModule = ResolveDomainEventModule(model, domainEvent, eventHome);

            if (ownerModule is null || !string.Equals(ownerModule, module, StringComparison.Ordinal))
            {
                continue;
            }

            var plural = Naming.PluralPascal(eventHome);
            var aggregateType = SyncNaming.ModulePascal(eventHome);
            var aggregateNs = SyncPlan.FindDeclaredTypeNamespace(model, domainModuleFolder, domainContractsFolder, aggregateType)
                ?? $"{domainModuleNs}.Domain.{plural}";
            harvests.TryAdd($"{aggregateNs}.{aggregateType}", aggregateNs);

            var (eventType, eventNs) = SyncPlan.ResolveDomainEventType(
                model,
                domainModuleFolder,
                domainEvent.Id,
                eventHome,
                eventName,
                $"{aggregateNs}.Events");
            var ignored = domainEvent.Flag(RecordFields.Ignored);
            var hasConsumer = consumers.TryGetValue(domainEvent.Id, out var named) && named.Count > 0;

            if (ignored)
            {
                decisions.Add(new ModuleWiringRenderer.OutboxDecisionEntry(
                    eventType,
                    "ignore",
                    DomainEventNamespace: eventNs));
            }
            else if (translatorsByDomainEvent.TryGetValue(domainEvent.Id, out var translator))
            {
                decisions.Add(new ModuleWiringRenderer.OutboxDecisionEntry(
                    eventType,
                    "translate",
                    TranslatorTypeName: translator.TranslatorTypeName,
                    DomainEventNamespace: eventNs,
                    TranslatorNamespace: translator.TranslatorNamespace));
            }
            else if (hasConsumer)
            {
                decisions.Add(new ModuleWiringRenderer.OutboxDecisionEntry(
                    eventType,
                    "stage",
                    DomainEventNamespace: eventNs));
            }
        }

        return (decisions, harvests.Select(pair => (pair.Key, pair.Value)).ToList());
    }

    /// <summary>Collects the inbound integration event type names originating outside local producers for one module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="contractTarget">The resolved <c>contract-events</c> or fallback target.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>The inbound event type names in ordinal order.</returns>
    internal static List<string> InboundEventTypesOf(ProjectModel model, SyncTarget contractTarget, string module) =>
        CollectContractAndInboundEvents(model, contractTarget, module).InboundEvents;

    /// <summary>Collects contract event registrations and inbound integration event type names for one module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="contractTarget">The resolved <c>contract-events</c> or fallback target.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>The contract event registrations and inbound event type names.</returns>
    internal static (
        List<ModuleWiringRenderer.ContractRegistrationEntry> Contracts,
        List<string> InboundEvents) CollectContractAndInboundEvents(
        ProjectModel model,
        SyncTarget contractTarget,
        string module)
    {
        var contracts = new List<ModuleWiringRenderer.ContractRegistrationEntry>();
        var inbound = new HashSet<string>(StringComparer.Ordinal);
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var isIntegration = record.Type == RecordTypes.IntegrationEvent;
            var translates = record.Field(RecordFields.Translates);
            string? aggregate = null;
            string? domainEventName = null;
            Record? domainEvent = null;

            if (translates is { Length: > 0 }
                && model.ById.TryGetValue(Naming.StripFragment(translates), out domainEvent)
                && Identifiers.TrySplit(Naming.StripFragment(translates), out _, out var eventHome, out var domName)
                && eventHome is { Length: > 0 }
                && domName.Length > 0)
            {
                aggregate = eventHome;
                domainEventName = domName;
            }

            var ownerModule = record.Module ?? domainEvent?.Module ?? home ?? name;

            if (!string.Equals(ownerModule, module, StringComparison.Ordinal))
            {
                continue;
            }

            var moduleNs = SyncNaming.ResolveModule(contractTarget.Namespace, ownerModule);
            var plural = Naming.PluralPascal(aggregate ?? name);
            var defaultTypeName = ContractEventsRenderer.ResolveTypeName(model, record, aggregate, domainEventName, name, isIntegrationEvent: isIntegration);
            var defaultNamespace = $"{moduleNs}.Contracts.{plural}.Events";
            var contractName = ContractEventsRenderer.ContractNameOf(record.Id, defaultTypeName, isIntegration, defaultNamespace);
            var declaredContract = SyncPlan.FindDeclaredMessageContract(model, moduleFolder, contractsFolder, contractName);
            var typeName = declaredContract?.TypeName ?? defaultTypeName;
            var eventNs = declaredContract?.Namespace
                ?? SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, defaultTypeName)
                ?? defaultNamespace;
            var version = declaredContract?.Version ?? 1;

            contracts.Add(new ModuleWiringRenderer.ContractRegistrationEntry(
                typeName,
                contractName,
                Version: version,
                Namespace: eventNs));

            if (isIntegration && string.Equals(record.Field(RecordFields.Direction), "receive", StringComparison.Ordinal))
            {
                inbound.Add($"{eventNs}.{typeName}");
                inbound.Add(typeName);
            }
        }

        // Also treat any inbound integration event consumed by a reaction in this module as externally produced.
        foreach (var reaction in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Reaction && !candidate.Derived && string.Equals(candidate.Module, module, StringComparison.Ordinal)))
        {
            foreach (var triggerId in reaction.Ids(RecordFields.TriggeredBy))
            {
                var bare = Naming.StripFragment(triggerId);

                if (model.ById.TryGetValue(bare, out var trigger)
                    && trigger.Type == RecordTypes.IntegrationEvent
                    && string.Equals(trigger.Field(RecordFields.Direction), "receive", StringComparison.Ordinal)
                    && Identifiers.TrySplit(bare, out _, out var triggerHome, out var triggerName)
                    && triggerName.Length > 0)
                {
                    var triggerModule = trigger.Module ?? triggerHome ?? triggerName;
                    var defaultTriggerNs = $"{SyncNaming.ResolveModule(contractTarget.Namespace, triggerModule)}.Contracts.{Naming.PluralPascal(triggerName)}.Events";
                    var defaultTriggerType = ContractEventsRenderer.TypeNameOf(triggerName, null, isIntegrationEvent: true);
                    var triggerContractName = ContractEventsRenderer.ContractNameOf(bare, defaultTriggerType, isIntegrationEvent: true, defaultTriggerNs);
                    var triggerModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, triggerModule);
                    var triggerContractsFolder = SyncPlan.ResolveContractsFolder(triggerModuleFolder);
                    var declaredTrigger = SyncPlan.FindDeclaredMessageContract(model, triggerModuleFolder, triggerContractsFolder, triggerContractName);
                    var triggerType = declaredTrigger?.TypeName ?? defaultTriggerType;
                    var triggerNs = declaredTrigger?.Namespace
                        ?? SyncPlan.FindDeclaredTypeNamespace(model, triggerModuleFolder, triggerContractsFolder, defaultTriggerType)
                        ?? defaultTriggerNs;
                    inbound.Add($"{triggerNs}.{triggerType}");
                    inbound.Add(triggerType);
                }
            }
        }

        return (contracts, inbound.OrderBy(item => item, StringComparer.Ordinal).ToList());
    }

    /// <summary>Reads declared <c>onFailure</c> retry and dead-letter policies from reaction and job records in one module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>The parsed failure policy entries.</returns>
    private static List<ModuleWiringRenderer.FailurePolicyEntry> CollectFailurePolicies(ProjectModel model, string module)
    {
        var policies = new List<ModuleWiringRenderer.FailurePolicyEntry>();

        foreach (var record in model.Records
            .Where(candidate => candidate.Type is RecordTypes.Reaction or RecordTypes.Job
                && !candidate.Derived
                && string.Equals(candidate.Module, module, StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (record.Raw.ValueKind != JsonValueKind.Object
                || !record.Raw.TryGetProperty(RecordFields.OnFailure, out var onFailure)
                || onFailure.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var mode = SyncPlan.EntryText(onFailure, RecordFields.Mode);

            if (mode.Length == 0)
            {
                continue;
            }

            int? maxAttempts = null;
            long? initialDelayTicks = null;
            long? maxDelayTicks = null;
            string? backoff = null;

            if (onFailure.TryGetProperty(RecordFields.Retry, out var retry) && retry.ValueKind == JsonValueKind.Object)
            {
                if (retry.TryGetProperty(RecordFields.MaxAttempts, out var attemptsNode) && attemptsNode.TryGetInt32(out var attempts))
                {
                    maxAttempts = attempts;
                }

                if (ReactionDispatchRenderer.TryParseIsoDuration(SyncPlan.EntryText(retry, RecordFields.InitialDelay), out var initialDelay))
                {
                    initialDelayTicks = initialDelay.Ticks;
                }

                if (ReactionDispatchRenderer.TryParseIsoDuration(SyncPlan.EntryText(retry, RecordFields.MaxDelay), out var maxDelay))
                {
                    maxDelayTicks = maxDelay.Ticks;
                }

                var rawBackoff = SyncPlan.EntryText(retry, RecordFields.Backoff);
                backoff = rawBackoff.Length > 0 ? rawBackoff : null;
            }

            var ifExhausted = SyncPlan.EntryText(onFailure, RecordFields.IfExhausted);
            long? deadLetterAfterTicks = null;
            string? deadLetterAction = null;

            if (onFailure.TryGetProperty(RecordFields.DeadLetter, out var deadLetter) && deadLetter.ValueKind == JsonValueKind.Object)
            {
                if (ReactionDispatchRenderer.TryParseIsoDuration(SyncPlan.EntryText(deadLetter, RecordFields.After), out var after))
                {
                    deadLetterAfterTicks = after.Ticks;
                }

                var rawAction = SyncPlan.EntryText(deadLetter, RecordFields.Action);
                deadLetterAction = rawAction.Length > 0 ? rawAction : null;
            }

            var surfacesIn = SyncPlan.EntryText(onFailure, RecordFields.SurfacesIn);
            var runbook = SyncPlan.EntryText(onFailure, RecordFields.Runbook);

            policies.Add(new ModuleWiringRenderer.FailurePolicyEntry(
                record.Id,
                record.Type == RecordTypes.Reaction ? "reaction" : "job",
                mode,
                maxAttempts,
                initialDelayTicks,
                maxDelayTicks,
                backoff,
                ifExhausted.Length > 0 ? ifExhausted : null,
                deadLetterAfterTicks,
                deadLetterAction,
                surfacesIn.Length > 0 ? surfacesIn : null,
                runbook.Length > 0 ? runbook : null));
        }

        return policies;
    }

    /// <summary>Reads scheduled and recurring-command job configurations for one module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>The scheduled recurring job entries for the module.</returns>
    private static List<ModuleWiringRenderer.RecurringJobEntry> CollectRecurringJobs(
        ProjectModel model,
        SyncTarget target,
        string module)
    {
        var jobs = new List<ModuleWiringRenderer.RecurringJobEntry>();

        foreach (var job in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Job
                && !candidate.Derived
                && string.Equals(candidate.Module, module, StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(job.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var kind = (job.Field(RecordFields.Kind) ?? "scheduled").Trim();

            if (!string.Equals(kind, "scheduled", StringComparison.Ordinal)
                && !string.Equals(kind, "recurring-command", StringComparison.Ordinal))
            {
                continue;
            }

            var folder = Naming.Pascal(name);
            var moduleNs = SyncNaming.ResolveModule(target.Namespace, module);
            var jobNs = $"{moduleNs}.Application.Jobs.{folder}";
            long? intervalTicks = null;
            string? cron = null;
            var runAtStartup = false;
            string? tzLiteral = null;

            JsonElement? scheduleNode = null;

            if (job.Raw.ValueKind == JsonValueKind.Object
                && job.Raw.TryGetProperty(RecordFields.Schedule, out var scheduleProperty)
                && scheduleProperty.ValueKind == JsonValueKind.Object)
            {
                scheduleNode = scheduleProperty;
            }
            else if (job.Raw.ValueKind == JsonValueKind.Object
                && job.Raw.TryGetProperty("cadence", out var cadenceProperty)
                && cadenceProperty.ValueKind == JsonValueKind.Object)
            {
                scheduleNode = cadenceProperty;
            }

            if (scheduleNode is { } schedule)
            {
                var everyRaw = SyncPlan.EntryText(schedule, RecordFields.Every);

                if (everyRaw.StartsWith("setting/", StringComparison.Ordinal))
                {
                    if (model.ById.TryGetValue(everyRaw, out var setting)
                        && setting.Raw.ValueKind == JsonValueKind.Object
                        && setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
                        && valueNode.TryGetProperty(RecordFields.Default, out var defaultNode)
                        && defaultNode.ValueKind == JsonValueKind.String
                        && ReactionDispatchRenderer.TryParseIsoDuration(defaultNode.GetString() ?? "", out var parsedDefault))
                    {
                        intervalTicks = parsedDefault.Ticks;
                    }
                }
                else if (ReactionDispatchRenderer.TryParseIsoDuration(everyRaw, out var parsedEvery))
                {
                    intervalTicks = parsedEvery.Ticks;
                }

                var rawCron = SyncPlan.EntryText(schedule, RecordFields.Cron);
                cron = rawCron.Length > 0 ? rawCron : null;
                runAtStartup = string.Equals(SyncPlan.EntryText(schedule, RecordFields.At), "startup", StringComparison.Ordinal);

                if (schedule.TryGetProperty(RecordFields.TimeZone, out var tzNode))
                {
                    if (tzNode.ValueKind == JsonValueKind.String)
                    {
                        tzLiteral = tzNode.GetString();
                    }
                    else if (tzNode.ValueKind == JsonValueKind.Object)
                    {
                        var settingRef = SyncPlan.EntryText(tzNode, RecordFields.Setting);

                        if (settingRef.Length > 0
                            && model.ById.TryGetValue(settingRef, out var tzSetting)
                            && !tzSetting.Derived
                            && tzSetting.Type == RecordTypes.Setting
                            && tzSetting.Raw.ValueKind == JsonValueKind.Object
                            && tzSetting.Raw.TryGetProperty(RecordFields.Value, out var tzValue)
                            && tzValue.TryGetProperty(RecordFields.Default, out var tzDefault)
                            && tzDefault.ValueKind == JsonValueKind.String)
                        {
                            tzLiteral = tzDefault.GetString();
                        }
                    }
                }
            }

            if (scheduleNode is null
                && job.Raw.ValueKind == JsonValueKind.Object
                && job.Raw.TryGetProperty("cadence", out var cadenceNode)
                && cadenceNode.ValueKind == JsonValueKind.String
                && cadenceNode.GetString() is { Length: > 0 } cadenceText)
            {
                var cadenceValue = cadenceText.Trim();

                if (ReactionDispatchRenderer.TryParseIsoDuration(cadenceValue, out var parsedCadence))
                {
                    intervalTicks = parsedCadence.Ticks;
                }
                else if (string.Equals(cadenceValue, "startup", StringComparison.OrdinalIgnoreCase))
                {
                    runAtStartup = true;
                }
                else
                {
                    cron = cadenceValue;
                }
            }

            string? leaseName = null;
            long? leaseDurationTicks = null;

            if (job.Raw.ValueKind == JsonValueKind.Object
                && job.Raw.TryGetProperty(RecordFields.Lease, out var lease)
                && lease.ValueKind == JsonValueKind.Object)
            {
                var rawLease = SyncPlan.EntryText(lease, RecordFields.Name);
                leaseName = rawLease.Length > 0 ? rawLease : null;

                if (ReactionDispatchRenderer.TryParseIsoDuration(SyncPlan.EntryText(lease, RecordFields.Duration), out var leaseDuration))
                {
                    leaseDurationTicks = leaseDuration.Ticks;
                }
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            string? primaryCommandType = null;
            string? primaryCommandNs = null;
            var canInstantiate = false;
            var effects = job.Objects(RecordFields.Effects);
            var firstEffect = effects.Count > 0 ? effects[0] : default;
            var runs = SyncPlan.EntryText(firstEffect, RecordFields.Runs);

            if (runs.Length > 0
                && ReactionDispatchRenderer.TryResolveCommand(model, target, job.Id, runs, out var resolvedCmd, out _)
                && resolvedCmd is not null)
            {
                var cmdFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, resolvedCmd.Module);
                var cmdContractsFolder = SyncPlan.ResolveContractsFolder(cmdFolder);
                var declaredCmdNs = SyncPlan.FindDeclaredTypeNamespace(model, cmdFolder, cmdContractsFolder, resolvedCmd.MessageName);
                var cmdHasCode = SyncPlan.HasModuleCode(model, cmdFolder, cmdContractsFolder);
                var bareCommandId = Naming.StripFragment(runs);
                var cmdExists = declaredCmdNs is not null
                    || !cmdHasCode
                    || (model.ById.TryGetValue(bareCommandId, out var cmdRecord)
                        && SyncPlan.UseCaseMessageExists(model, cmdRecord, resolvedCmd.Module, cmdFolder, cmdContractsFolder, resolvedCmd.MessageName, includeGeneratedOnDisk: true));

                if (cmdExists)
                {
                    primaryCommandType = resolvedCmd.MessageName;
                    primaryCommandNs = declaredCmdNs ?? resolvedCmd.InputsNamespace;
                    canInstantiate = resolvedCmd.Inputs.Count == 0
                        && HasParameterlessCommandConstructor(model, target, resolvedCmd);
                }
            }

            var batchSourcePath = Path.Combine(moduleFolder, "Application", "Jobs", folder, $"{folder}BatchSource.cs");
            var batchSourceType = File.Exists(batchSourcePath) ? $"{folder}BatchSource" : null;
            long? errorBackoffTicks = null;

            if (job.Raw.ValueKind == JsonValueKind.Object
                && job.Raw.TryGetProperty(RecordFields.OnFailure, out var jobFailure)
                && jobFailure.ValueKind == JsonValueKind.Object
                && jobFailure.TryGetProperty(RecordFields.Retry, out var jobRetry)
                && jobRetry.ValueKind == JsonValueKind.Object
                && ReactionDispatchRenderer.TryParseIsoDuration(SyncPlan.EntryText(jobRetry, RecordFields.InitialDelay), out var errorBackoff))
            {
                errorBackoffTicks = errorBackoff.Ticks;
            }

            jobs.Add(new ModuleWiringRenderer.RecurringJobEntry(
                job.Id,
                folder,
                jobNs,
                intervalTicks,
                cron,
                tzLiteral,
                runAtStartup,
                leaseName,
                leaseDurationTicks,
                batchSourceType,
                primaryCommandType,
                primaryCommandNs,
                canInstantiate,
                errorBackoffTicks,
                kind));
        }

        return jobs;
    }

    /// <summary>
    ///     Checks via Roslyn whether any C# declaration of a recurring command requires
    ///     constructor parameters or <c>required</c> members; returns true when no C#
    ///     declaration is present on disk or when an accessible parameterless constructor
    ///     exists without required members.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="command">The resolved command descriptor.</param>
    /// <returns>True when <c>new {Command}()</c> is valid; otherwise false.</returns>
    private static bool HasParameterlessCommandConstructor(
        ProjectModel model,
        SyncTarget target,
        ReactionDispatchRenderer.ResolvedCommand command)
    {
        var commandFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, command.Module);
        var searchRoots = new List<string>();

        void AddRoot(string candidate)
        {
            if (candidate.Length > 0 && Directory.Exists(candidate))
            {
                searchRoots.Add(Path.GetFullPath(candidate));
            }
        }

        AddRoot(commandFolder);
        AddRoot(SyncPlan.ResolveContractsFolder(commandFolder));

        var useCache = SyncPlan.CurrentOptions.DeletedPaths is not { Count: > 0 }
            && !SyncPlan.CurrentOptions.BypassSuppression;
        var (cache, snapshot) = GetCommandTypeCache(model, useCache);
        var declarations = new List<CommandTypeDeclaration>();

        if (snapshot.TypesByName.TryGetValue(command.MessageName, out var sourceDeclarations))
        {
            declarations.AddRange(sourceDeclarations);
        }

        var seenDiskFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in searchRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var diskIndex = cache.DiskRoots.GetOrAdd(root, candidate => BuildCommandDiskRootIndex(snapshot, candidate));

            if (!diskIndex.TypesByName.TryGetValue(command.MessageName, out var diskDeclarations))
            {
                continue;
            }

            foreach (var declaration in diskDeclarations)
            {
                if (seenDiskFiles.Add(declaration.FilePath))
                {
                    declarations.Add(declaration);
                }
            }
        }

        var matchingNamespace = declarations
            .Where(item => string.Equals(item.Namespace, command.InputsNamespace, StringComparison.Ordinal))
            .ToList();
        var active = matchingNamespace.Count > 0 ? matchingNamespace : declarations;

        if (active.Count == 0)
        {
            return true;
        }

        var nonGenerated = active.Where(item => !item.IsGenerated).ToList();
        var inspected = nonGenerated.Count > 0 ? nonGenerated : active;

        if (inspected.Any(item => HasRequiredMembers(item.Type)))
        {
            return false;
        }

        var instanceConstructors = inspected
            .SelectMany(item => item.Type.Members.OfType<ConstructorDeclarationSyntax>())
            .Where(ctor => !ctor.Modifiers.Any(modifier => modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.StaticKeyword)))
            .ToList();

        if (instanceConstructors.Count > 0)
        {
            return instanceConstructors.Any(ctor =>
                !ctor.Modifiers.Any(modifier =>
                    modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.PrivateKeyword)
                    || modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.ProtectedKeyword))
                && ctor.ParameterList.Parameters.All(parameter => parameter.Default is not null));
        }

        return inspected.All(item =>
            item.Type.ParameterList is null
            || item.Type.ParameterList.Parameters.All(parameter => parameter.Default is not null));
    }

    /// <summary>The per-model command-type cache and its normalized source-tree snapshot, held across calls unless the active build deleted paths or bypassed suppression.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="useCache">Whether the cache held on the model may be reused.</param>
    /// <returns>The cache and the snapshot built from the model's current source trees.</returns>
    private static (CommandTypeModelCache Cache, CommandTypeSnapshot Snapshot) GetCommandTypeCache(ProjectModel model, bool useCache)
    {
        if (!useCache)
        {
            var fresh = new CommandTypeModelCache();

            return (fresh, EnsureCommandTypeSnapshot(model, fresh));
        }

        var cache = CommandTypeCaches.GetOrCreateValue(model);

        return (cache, EnsureCommandTypeSnapshot(model, cache));
    }

    /// <summary>The normalized source-tree snapshot of one model, rebuilt only when the model takes a new source-tree set or a new count.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="cache">The per-model cache holding the snapshot.</param>
    /// <returns>The snapshot of the model's source trees, with every top-level type indexed by name in one pass.</returns>
    private static CommandTypeSnapshot EnsureCommandTypeSnapshot(ProjectModel model, CommandTypeModelCache cache)
    {
        lock (cache.Gate)
        {
            if (cache.Snapshot is { } held
                && ReferenceEquals(held.SourceTrees, model.SourceTrees)
                && held.SourceTreeCount == model.SourceTrees.Count)
            {
                return held;
            }

            var treeLookup = new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);
            var typesByName = new Dictionary<string, List<CommandTypeDeclaration>>(StringComparer.Ordinal);

            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var normalized = Path.IsPathFullyQualified(file)
                    ? Path.GetFullPath(file)
                    : file.Replace('/', Path.DirectorySeparatorChar);
                treeLookup.TryAdd(normalized, tree);
                CollectCommandTypes(normalized, tree, typesByName);
            }

            var snapshot = new CommandTypeSnapshot(model.SourceTrees, model.SourceTrees.Count, treeLookup, typesByName);
            cache.Snapshot = snapshot;
            cache.DiskRoots.Clear();

            return snapshot;
        }
    }

    /// <summary>Indexes the top-level types of one root's disk files that the model's source trees do not hold, in one walk of the root.</summary>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="root">The normalized full root path.</param>
    /// <returns>The disk types of the root by simple type name.</returns>
    private static CommandDiskRootIndex BuildCommandDiskRootIndex(CommandTypeSnapshot snapshot, string root)
    {
        var typesByName = new Dictionary<string, List<CommandTypeDeclaration>>(StringComparer.Ordinal);

        if (!Directory.Exists(root))
        {
            return new CommandDiskRootIndex(typesByName);
        }

        foreach (var file in SourceTree.Files(root, ".cs"))
        {
            var full = Path.GetFullPath(file);

            if (snapshot.TreeLookup.ContainsKey(full))
            {
                continue;
            }

            var relative = Path.GetRelativePath(root, full);

            if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(full);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            CollectCommandTypes(full, CSharpSyntaxTree.ParseText(text), typesByName);
        }

        return new CommandDiskRootIndex(typesByName);
    }

    /// <summary>Adds every top-level type declaration of one tree to a type-name index.</summary>
    /// <param name="filePath">The normalized path of the declaring file.</param>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <param name="typesByName">The index to add the declarations to.</param>
    private static void CollectCommandTypes(string filePath, SyntaxTree tree, Dictionary<string, List<CommandTypeDeclaration>> typesByName)
    {
        var isGenerated = Path.GetFileName(filePath).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);

        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || declaration.Identifier.ValueText.Length == 0)
            {
                continue;
            }

            var name = declaration.Identifier.ValueText;

            if (!typesByName.TryGetValue(name, out var declarations))
            {
                declarations = [];
                typesByName[name] = declarations;
            }

            declarations.Add(new CommandTypeDeclaration(declaration, NamespaceOfTypeDeclaration(declaration), isGenerated, filePath));
        }
    }

    /// <summary>The dotted namespace enclosing one type declaration, or null when none wraps it.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>The enclosing namespace text, or null.</returns>
    private static string? NamespaceOfTypeDeclaration(TypeDeclarationSyntax declaration)
    {
        var parts = declaration.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .Reverse()
            .Where(name => name.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Whether a type declaration contains any <c>required</c> property or field.</summary>
    /// <param name="declaration">The type declaration syntax to inspect.</param>
    /// <returns>True when any property or field carries the <c>required</c> modifier; otherwise false.</returns>
    private static bool HasRequiredMembers(TypeDeclarationSyntax declaration)
    {
        foreach (var member in declaration.Members)
        {
            if (member is PropertyDeclarationSyntax prop
                && prop.Modifiers.Any(modifier => modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.RequiredKeyword)))
            {
                return true;
            }

            if (member is FieldDeclarationSyntax field
                && field.Modifiers.Any(modifier => modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.RequiredKeyword)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Builds scanned service, options, harvest and refusal-problem registrations for each module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="modules">The ordered module names.</param>
    /// <param name="refusals">The refusal entries keyed by module.</param>
    /// <param name="categories">The refusal categories keyed by refusal code.</param>
    /// <returns>The generated service registrations keyed by module.</returns>
    private static Dictionary<string, ModuleWiringRenderer.GeneratedServices> ReadGeneratedServices(
        ProjectModel model,
        List<string> modules,
        Dictionary<string, IReadOnlyList<RefusalEntry>> refusals,
        Dictionary<string, string> categories)
    {
        var services = modules.ToDictionary(module => module, _ => new List<ModuleWiringRenderer.ServiceRegistration>(), StringComparer.Ordinal);
        var seen = modules.ToDictionary(module => module, _ => new HashSet<(string Interface, string Implementation)>(), StringComparer.Ordinal);
        var options = modules.ToDictionary(module => module, _ => new List<ModuleWiringRenderer.OptionsRegistration>(), StringComparer.Ordinal);
        var harvest = modules.ToDictionary(module => module, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var usings = modules.ToDictionary(module => module, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var ports = model.Code.Elements
            .Where(element => !element.InTests && element.Kind == CodeKind.Port)
            .OrderBy(element => element.Class, StringComparer.Ordinal)
            .ToList();
        var repoFiles = model.Code.DomainTypes
            .Where(domainType => domainType.Name.EndsWith("Repository", StringComparison.Ordinal))
            .GroupBy(domainType => domainType.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(domainType => domainType.File).ToList(), StringComparer.Ordinal);

        void AddUsingFromFile(string? module, string? file)
        {
            if (module is null || string.IsNullOrEmpty(file))
            {
                return;
            }

            if (NamespaceOfFile(model, file) is { Length: > 0 } ns)
            {
                usings[module].Add(ns);
            }
        }

        void AddService(string? module, string face, string implementation, string? faceFile = null, string? implFile = null)
        {
            if (module is null || !seen[module].Add((face, implementation)))
            {
                return;
            }

            services[module].Add(new ModuleWiringRenderer.ServiceRegistration(face, implementation, "Scoped"));
            AddUsingFromFile(module, faceFile);
            AddUsingFromFile(module, implFile);
        }

        foreach (var implementation in model.Code.RepositoryImplementations)
        {
            var implementationModule = ModuleOfFile(implementation.File, modules);
            string? faceFile = null;

            if (repoFiles.TryGetValue(implementation.Interface, out var faceFiles))
            {
                faceFile = faceFiles.FirstOrDefault(file => string.Equals(ModuleOfFile(file, modules), implementationModule, StringComparison.Ordinal))
                    ?? faceFiles.FirstOrDefault();
            }

            AddService(implementationModule, implementation.Interface, implementation.Class, faceFile, implementation.File);
        }

        foreach (var element in model.Code.Elements.Where(entry => !entry.InTests))
        {
            var isAdapter = element.Kind == CodeKind.Adapter
                || (element.Class.EndsWith("Adapter", StringComparison.Ordinal) && element.Class.Length > "Adapter".Length);
            var isReader = element.Class.EndsWith("ReadModelReader", StringComparison.Ordinal)
                && element.Class.Length > "ReadModelReader".Length;
            var isService = element.Kind == CodeKind.DomainService
                || (element.Class.EndsWith("DomainService", StringComparison.Ordinal) && element.Class.Length > "DomainService".Length);

            if (!isAdapter && !isReader && !isService)
            {
                continue;
            }

            if (ModuleOfFile(element.File, modules) is not { } elementModule)
            {
                continue;
            }

            var (isConcrete, baseTypes) = SyncPlan.InspectConcreteService(model, element.File, element.Class);
            if (!isConcrete)
            {
                continue;
            }

            if (isAdapter)
            {
                var portElement = MatchAdapterPortForModule(element, elementModule, ports, baseTypes, modules);
                if (portElement is not null)
                {
                    AddService(elementModule, portElement.Class, element.Class, portElement.File, element.File);
                }
                else
                {
                    AddService(elementModule, element.Class, element.Class, element.File, element.File);
                }
            }
            else if (isReader)
            {
                var readerInterface = baseTypes.FirstOrDefault(name => name == $"I{element.Class}");
                if (readerInterface is not null)
                {
                    var faceCandidates = model.Code.Elements
                        .Where(candidate => !candidate.InTests && candidate.Class == readerInterface)
                        .ToList();
                    var faceFile = faceCandidates.FirstOrDefault(candidate => string.Equals(ModuleOfFile(candidate.File, modules), elementModule, StringComparison.Ordinal))?.File
                        ?? faceCandidates.FirstOrDefault()?.File;
                    AddService(elementModule, readerInterface, element.Class, faceFile, element.File);
                }
                else
                {
                    AddService(elementModule, element.Class, element.Class, element.File, element.File);
                }
            }
            else if (isService)
            {
                AddService(elementModule, element.Class, element.Class, element.File, element.File);
            }
        }

        var allOptions = OptionsClassReader.Read(model);
        var handCoveredSettings = allOptions
            .Where(entry => !entry.File.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .SelectMany(entry => entry.Settings)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var bound in allOptions)
        {
            if (bound.File.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && bound.Class.EndsWith("SettingAccessor", StringComparison.Ordinal)
                && bound.Settings.Count > 0
                && bound.Settings.All(handCoveredSettings.Contains))
            {
                continue;
            }

            if (ModuleOfFile(bound.File, modules) is { } module
                && SyncPlan.IsOptionsActivatable(model, bound.File, bound.Class)
                && options[module].All(entry => entry.OptionsName != bound.Class))
            {
                options[module].Add(new ModuleWiringRenderer.OptionsRegistration(bound.Class, bound.SectionName));
                AddUsingFromFile(module, bound.File);
            }
        }

        foreach (var method in model.Code.AggregateMethods.Where(entry => entry.Events.Count > 0))
        {
            if (ModuleOfFile(method.File, modules) is { } module)
            {
                harvest[module].Add(method.Aggregate);
                AddUsingFromFile(module, method.File);
            }
        }

        var byModule = new Dictionary<string, ModuleWiringRenderer.GeneratedServices>(StringComparer.Ordinal);

        foreach (var module in modules)
        {
            var problems = new List<ModuleWiringRenderer.RefusalProblemEntry>();

            if (refusals.TryGetValue(module, out var entries))
            {
                foreach (var entry in entries)
                {
                    var status = entry.Status ?? (categories.TryGetValue(entry.Code, out var cat) ? CategoryStatusOf(cat) : null);

                    if (status is { } resolvedStatus)
                    {
                        problems.Add(new ModuleWiringRenderer.RefusalProblemEntry(entry.Code, resolvedStatus, entry.Meaning, entry.Module));
                    }
                }
            }

            var ambiguousInterfaces = services[module]
                .GroupBy(entry => entry.InterfaceName, StringComparer.Ordinal)
                .Where(group => group.Select(entry => entry.ImplementationName).Distinct(StringComparer.Ordinal).Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.Ordinal);
            var resolvedServices = ambiguousInterfaces.Count == 0
                ? services[module]
                : services[module].Where(entry => !ambiguousInterfaces.Contains(entry.InterfaceName)).ToList();

            byModule[module] = new ModuleWiringRenderer.GeneratedServices(
                resolvedServices,
                options[module],
                [.. harvest[module].OrderBy(name => name, StringComparer.Ordinal).Select(name => new ModuleWiringRenderer.OutboxHarvestEntry(name))],
                problems,
                [.. usings[module].OrderBy(ns => ns, StringComparer.Ordinal)]);
        }

        return byModule;
    }

    /// <summary>Matches an adapter to the port interface it implements, preferring a port declared inside the adapter module own folder over a same-named port declared in another module.</summary>
    /// <param name="adapter">The concrete adapter element.</param>
    /// <param name="module">The record module owning the adapter.</param>
    /// <param name="ports">Every port element outside tests, in class name order.</param>
    /// <param name="baseTypes">The simple type names in the adapter declared base list.</param>
    /// <param name="modules">The modules that render a wiring file.</param>
    /// <returns>The matched port element, or null when the adapter implements no known port interface.</returns>
    private static MarkedElement? MatchAdapterPortForModule(
        MarkedElement adapter,
        string module,
        IReadOnlyList<MarkedElement> ports,
        HashSet<string> baseTypes,
        List<string> modules)
    {
        var marks = adapter.Marks.Select(mark => mark.RecordId).ToHashSet(StringComparer.Ordinal);

        MarkedElement? Pick(Func<MarkedElement, bool> predicate) =>
            ports.FirstOrDefault(candidate => predicate(candidate)
                && string.Equals(ModuleOfFile(candidate.File, modules), module, StringComparison.Ordinal))
            ?? ports.FirstOrDefault(predicate);

        if (baseTypes.Count > 0)
        {
            return Pick(candidate => baseTypes.Contains(candidate.Class)
                    && candidate.Marks.Any(mark => marks.Contains(mark.RecordId)))
                ?? Pick(candidate => baseTypes.Contains(candidate.Class));
        }

        return Pick(candidate => candidate.Marks.Any(mark => marks.Contains(mark.RecordId)));
    }

    /// <summary>Reads refusal categories by refusal code from all <c>refusals.yaml</c> files in the project.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The refusal categories keyed by refusal code.</returns>
    private static Dictionary<string, string> ReadRefusalCategories(ProjectModel model)
    {
        var categories = new Dictionary<string, string>(StringComparer.Ordinal);
        var modulesDir = Path.Combine(model.Config.BehaviorDocs, "modules");

        if (!Directory.Exists(modulesDir))
        {
            return categories;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(modulesDir, "refusals.yaml", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return categories;
        }

        foreach (var file in files)
        {
            JsonText root;

            try
            {
                root = YamlText.Parse(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
            {
                continue;
            }

            if (root.Kind != JsonKind.Object
                || !root.TryGetProperty(RecordFields.Refusals, out var list)
                || list.Kind != JsonKind.Array)
            {
                continue;
            }

            foreach (var item in list.Items)
            {
                var id = item.TryGetProperty(RecordFields.Id, out var idNode) ? idNode.GetString() : null;
                var category = item.TryGetProperty(RecordFields.Category, out var catNode) ? catNode.GetString() : null;

                if (id is { Length: > 0 } && category is { Length: > 0 }
                    && Identifiers.TrySplit(id, out _, out var home, out var name)
                    && home is { Length: > 0 }
                    && name.Length > 0)
                {
                    categories.TryAdd($"{home}.{name}", category);
                }
            }
        }

        return categories;
    }

    /// <summary>Maps a LiteSpec refusal category to its standard HTTP status code.</summary>
    /// <param name="category">The refusal category from <c>refusals.yaml</c>.</param>
    /// <returns>The HTTP status code, or null when unrecognized.</returns>
    private static int? CategoryStatusOf(string category) => category switch
    {
        "not-found" => 404,
        "conflict" => 409,
        "forbidden" => 403,
        "invalid-input" => 400,
        "precondition" => 422,
        "gone" => 410,
        "rate-limited" => 429,
        "unavailable" => 503,
        _ => null,
    };

    /// <summary>Resolves the namespace declaring <c>{Module}RefusalCodes</c> when present in sync config or on disk.</summary>
    /// <param name="refusalTarget">The configured <c>refusal-codes</c> sync target, if any.</param>
    /// <param name="fallbackTarget">The active <c>outbox-wiring</c> sync target.</param>
    /// <param name="moduleFolder">The module project folder on disk.</param>
    /// <param name="moduleName">The PascalCase module name.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <returns>The namespace declaring <c>{Module}RefusalCodes</c>, or null when none exists.</returns>
    private static string? ResolveRefusalCodesNamespace(
        SyncTarget? refusalTarget,
        SyncTarget fallbackTarget,
        string moduleFolder,
        string moduleName,
        string module)
    {
        if (refusalTarget is not null)
        {
            return SyncNaming.ResolveModule(refusalTarget.Namespace, module);
        }

        var legacyFile = Path.Combine(moduleFolder, $"{moduleName}RefusalCodes.cs");
        var generatedFile = Path.Combine(moduleFolder, $"{moduleName}RefusalCodes.generated.cs");
        var refusalCodesFile = Path.Combine(moduleFolder, "Application", "Refusals", $"{moduleName}RefusalCodes.generated.cs");

        if (File.Exists(legacyFile) || File.Exists(generatedFile) || File.Exists(refusalCodesFile))
        {
            return SyncNaming.ResolveModule(fallbackTarget.Namespace, module);
        }

        return null;
    }

    /// <summary>Finds a <c>messageId</c> or <c>eventId</c> property on the domain event suitable for preserving outbox/integration message identity.</summary>
    /// <param name="fields">The domain event fields.</param>
    /// <returns>The PascalCase property name and whether it is a typed identifier exposing <c>.Value</c>.</returns>
    private static (string? PropertyName, bool IsTypedId) FindMessageIdField(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        foreach (var candidateName in new[] { "messageId", "eventId" })
        {
            var matched = fields.FirstOrDefault(field => string.Equals(field.Name, candidateName, StringComparison.OrdinalIgnoreCase));

            if (matched is null)
            {
                continue;
            }

            if (string.Equals(matched.CSharpType, "Guid", StringComparison.Ordinal))
            {
                return (SyncNaming.SanitizeConstName(matched.Name), false);
            }

            if (matched.CSharpType.EndsWith("Id", StringComparison.Ordinal) && !matched.CSharpType.EndsWith('?'))
            {
                return (SyncNaming.SanitizeConstName(matched.Name), true);
            }
        }

        return (null, false);
    }

    /// <summary>Finds an <c>occurredAt</c> or <c>occurredOn</c> <c>DateTimeOffset</c> property on the domain event.</summary>
    /// <param name="fields">The domain event fields.</param>
    /// <returns>The PascalCase property name, or null when absent.</returns>
    private static string? FindOccurredAtField(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        foreach (var candidateName in new[] { "occurredAt", "occurredOn" })
        {
            var matched = fields.FirstOrDefault(field =>
                string.Equals(field.Name, candidateName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(field.CSharpType, "DateTimeOffset", StringComparison.Ordinal));

            if (matched is not null)
            {
                return SyncNaming.SanitizeConstName(matched.Name);
            }
        }

        return null;
    }

    /// <summary>Resolves the owning module of a domain-event record from its declared module or its aggregate record, returning null when module-less.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="domainEvent">The domain-event record.</param>
    /// <param name="aggregateHome">The aggregate name segment from the domain-event identifier.</param>
    /// <returns>The owning module name, or null when unplaced.</returns>
    private static string? ResolveDomainEventModule(ProjectModel model, Record domainEvent, string aggregateHome)
    {
        if (domainEvent.Module is { Length: > 0 } declared)
        {
            return declared;
        }

        return model.Records
            .Where(candidate => candidate.Type == RecordTypes.Aggregate
                && !candidate.Derived
                && Identifiers.TrySplit(candidate.Id, out _, out var aggHome, out var aggName)
                && string.Equals(aggName, aggregateHome, StringComparison.Ordinal)
                && (candidate.Module is { Length: > 0 } || aggHome is { Length: > 0 }))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .Select(candidate => candidate.Module is { Length: > 0 } mod
                ? mod
                : Identifiers.TrySplit(candidate.Id, out _, out var aggHome, out _) ? aggHome : null)
            .FirstOrDefault();
    }

    /// <summary>Extracts the simple type name of an aggregate reference, stripping any namespace prefix.</summary>
    /// <param name="aggregateName">The simple or namespace-qualified aggregate type name.</param>
    /// <returns>The unqualified aggregate type name.</returns>
    private static string SimpleAggregateNameOf(string aggregateName)
    {
        var dot = aggregateName.LastIndexOf('.');
        return dot >= 0 ? aggregateName[(dot + 1)..] : aggregateName;
    }

    /// <summary>Reads the field names of a <c>module-event</c> record in declaration order.</summary>
    /// <param name="record">The <c>module-event</c> record.</param>
    /// <returns>The declared field names.</returns>
    private static List<string> ContractModuleFieldNamesOf(Record record)
    {
        var names = new List<string>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Fields, out var entries)
            || entries.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } fieldName)
            {
                names.Add(fieldName);
            }
            else if (entry.ValueKind == JsonValueKind.Object && SyncPlan.EntryText(entry, RecordFields.Name) is { Length: > 0 } typedName)
            {
                names.Add(typedName);
            }
        }

        return names;
    }

    /// <summary>Returns the event name segment of one domain event type name without its aggregate prefix or <c>DomainEvent</c> suffix.</summary>
    /// <param name="domainEventType">The domain event C# type name.</param>
    /// <param name="aggregate">The aggregate name in kebab-case.</param>
    /// <returns>The event name segment.</returns>
    private static string NameSegmentOf(string domainEventType, string aggregate)
    {
        var prefix = SyncNaming.ModulePascal(aggregate);
        var tail = domainEventType.StartsWith(prefix, StringComparison.Ordinal) ? domainEventType[prefix.Length..] : domainEventType;

        return tail.EndsWith("DomainEvent", StringComparison.Ordinal) ? tail[..^"DomainEvent".Length] : tail;
    }

    /// <summary>Whether two field names match by exact text or PascalCase equivalence.</summary>
    /// <param name="left">The first field name.</param>
    /// <param name="right">The second field name.</param>
    /// <returns>True when the field names match.</returns>
    private static bool SameField(string left, string right) =>
        string.Equals(left, right, StringComparison.Ordinal)
        || string.Equals(Naming.Pascal(left), Naming.Pascal(right), StringComparison.Ordinal);

    /// <summary>Reads the first declared namespace from a C# source file.</summary>
    /// <param name="model">The built project model holding cached syntax trees.</param>
    /// <param name="file">The full path of the C# file.</param>
    /// <returns>The first declared namespace name, or null.</returns>
    private static string? NamespaceOfFile(ProjectModel model, string file)
    {
        if (!model.SourceTrees.TryGetValue(file, out var tree))
        {
            if (!File.Exists(file))
            {
                return null;
            }

            try
            {
                tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        return tree.GetRoot()
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .FirstOrDefault();
    }

    /// <summary>Resolves the module owning one source file from its <c>Modules</c> path segment.</summary>
    /// <param name="file">The full path of the source file.</param>
    /// <param name="modules">The candidate module names.</param>
    /// <returns>The owning module name, or null.</returns>
    private static string? ModuleOfFile(string file, List<string> modules)
    {
        var parts = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var index = 0; index + 1 < parts.Length; index++)
        {
            if (!parts[index].Equals("Modules", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var folder = parts[index + 1];
            var stem = folder[(folder.LastIndexOf('.') + 1)..];

            return modules.FirstOrDefault(module => string.Equals(SyncNaming.ModulePascal(module), stem, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }
}

/// <summary>The outbox wiring part of the sync plan: collects generated event translators and module outbox/LiteBus wiring classes.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated event translators and module LiteBus/outbox wiring files.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>outbox-wiring</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    static partial void CollectOutboxWiring(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        OutboxWiringRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402

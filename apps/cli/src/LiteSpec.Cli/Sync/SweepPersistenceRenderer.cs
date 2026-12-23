using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Generates declarative bounded sweep artifacts from <c>sweep:</c> blocks on command use cases:
///     for <c>mode: dispatch</c>, emits the selection port interface (<c>Ports/{Port}/I{Port}.generated.cs</c>),
///     the Marten selection reader (<c>Infrastructure/Persistence/{Plural}/Marten{Port}.generated.cs</c> when
///     <c>selection.kind</c> is <c>retention-cutoff</c> or <c>deadline</c>), and the isolated-scope dispatch
///     command handler (<c>Application/UseCases/{Plural}/{UseCase}/{UseCase}CommandHandler.generated.cs</c>).
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1600, SA1611, SA1615, SA1618
internal static class SweepPersistenceRenderer
{
    private static readonly Regex IsoDurationRegex = new(
        @"^P(?:(?<years>\d+)Y)?(?:(?<months>\d+)M)?(?:(?<days>\d+)D)?(?:T(?:(?<hours>\d+)H)?(?:(?<minutes>\d+)M)?(?:(?<seconds>\d+)S)?)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Parsed <c>sweep:</c> metadata from a command use-case record.</summary>
    internal sealed record SweepSpec(
        string RecordId,
        string Module,
        string UseCaseName,
        string Mode,
        string AggregateId,
        string AggregateName,
        string AggregatePascal,
        string AggregatePlural,
        string Summary,
        string? LimitInput,
        string? DispatchesUseCaseId,
        string? TargetInput,
        bool ContinueOnRefusal,
        string? ResultCountOutput,
        string? HasMoreWorkOutput,
        string? ListMethod,
        string? ActMethod,
        string SelectionKind,
        string? TimestampField,
        string? Window,
        string? ExcludeErasedField,
        string? ExcludeHoldField,
        string? OrderBy,
        string PortStem,
        string ReaderMethod,
        string? Where = null,
        int? BatchSize = null,
        IReadOnlyList<RecurringJobsRenderer.JobDefaultValue>? Defaults = null);

    /// <summary>Service registration emitted for a generated Marten sweep selection reader.</summary>
    internal sealed record SweepServiceEntry(
        string Module,
        string InterfaceName,
        string InterfaceNamespace,
        string ImplementationName,
        string ImplementationNamespace);

    /// <summary>Attempts to read a <c>sweep:</c> block from a command use-case record.</summary>
    internal static SweepSpec? TryParse(Record record, ProjectModel model)
    {
        if (record.Derived
            || record.Type != RecordTypes.UseCase
            || !string.Equals(record.Field(RecordFields.Kind), "command", StringComparison.Ordinal)
            || !record.Raw.TryGetProperty(RecordFields.Sweep, out var sweep)
            || sweep.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!Identifiers.TrySplit(record.Id, out _, out var home, out var useCaseName) || useCaseName.Length == 0)
        {
            return null;
        }

        var mode = JsonText(sweep, "mode");
        var aggregateId = JsonText(sweep, "aggregate");
        if (mode is not ("dispatch" or "inline")
            || string.IsNullOrWhiteSpace(aggregateId)
            || !Identifiers.TrySplit(aggregateId, out _, out var aggHome, out var aggregateName)
            || aggregateName.Length == 0)
        {
            return null;
        }

        var module = record.Module
            ?? RecordPlacement.ModuleOf(record.File, model.Config)
            ?? home
            ?? aggHome
            ?? aggregateName;
        var aggregatePascal = SyncNaming.ModulePascal(aggregateName);
        var aggregatePlural = Naming.PluralPascal(aggregateName);

        var selectionKind = "retention-cutoff";
        string? timestampField = null;
        string? window = null;
        string? excludeErasedField = null;
        string? excludeHoldField = null;
        string? orderBy = null;
        string? customPort = null;
        string? customMethod = null;
        string? where = null;
        int? selectionBatchSize = null;

        if (sweep.TryGetProperty("selection", out var sel) && sel.ValueKind == JsonValueKind.Object)
        {
            selectionKind = JsonText(sel, "kind") ?? "retention-cutoff";
            timestampField = JsonText(sel, "timestampField");
            window = JsonText(sel, "window");
            excludeErasedField = JsonText(sel, "excludeErasedField");
            excludeHoldField = JsonText(sel, "excludeHoldField");
            orderBy = JsonText(sel, "orderBy");
            customPort = JsonText(sel, "port");
            customMethod = JsonText(sel, "method");
            where = JsonText(sel, "where");

            if (sel.TryGetProperty("batchSize", out var batchNode)
                && batchNode.ValueKind == JsonValueKind.Number
                && batchNode.TryGetInt32(out var parsedBatch)
                && parsedBatch > 0)
            {
                selectionBatchSize = parsedBatch;
            }
        }

        List<RecurringJobsRenderer.JobDefaultValue> sweepDefaults = [];

        if (sweep.TryGetProperty(RecordFields.Defaults, out var sweepDefaultsNode)
            || (record.Raw.ValueKind == JsonValueKind.Object
                && record.Raw.TryGetProperty(RecordFields.Defaults, out sweepDefaultsNode)))
        {
            RecurringJobsRenderer.TryReadDefaults(sweepDefaultsNode, record.Id, out sweepDefaults, out _);
        }

        var portStem = NormalizePortStem(customPort, aggregatePascal, useCaseName);
        var readerMethod = string.IsNullOrWhiteSpace(customMethod) ? "ListDueAsync" : customMethod!;

        return new SweepSpec(
            record.Id,
            module,
            useCaseName,
            mode,
            aggregateId,
            aggregateName,
            aggregatePascal,
            aggregatePlural,
            record.Field(RecordFields.Summary) ?? record.Title,
            JsonText(sweep, "limitInput"),
            JsonText(sweep, "dispatches"),
            JsonText(sweep, "targetInput"),
            !sweep.TryGetProperty("continueOnRefusal", out var cont) || cont.ValueKind != JsonValueKind.False,
            JsonText(sweep, "resultCountOutput"),
            JsonText(sweep, "hasMoreWorkOutput"),
            JsonText(sweep, "listMethod"),
            JsonText(sweep, "act"),
            selectionKind,
            timestampField,
            window,
            excludeErasedField,
            excludeHoldField,
            orderBy,
            portStem,
            readerMethod,
            where,
            selectionBatchSize,
            sweepDefaults);
    }

    /// <summary>Returns true when a command use case declares a <c>sweep.mode: dispatch</c> block.</summary>
    internal static bool IsDispatchSweep(Record record, ProjectModel model) =>
        TryParse(record, model) is { Mode: "dispatch" };

    /// <summary>Collects all generated <c>sweep-persistence</c> files for <c>mode: dispatch</c> commands.</summary>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var spec = TryParse(record, model);
            if (spec is null || spec.Mode != "dispatch")
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(spec.Module))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(spec.DispatchesUseCaseId)
                || !model.ById.TryGetValue(spec.DispatchesUseCaseId, out var targetUseCase)
                || !Identifiers.TrySplit(spec.DispatchesUseCaseId, out _, out _, out var targetUseCaseName))
            {
                errors.Add($"Sweep use case '{spec.RecordId}' dispatches '{spec.DispatchesUseCaseId ?? "(none)"}', which does not exist in the model.");
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, spec.Module);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, spec.Module);
            var productRoot = moduleNamespace.Split('.')[0];
            var useCasePascal = SyncNaming.ModulePascal(spec.UseCaseName);
            var targetUseCasePascal = SyncNaming.ModulePascal(targetUseCaseName);
            var idType = $"{spec.AggregatePascal}Id";
            var idNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, idType)
                ?? ResolveIdNamespace(model, moduleNamespace, spec.Module, spec.AggregatePlural);
            var portInterface = $"I{spec.PortStem}";
            var portNamespace = $"{moduleNamespace}.Ports.{spec.PortStem}";
            var readerClass = persistence.IsEfCore ? $"EfCore{spec.PortStem}" : $"Marten{spec.PortStem}";
            var readerNamespace = $"{moduleNamespace}.Infrastructure.Persistence.{spec.AggregatePlural}";

            var portPath = Path.Combine(moduleFolder, "Ports", spec.PortStem, $"{portInterface}.generated.cs");
            files.Add(new SyncPlan.SyncedFile(portPath, RenderPort(spec, portInterface, portNamespace, idType, idNamespace)));

            if (record.Raw.ValueKind == JsonValueKind.Object
                && (record.Raw.TryGetProperty(RecordFields.Defaults, out var recordDefaultsNode) && !RecurringJobsRenderer.TryReadDefaults(recordDefaultsNode, spec.RecordId, out _, out var defaultsError)))
            {
                errors.Add(defaultsError!);
                continue;
            }

            string? wherePredicate = null;

            if (!string.IsNullOrWhiteSpace(spec.Where))
            {
                wherePredicate = RecurringJobsRenderer.TranslateWherePredicate(spec.Where, "candidate", "cutoff", out var whereError);

                if (wherePredicate is null)
                {
                    errors.Add($"Sweep use case '{spec.RecordId}' selection where is refused: {whereError}.");
                    continue;
                }
            }

            var generatesReader = spec.SelectionKind is "retention-cutoff" or "deadline"
                || (wherePredicate is not null && spec.SelectionKind != "custom-reader");

            if (generatesReader)
            {
                if (wherePredicate is null && string.IsNullOrWhiteSpace(spec.TimestampField))
                {
                    errors.Add($"Sweep use case '{spec.RecordId}' selection kind '{spec.SelectionKind}' requires 'timestampField'.");
                    continue;
                }

                if (persistence.IsEfCore && wherePredicate is null && FirstUnmappedSweepField(model, spec) is { } unmappedField)
                {
                    errors.Add($"Sweep use case '{spec.RecordId}' selection field '{unmappedField}' is not a mapped column of aggregate '{spec.AggregateId}': EF Core hybrid aggregates map only Id, State, the tenant key, and declared indexes fields, so the generated EF Core sweep '{readerClass}' would fail EF translation at runtime. Declare an index covering '{unmappedField}' on the aggregate record or choose a mapped field.");
                    continue;
                }

                var readerPath = Path.Combine(moduleFolder, "Infrastructure", "Persistence", spec.AggregatePlural, $"{readerClass}.generated.cs");
                files.Add(new SyncPlan.SyncedFile(
                    readerPath,
                    persistence.IsEfCore
                        ? RenderEfCoreReader(spec, wherePredicate, readerClass, readerNamespace, portInterface, portNamespace, moduleNamespace, idType, idNamespace, productRoot, model)
                        : RenderMartenReader(spec, wherePredicate, readerClass, readerNamespace, portInterface, portNamespace, moduleNamespace, idType, idNamespace)));
            }

            var handlerSegment = SegmentOfUseCase(record, spec.AggregatePlural);
            var handlerFolder = Path.Combine(moduleFolder, "Application", "UseCases", handlerSegment, useCasePascal);
            var handlerPath = Path.Combine(handlerFolder, $"{useCasePascal}CommandHandler.generated.cs");
            var handlerNamespace = $"{moduleNamespace}.Application.UseCases.{handlerSegment}.{useCasePascal}";
            var commandNamespace = $"{handlerNamespace}.Inputs";
            var resultNamespace = $"{handlerNamespace}.Outputs";
            var targetAggregatePlural = spec.AggregatePlural;
            var targetWrites = targetUseCase.Ids(RecordFields.Writes);
            if (targetWrites.Count > 0
                && targetWrites[0] is { Length: > 0 } targetWrite
                && Identifiers.TrySplit(targetWrite, out _, out _, out var targetAggName))
            {
                targetAggregatePlural = Naming.PluralPascal(targetAggName);
            }

            var targetSegment = SegmentOfUseCase(targetUseCase, targetAggregatePlural);
            var targetCommandNamespace = $"{moduleNamespace}.Application.UseCases.{targetSegment}.{targetUseCasePascal}.Inputs";
            var targetCommandType = $"{targetUseCasePascal}Command";
            var outputs = record.Objects(RecordFields.Outputs).Select(o => JsonText(o, "name") ?? "").Where(n => n.Length > 0).ToList();
            ReactionDispatchRenderer.ResolvedCommand? resolvedTarget = null;
            ReactionDispatchRenderer.TryResolveCommand(model, target, spec.RecordId, spec.DispatchesUseCaseId!, out resolvedTarget, out _);

            var useHandledClock = PlatformTypeLocator.UseHandledClockOf(model);

            files.Add(new SyncPlan.SyncedFile(
                handlerPath,
                RenderDispatchHandler(
                    model.Config,
                    spec,
                    productRoot,
                    useCasePascal,
                    handlerNamespace,
                    commandNamespace,
                    resultNamespace,
                    targetCommandType,
                    targetCommandNamespace,
                    portInterface,
                    portNamespace,
                    outputs,
                    resolvedTarget,
                    useHandledClock)));
        }
    }

    /// <summary>Returns scoped service registrations for every generated sweep selection reader in the given modules.</summary>
    internal static IReadOnlyList<SweepServiceEntry> ServiceEntries(ProjectModel model, SyncTarget target, IReadOnlyCollection<string> modules)
    {
        var persistence = PersistenceResolution.Resolve(model, target);
        var entries = new List<SweepServiceEntry>();
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var spec = TryParse(record, model);
            if (spec is null || spec.Mode != "dispatch"
                || (spec.SelectionKind is not ("retention-cutoff" or "deadline")
                    && (string.IsNullOrWhiteSpace(spec.Where) || spec.SelectionKind == "custom-reader")))
            {
                continue;
            }

            if (!modules.Contains(spec.Module, StringComparer.Ordinal))
            {
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, spec.Module);
            entries.Add(new SweepServiceEntry(
                spec.Module,
                $"I{spec.PortStem}",
                $"{moduleNamespace}.Ports.{spec.PortStem}",
                persistence.IsEfCore ? $"EfCore{spec.PortStem}" : $"Marten{spec.PortStem}",
                $"{moduleNamespace}.Infrastructure.Persistence.{spec.AggregatePlural}"));
        }

        return entries;
    }

    private static string RenderPort(SweepSpec spec, string interfaceName, string @namespace, string idType, string idNamespace)
    {
        var lines = new List<string>
        {
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.",
            "// <auto-generated/>",
            "#nullable enable",
            "",
            $"using {idNamespace};",
            "using System;",
            "using System.Collections.Generic;",
            "using System.Threading;",
            "using System.Threading.Tasks;",
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>Selects {spec.AggregatePascal} identities eligible for {spec.RecordId}.</summary>",
            $"/// <implements>{spec.RecordId}#sweep-selection</implements>",
            $"internal interface {interfaceName}",
            "{",
            $"    /// <summary>Lists up to <paramref name=\"limit\"/> due {spec.AggregatePascal} identities at or before <paramref name=\"cutoff\"/>.</summary>",
            "    /// <param name=\"cutoff\">The inclusive cutoff instant for selection.</param>",
            "    /// <param name=\"limit\">The maximum number of identities to return.</param>",
            "    /// <param name=\"cancellationToken\">Cancels the query.</param>",
            $"    /// <returns>The due {spec.AggregatePascal} identities.</returns>",
            $"    Task<IReadOnlyList<{idType}>> {spec.ReaderMethod}(",
            "        DateTimeOffset cutoff,",
            "        int limit,",
            "        CancellationToken cancellationToken = default);",
            "}",
            "",
        };
        return string.Join('\n', lines);
    }

    /// <summary>Builds the timestamp-cutoff predicate of one sweep selection from its kind, timestamp field, and exclusion fields.</summary>
    /// <param name="spec">The parsed sweep specification.</param>
    /// <returns>The predicate text over <c>candidate</c> and <c>cutoff</c>.</returns>
    private static string SelectionPredicate(SweepSpec spec)
    {
        var tsProp = SyncNaming.Pascal(spec.TimestampField!);
        var clauses = new List<string>
        {
            spec.SelectionKind == "deadline"
                ? $"candidate.{tsProp} <= cutoff"
                : $"candidate.{tsProp} < cutoff",
        };
        if (!string.IsNullOrWhiteSpace(spec.ExcludeErasedField))
        {
            clauses.Add($"candidate.{SyncNaming.Pascal(spec.ExcludeErasedField)} == null");
        }

        if (!string.IsNullOrWhiteSpace(spec.ExcludeHoldField))
        {
            clauses.Add($"!candidate.{SyncNaming.Pascal(spec.ExcludeHoldField)}");
        }

        return string.Join("\n                && ", clauses);
    }

    private static string RenderMartenReader(
        SweepSpec spec,
        string? wherePredicate,
        string className,
        string @namespace,
        string interfaceName,
        string interfaceNamespace,
        string moduleNamespace,
        string idType,
        string idNamespace)
    {
        var predicate = wherePredicate ?? SelectionPredicate(spec);
        var orderProp = !string.IsNullOrWhiteSpace(spec.OrderBy)
            ? SyncNaming.Pascal(spec.OrderBy)
            : !string.IsNullOrWhiteSpace(spec.TimestampField)
                ? SyncNaming.Pascal(spec.TimestampField)
                : "Id";
        var lines = new List<string>
        {
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.",
            "// <auto-generated/>",
            "#nullable enable",
            "",
            "using Marten;",
            $"using {idNamespace};",
            $"using {moduleNamespace}.Domain.{spec.AggregatePlural};",
            $"using {interfaceNamespace};",
            "using System;",
            "using System.Collections.Generic;",
            "using System.Linq;",
            "using System.Threading;",
            "using System.Threading.Tasks;",
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>Marten selection reader for {spec.RecordId}.</summary>",
            $"/// <implements>{spec.RecordId}#sweep-selection</implements>",
            $"internal sealed class {className} : {interfaceName}",
            "{",
            "    private readonly IQuerySession _session;",
            "",
            $"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>",
            "    /// <param name=\"session\">The Marten query session.</param>",
            $"    public {className}(IQuerySession session)",
            "    {",
            "        _session = session ?? throw new ArgumentNullException(nameof(session));",
            "    }",
            "",
            "    /// <inheritdoc />",
            $"    public async Task<IReadOnlyList<{idType}>> {spec.ReaderMethod}(",
            "        DateTimeOffset cutoff,",
            "        int limit,",
            "        CancellationToken cancellationToken = default)",
            "    {",
            "        if (limit <= 0)",
            "        {",
            "            return [];",
            "        }",
            "",
            $"        var ids = await _session.Query<{spec.AggregatePascal}>()",
            "            .Where(candidate =>",
            $"                {predicate})",
            $"            .OrderBy(candidate => candidate.{orderProp})",
            "            .Take(limit)",
            "            .Select(candidate => candidate.Id)",
            "            .ToListAsync(cancellationToken)",
            "            .ConfigureAwait(false);",
            "",
            "        return ids;",
            "    }",
            "}",
            "",
        };
        return string.Join('\n', lines);
    }

    /// <summary>Renders the EF Core selection reader: the read context query over the aggregate set with the cutoff, exclusion, and ordering predicates, the bounded take, and the identity projection.</summary>
    private static string RenderEfCoreReader(
        SweepSpec spec,
        string? wherePredicate,
        string className,
        string @namespace,
        string interfaceName,
        string interfaceNamespace,
        string moduleNamespace,
        string idType,
        string idNamespace,
        string productRoot,
        ProjectModel model)
    {
        var (readContextNamespace, useQueryMethod, _, _, _) = PlatformTypeLocator.InspectReadDbContext(
            model,
            productRoot + ".Platform.Persistence");
        var sourceMethod = useQueryMethod ? "Query" : "Set";
        var predicate = wherePredicate ?? SelectionPredicate(spec);
        var orderProp = !string.IsNullOrWhiteSpace(spec.OrderBy)
            ? SyncNaming.Pascal(spec.OrderBy)
            : !string.IsNullOrWhiteSpace(spec.TimestampField)
                ? SyncNaming.Pascal(spec.TimestampField)
                : "Id";
        var lines = new List<string>
        {
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.",
            "// <auto-generated/>",
            "#nullable enable",
            "",
            "using Microsoft.EntityFrameworkCore;",
            $"using {idNamespace};",
            $"using {moduleNamespace}.Domain.{spec.AggregatePlural};",
            $"using {interfaceNamespace};",
            $"using {readContextNamespace};",
            "using System;",
            "using System.Collections.Generic;",
            "using System.Linq;",
            "using System.Threading;",
            "using System.Threading.Tasks;",
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>EF Core selection reader for {spec.RecordId}.</summary>",
            $"/// <implements>{spec.RecordId}#sweep-selection</implements>",
            $"internal sealed class {className} : {interfaceName}",
            "{",
            "    private readonly IReadDbContext _readContext;",
            "",
            $"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>",
            "    /// <param name=\"readContext\">The EF Core read context.</param>",
            $"    public {className}(IReadDbContext readContext)",
            "    {",
            "        _readContext = readContext ?? throw new ArgumentNullException(nameof(readContext));",
            "    }",
            "",
            "    /// <inheritdoc />",
            $"    public async Task<IReadOnlyList<{idType}>> {spec.ReaderMethod}(",
            "        DateTimeOffset cutoff,",
            "        int limit,",
            "        CancellationToken cancellationToken = default)",
            "    {",
            "        if (limit <= 0)",
            "        {",
            "            return [];",
            "        }",
            "",
            $"        var ids = await _readContext.{sourceMethod}<{spec.AggregatePascal}>().AsNoTracking()",
            "            .Where(candidate =>",
            $"                {predicate})",
            $"            .OrderBy(candidate => candidate.{orderProp})",
            "            .Take(limit)",
            "            .Select(candidate => candidate.Id)",
            "            .ToListAsync(cancellationToken)",
            "            .ConfigureAwait(false);",
            "",
            "        return ids;",
            "    }",
            "}",
            "",
        };
        return string.Join('\n', lines);
    }

    /// <summary>Returns the first sweep selection field that is not a mapped column of the sweep aggregate, or null when every required field is mapped.</summary>
    private static string? FirstUnmappedSweepField(ProjectModel model, SweepSpec spec)
    {
        var mapped = MappedColumnsOf(model, spec);
        var required = new List<string>();
        foreach (var field in new[] { spec.TimestampField, spec.OrderBy, spec.ExcludeErasedField, spec.ExcludeHoldField })
        {
            if (!string.IsNullOrWhiteSpace(field) && !required.Contains(field, StringComparer.Ordinal))
            {
                required.Add(field);
            }
        }

        foreach (var field in required)
        {
            if (!mapped.Contains(SyncNaming.Pascal(field)))
            {
                return field;
            }
        }

        return null;
    }

    /// <summary>Returns the PascalCase mapped column names of a hybrid EF Core aggregate: its identity, state, and tenant key, plus every field a declared index covers.</summary>
    private static HashSet<string> MappedColumnsOf(ProjectModel model, SweepSpec spec)
    {
        var mapped = new HashSet<string>(StringComparer.Ordinal) { "Id", "State", "TenantId" };
        if (SyncNaming.TenantIdentifierNameOf(model.Config.TenancyTenantTerm) is { } configuredTenant)
        {
            mapped.Add(configuredTenant);
        }
        if (model.ById.TryGetValue(spec.AggregateId, out var aggregate))
        {
            foreach (var index in SyncPlan.IndexesOf(aggregate))
            {
                foreach (var field in index.Fields)
                {
                    mapped.Add(SyncNaming.Pascal(field));
                }
            }
        }

        return mapped;
    }

    private static string RenderDispatchHandler(
        ConsumerConfig config,
        SweepSpec spec,
        string productRoot,
        string useCasePascal,
        string handlerNamespace,
        string commandNamespace,
        string resultNamespace,
        string targetCommandType,
        string targetCommandNamespace,
        string portInterface,
        string portNamespace,
        List<string> outputs,
        ReactionDispatchRenderer.ResolvedCommand? resolvedTarget,
        bool useHandledClock = true)
    {
        var handlerName = $"{useCasePascal}CommandHandler";
        var commandType = $"{useCasePascal}Command";
        var resultType = $"{useCasePascal}CommandResult";
        var limitProp = SyncNaming.Pascal(spec.LimitInput ?? "limit");
        var cutoffExpr = BuildCutoffExpression(spec.SelectionKind, spec.Window, useHandledClock);
        var useCustomDispatcher = !string.IsNullOrWhiteSpace(config.SweepDispatcherType)
            && !string.IsNullOrWhiteSpace(config.SweepDispatcherNamespace)
            && !string.IsNullOrWhiteSpace(config.SweepDispatcherMethod);
        var targetConstruction = BuildTargetConstruction(spec, resolvedTarget, targetCommandType);

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Commands.Abstractions",
            commandNamespace,
            resultNamespace,
            targetCommandNamespace,
            portNamespace,
            "System",
            "System.Threading",
            "System.Threading.Tasks",
        };
        if (useHandledClock)
        {
            usings.Add($"{productRoot}.Platform.Persistence.Clock");
        }

        if (useCustomDispatcher)
        {
            usings.Add(config.SweepDispatcherNamespace!);
        }
        else
        {
            usings.Add("LiteBus.Messaging.Abstractions");
            usings.Add($"{productRoot}.Kernel.Domain");
        }

        var args = new List<string>();
        foreach (var output in outputs)
        {
            if (!string.IsNullOrWhiteSpace(spec.ResultCountOutput) && string.Equals(output, spec.ResultCountOutput, StringComparison.Ordinal))
            {
                args.Add("processed");
            }
            else if (!string.IsNullOrWhiteSpace(spec.HasMoreWorkOutput) && string.Equals(output, spec.HasMoreWorkOutput, StringComparison.Ordinal))
            {
                args.Add($"due.Count >= command.{limitProp}");
            }
            else if (string.Equals(output, spec.LimitInput ?? "limit", StringComparison.Ordinal))
            {
                args.Add($"command.{limitProp}");
            }
            else
            {
                args.Add("default!");
            }
        }

        var dispatcherType = useCustomDispatcher ? config.SweepDispatcherType! : "ICommandMediator";
        var dispatcherField = useCustomDispatcher ? "_dispatcher" : "_commands";
        var lines = new List<string>
        {
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.",
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };
        foreach (var ns in usings)
        {
            lines.Add($"using {ns};");
        }

        lines.Add("");
        lines.Add($"namespace {handlerNamespace};");
        lines.Add("");
        lines.Add($"/// <summary>{SyncNaming.EscapeXml(spec.Summary)}</summary>");
        lines.Add($"/// <implements>{spec.RecordId}</implements>");
        lines.Add($"internal sealed class {handlerName} : ICommandHandler<{commandType}, {resultType}>");
        lines.Add("{");
        lines.Add($"    private readonly {portInterface} _selection;");
        lines.Add(useHandledClock
            ? "    private readonly IHandledClock _handledClock;"
            : "    private readonly TimeProvider _timeProvider;");
        lines.Add($"    private readonly {dispatcherType} {dispatcherField};");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{handlerName}\"/> class.</summary>");
        lines.Add($"    /// <param name=\"selection\">The selection port returning due {spec.AggregatePascal} identities.</param>");
        lines.Add(useHandledClock
            ? "    /// <param name=\"handledClock\">The clock providing the current instant.</param>"
            : "    /// <param name=\"timeProvider\">The time provider providing the current instant.</param>");
        lines.Add($"    /// <param name=\"dispatcher\">The command dispatcher executing each item in isolation.</param>");
        lines.Add($"    public {handlerName}(");
        lines.Add($"        {portInterface} selection,");
        lines.Add(useHandledClock ? "        IHandledClock handledClock," : "        TimeProvider timeProvider,");
        lines.Add($"        {dispatcherType} dispatcher)");
        lines.Add("    {");
        lines.Add("        _selection = selection ?? throw new ArgumentNullException(nameof(selection));");
        lines.Add(useHandledClock
            ? "        _handledClock = handledClock ?? throw new ArgumentNullException(nameof(handledClock));"
            : "        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));");
        lines.Add($"        {dispatcherField} = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public async Task<{resultType}> HandleAsync({commandType} command, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(command);");
        lines.Add("");
        lines.Add($"        var cutoff = {cutoffExpr};");
        var limitExpression = !string.IsNullOrWhiteSpace(spec.LimitInput) || spec.BatchSize is null
            ? $"command.{limitProp}"
            : spec.BatchSize.Value.ToString(CultureInfo.InvariantCulture);
        lines.Add($"        var due = await _selection.{spec.ReaderMethod}(cutoff, {limitExpression}, cancellationToken).ConfigureAwait(false);");
        lines.Add("        var processed = 0;");
        if (!useCustomDispatcher)
        {
            lines.Add("        var settings = new CommandMediationSettings { Identity = ExecutionIdentity.System };");
        }

        lines.Add("");
        lines.Add("        foreach (var itemId in due)");
        lines.Add("        {");
        if (useCustomDispatcher)
        {
            lines.Add($"            if (await _dispatcher.{config.SweepDispatcherMethod}({targetConstruction}, cancellationToken).ConfigureAwait(false) is not null)");
            lines.Add("            {");
            lines.Add("                processed++;");
            lines.Add("            }");
        }
        else if (spec.ContinueOnRefusal)
        {
            lines.Add("            try");
            lines.Add("            {");
            lines.Add($"                await _commands.SendAsync({targetConstruction}, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("                processed++;");
            lines.Add("            }");
            lines.Add("            catch (DomainException)");
            lines.Add("            {");
            lines.Add("                // continueOnRefusal: true -- one record refusal does not stall the bounded pass.");
            lines.Add("            }");
        }
        else
        {
            lines.Add($"            await _commands.SendAsync({targetConstruction}, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("            processed++;");
        }

        lines.Add("        }");
        lines.Add("");
        lines.Add($"        return new {resultType}({string.Join(", ", args)});");
        lines.Add("    }");
        lines.Add("}");
        lines.Add("");
        return string.Join('\n', lines);
    }

    /// <summary>Builds the dispatched command construction of one sweep item: the selected identity on its target input plus every declared <c>defaults</c> literal, or the legacy identity-only construction when the sweep declares no defaults.</summary>
    /// <param name="spec">The parsed sweep specification.</param>
    /// <param name="resolvedTarget">The resolved dispatched command contract, or null when it does not resolve.</param>
    /// <param name="targetCommandType">The dispatched command type name.</param>
    /// <returns>The command construction expression over <c>itemId</c>.</returns>
    private static string BuildTargetConstruction(
        SweepSpec spec,
        ReactionDispatchRenderer.ResolvedCommand? resolvedTarget,
        string targetCommandType)
    {
        if (resolvedTarget is not null && spec.Defaults is { Count: > 0 })
        {
            var arguments = RecurringJobsRenderer.BuildCommandArguments(
                resolvedTarget,
                spec.Defaults,
                "itemId",
                selection: null,
                spec.TargetInput);

            if (arguments is not null)
            {
                return ReactionDispatchRenderer.BuildCommandConstruction(resolvedTarget, arguments);
            }
        }

        return $"new {targetCommandType}(itemId)";
    }

    internal static string BuildCutoffExpression(string selectionKind, string? window, bool useHandledClock = true)
    {
        var now = useHandledClock ? "_handledClock.Now" : "_timeProvider.GetUtcNow()";

        if (selectionKind == "deadline" || string.IsNullOrWhiteSpace(window))
        {
            return now;
        }

        var match = IsoDurationRegex.Match(window);
        if (!match.Success)
        {
            return now;
        }

        var expr = now;
        if (match.Groups["years"].Success && int.TryParse(match.Groups["years"].Value, out var years) && years > 0)
        {
            expr += $".AddYears(-{years})";
        }

        if (match.Groups["months"].Success && int.TryParse(match.Groups["months"].Value, out var months) && months > 0)
        {
            expr += $".AddMonths(-{months})";
        }

        if (match.Groups["days"].Success && int.TryParse(match.Groups["days"].Value, out var days) && days > 0)
        {
            expr += $".AddDays(-{days})";
        }

        if (match.Groups["hours"].Success && int.TryParse(match.Groups["hours"].Value, out var hours) && hours > 0)
        {
            expr += $".AddHours(-{hours})";
        }

        if (match.Groups["minutes"].Success && int.TryParse(match.Groups["minutes"].Value, out var minutes) && minutes > 0)
        {
            expr += $".AddMinutes(-{minutes})";
        }

        if (match.Groups["seconds"].Success && int.TryParse(match.Groups["seconds"].Value, out var seconds) && seconds > 0)
        {
            expr += $".AddSeconds(-{seconds})";
        }

        return expr;
    }

    private static string NormalizePortStem(string? customPort, string aggregatePascal, string useCaseName)
    {
        if (!string.IsNullOrWhiteSpace(customPort))
        {
            var trimmed = customPort!.Trim();
            if (trimmed.StartsWith('I') && trimmed.Length > 1 && char.IsUpper(trimmed[1]))
            {
                trimmed = trimmed[1..];
            }

            return trimmed;
        }

        var stem = SyncNaming.ModulePascal(useCaseName);
        if (stem.StartsWith("EraseExpired", StringComparison.Ordinal) && stem.EndsWith("Data", StringComparison.Ordinal))
        {
            return $"{aggregatePascal}ErasureSelectionReader";
        }

        return $"{stem}SelectionReader";
    }

    private static string ResolveIdNamespace(ProjectModel model, string moduleNamespace, string module, string aggregatePlural)
    {
        var contractsNamespace = $"{moduleNamespace}.Contracts";
        if (model.Config.ModulesRoots.Any(r => Directory.Exists(r) && Path.GetFileName(r).EndsWith($".{SyncNaming.ModulePascal(module)}", StringComparison.OrdinalIgnoreCase)))
        {
            return $"{contractsNamespace}.{aggregatePlural}.Identifiers";
        }

        return $"{moduleNamespace}.Domain.{aggregatePlural}.Identifiers";
    }

    private static string SegmentOfUseCase(Record record, string fallbackPlural)
    {
        var normalized = record.File.Replace('\\', '/');
        if (normalized.Contains("/use-cases/", StringComparison.OrdinalIgnoreCase)
            && !normalized.Contains("/aggregates/", StringComparison.OrdinalIgnoreCase))
        {
            return "Module";
        }

        return fallbackPlural;
    }

    private static string? JsonText(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
}

/// <summary>The sweep-persistence part of the sync plan.</summary>
#pragma warning disable SA1402
static partial class SyncPlan
{
    /// <summary>Collects generated sweep persistence files.</summary>
    static partial void CollectSweepPersistence(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        SweepPersistenceRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1600, SA1611, SA1615, SA1618
#pragma warning restore SA1402

using System.Globalization;
using System.Text;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the generated wiring the module entry type calls, one architectural
///     concern per generated file: the module wiring class owns DI registration and
///     LiteBus mediation, the refusal wiring class owns the refusal map and problem
///     catalog, the message contracts class owns the message contract table, the
///     outbox wiring class owns harvest entries and outbox decisions, and the
///     recurring job wiring class owns failure policies and job registration.
///     The five entry records are standalone top-level records in their own files.
///     The generated <c>{Module}Module</c> entry type at the module root
///     (<c>{Module}Module.generated.cs</c> beside the hand-written <c>{Module}Module.cs</c>)
///     implements <c>IModule</c> by delegating to those focused classes directly, and
///     declares the one sanctioned partial hook, <c>ConfigureCustomAdapters</c>, for the
///     hand-written module file. The domain event decisions live in
///     <c>Infrastructure/Messaging/EventDecisions.generated.cs</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ModuleWiringRenderer
{
    /// <summary>One message contract the records declare for a module: its use case and its kind.</summary>
    /// <param name="UseCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="Kind">The use case kind as written: command or query.</param>
    public sealed record WiredUseCase(string UseCaseId, string Kind);

    /// <summary>One message contract the module publishes, for the generated registration helper.</summary>
    /// <param name="UseCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="Kind">The use case kind: command or query.</param>
    public sealed record MessageContract(string UseCaseId, string Kind);

    /// <summary>One service registration the generated wiring writes: the interface and implementation type names as written, and the DI lifetime.</summary>
    /// <param name="InterfaceName">The service interface type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="ImplementationName">The implementation type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="Lifetime">The DI lifetime as written: Scoped, Singleton or Transient.</param>
    public sealed record ServiceRegistration(string InterfaceName, string ImplementationName, string Lifetime);

    /// <summary>One marked options registration the generated wiring writes, validated on start.</summary>
    /// <param name="OptionsName">The options type name, fully qualified when it sits outside the module namespace.</param>
    /// <param name="SectionName">The configuration section name, or null to take it from the options type name.</param>
    public sealed record OptionsRegistration(string OptionsName, string? SectionName);

    /// <summary>One outbox event harvest entry the generated wiring publishes: the aggregate whose domain events the outbox harvests.</summary>
    /// <param name="AggregateName">The harvested aggregate type name.</param>
    public sealed record OutboxHarvestEntry(string AggregateName);

    /// <summary>One refusal problem catalog entry the generated wiring publishes: a refusal code, its HTTP status, its meaning and its owning module.</summary>
    /// <param name="Code">The refusal code, <c>&lt;module&gt;.&lt;name&gt;</c>.</param>
    /// <param name="Status">The HTTP status the refusal answers with.</param>
    /// <param name="Meaning">What the refusal says to the caller.</param>
    /// <param name="Owner">The module name that declares the refusal.</param>
    public sealed record RefusalProblemEntry(string Code, int Status, string Meaning, string Owner);

    /// <summary>One outbox decision for a domain event: ignore, translate via a generated translator, or stage as-is.</summary>
    /// <param name="DomainEventType">The domain event C# type name.</param>
    /// <param name="DecisionKind">The decision kind: <c>ignore</c>, <c>translate</c>, or <c>stage</c>.</param>
    /// <param name="TranslatorTypeName">The <c>IDomainEventTranslator&lt;T&gt;</c> class name when <paramref name="DecisionKind"/> is <c>translate</c>; otherwise null.</param>
    /// <param name="DomainEventNamespace">The namespace declaring <paramref name="DomainEventType"/>, when outside the wiring namespace.</param>
    /// <param name="TranslatorNamespace">The namespace declaring <paramref name="TranslatorTypeName"/>, when outside the wiring namespace.</param>
    public sealed record OutboxDecisionEntry(
        string DomainEventType,
        string DecisionKind,
        string? TranslatorTypeName = null,
        string? DomainEventNamespace = null,
        string? TranslatorNamespace = null);

    /// <summary>One contract event registration the module publishes on LiteBus and the outbox.</summary>
    /// <param name="EventType">The C# contract event type name.</param>
    /// <param name="ContractName">The stable message contract name.</param>
    /// <param name="Version">The contract version number.</param>
    /// <param name="Namespace">The namespace declaring <paramref name="EventType"/>, when outside the wiring namespace.</param>
    public sealed record ContractRegistrationEntry(
        string EventType,
        string ContractName,
        int Version = 1,
        string? Namespace = null);

    /// <summary>One command contract registration the module publishes on LiteBus.</summary>
    /// <param name="CommandType">The C# command message type name.</param>
    /// <param name="ContractName">The stable message contract name.</param>
    /// <param name="Version">The contract version number.</param>
    /// <param name="Namespace">The namespace declaring <paramref name="CommandType"/>, when outside the wiring namespace.</param>
    public sealed record CommandContractEntry(
        string CommandType,
        string ContractName,
        int Version = 1,
        string? Namespace = null);

    /// <summary>One refusal entry mapped from <c>refusals.yaml</c> for both <c>IRefusalWriter</c> and <c>IRefusalProblemCatalog</c>.</summary>
    /// <param name="Code">The refusal code, <c>&lt;module&gt;.&lt;name&gt;</c>.</param>
    /// <param name="Kind">The LiteBus <c>RefusalKind</c> static property name (<c>NotFound</c>, <c>Conflict</c>, <c>Denied</c>, <c>Invalid</c>, <c>Unavailable</c>).</param>
    /// <param name="Meaning">What the refusal says to the caller.</param>
    /// <param name="Retryable">Whether the refusal is transient and safe to retry.</param>
    /// <param name="Status">The resolved HTTP status code, or null when unstated.</param>
    /// <param name="ConstantName">The constant member name in <c>{Module}RefusalCodes</c>, or null when string literal is emitted.</param>
    /// <param name="Owner">The owning module name, or null to use the rendered module.</param>
    public sealed record RefusalContributionEntry(
        string Code,
        string Kind,
        string Meaning,
        bool Retryable,
        int? Status = null,
        string? ConstantName = null,
        string? Owner = null);

    /// <summary>One generated <c>IDomainEventTranslator&lt;T&gt;</c> DI service registration.</summary>
    /// <param name="DomainEventType">The domain event C# type name.</param>
    /// <param name="TranslatorTypeName">The translator implementation C# type name.</param>
    /// <param name="DomainEventNamespace">The namespace declaring <paramref name="DomainEventType"/>.</param>
    /// <param name="TranslatorNamespace">The namespace declaring <paramref name="TranslatorTypeName"/>.</param>
    public sealed record TranslatorRegistrationEntry(
        string DomainEventType,
        string TranslatorTypeName,
        string? DomainEventNamespace = null,
        string? TranslatorNamespace = null);

    /// <summary>One <c>onFailure</c> retry and dead-letter policy declared on a reaction or job record.</summary>
    /// <param name="RecordId">The owning reaction or job identifier.</param>
    /// <param name="SourceKind">The record kind: <c>reaction</c> or <c>job</c>.</param>
    /// <param name="Mode">The failure mode: <c>retry</c>, <c>skip-and-log</c>, or <c>discard</c>.</param>
    /// <param name="MaxAttempts">The maximum delivery attempts when <paramref name="Mode"/> is <c>retry</c>.</param>
    /// <param name="InitialDelayTicks">The initial retry delay in ticks.</param>
    /// <param name="MaxDelayTicks">The maximum retry delay in ticks.</param>
    /// <param name="Backoff">The backoff shape: <c>exponential</c> or <c>fixed</c>.</param>
    /// <param name="IfExhausted">The exhaustion outcome (<c>dead-letter</c> or null).</param>
    /// <param name="DeadLetterAfterTicks">The dead-letter delay after failure in ticks, or null.</param>
    /// <param name="DeadLetterAction">The operator dead-letter action summary, or null.</param>
    /// <param name="SurfacesIn">The entry-point identifier where exhausted failures surface, or null.</param>
    /// <param name="Runbook">The runbook identifier for exhausted failures, or null.</param>
    public sealed record FailurePolicyEntry(
        string RecordId,
        string SourceKind,
        string Mode,
        int? MaxAttempts = null,
        long? InitialDelayTicks = null,
        long? MaxDelayTicks = null,
        string? Backoff = null,
        string? IfExhausted = null,
        long? DeadLetterAfterTicks = null,
        string? DeadLetterAction = null,
        string? SurfacesIn = null,
        string? Runbook = null);

    /// <summary>One recurring job registration entry for <c>AddRecurringJobs</c>.</summary>
    /// <param name="JobId">The job record identifier.</param>
    /// <param name="Folder">The PascalCase job folder and class prefix.</param>
    /// <param name="JobNamespace">The C# namespace of the job class and schedule.</param>
    /// <param name="IntervalTicks">The interval duration in ticks, or null.</param>
    /// <param name="Cron">The cron expression, or null.</param>
    /// <param name="TimeZoneLiteral">The IANA time zone identifier, or null.</param>
    /// <param name="RunAtStartup">Whether the job runs at startup.</param>
    /// <param name="LeaseName">The distributed lease name, or null.</param>
    /// <param name="LeaseDurationTicks">The distributed lease duration in ticks, or null.</param>
    /// <param name="BatchSourceType">The optional <c>IRecurringCommandBatchSource</c> class name when hand-written or synced.</param>
    /// <param name="PrimaryCommandType">The primary command type when the job executes one parameterless command directly, or null.</param>
    /// <param name="PrimaryCommandNamespace">The namespace of <paramref name="PrimaryCommandType"/>, or null.</param>
    /// <param name="CanInstantiateCommand">Whether <paramref name="PrimaryCommandType"/> can be constructed directly with no required caller inputs.</param>
    /// <param name="ErrorBackoffTicks">Optional initial error backoff duration in ticks from <c>onFailure.retry.initialDelay</c>.</param>
    /// <param name="Kind">The job kind as written: <c>scheduled</c> or <c>recurring-command</c>.</param>
    public sealed record RecurringJobEntry(
        string JobId,
        string Folder,
        string JobNamespace,
        long? IntervalTicks = null,
        string? Cron = null,
        string? TimeZoneLiteral = null,
        bool RunAtStartup = false,
        string? LeaseName = null,
        long? LeaseDurationTicks = null,
        string? BatchSourceType = null,
        string? PrimaryCommandType = null,
        string? PrimaryCommandNamespace = null,
        bool CanInstantiateCommand = false,
        long? ErrorBackoffTicks = null,
        string Kind = "scheduled");

    /// <summary>Record-derived LiteBus, outbox, refusal, failure-policy, recurring-job and producer-check configuration for one module.</summary>
    /// <param name="OutboxDecisions">The outbox domain event decisions for the module.</param>
    /// <param name="ContractEvents">The module and outbound integration event contract registrations.</param>
    /// <param name="CommandContracts">The command contract registrations.</param>
    /// <param name="Refusals">The refusal contribution entries from <c>refusals.yaml</c>.</param>
    /// <param name="Translators">The generated domain-event translator registrations.</param>
    /// <param name="FailurePolicies">The declared <c>onFailure</c> retry and dead-letter policies.</param>
    /// <param name="RecurringJobs">The declared recurring job entries.</param>
    /// <param name="InboundEventTypes">Subscribed inbound integration event types (<c>direction: receive</c>) that originate outside local producers.</param>
    /// <param name="RefusalCodesNamespace">The namespace declaring <c>{Module}RefusalCodes</c>, or null when string literals are emitted.</param>
    public sealed record LiteBusWiringSpec(
        IReadOnlyList<OutboxDecisionEntry> OutboxDecisions,
        IReadOnlyList<ContractRegistrationEntry> ContractEvents,
        IReadOnlyList<CommandContractEntry> CommandContracts,
        IReadOnlyList<RefusalContributionEntry> Refusals,
        IReadOnlyList<TranslatorRegistrationEntry> Translators,
        IReadOnlyList<FailurePolicyEntry> FailurePolicies,
        IReadOnlyList<RecurringJobEntry> RecurringJobs,
        IReadOnlyList<string> InboundEventTypes,
        string? RefusalCodesNamespace = null);

    /// <summary>Every generated service registration of one module: its services, its marked options, its outbox harvest entries and its refusal problem catalog entries.</summary>
    /// <param name="Services">The service registrations, repositories, port adapters, read-model readers and domain services alike.</param>
    /// <param name="Options">The marked options registrations.</param>
    /// <param name="OutboxHarvest">The outbox event harvest entries.</param>
    /// <param name="RefusalProblems">The refusal problem catalog entries.</param>
    /// <param name="Usings">Optional additional namespaces required by the registered service and options types.</param>
    public sealed record GeneratedServices(
        IReadOnlyList<ServiceRegistration> Services,
        IReadOnlyList<OptionsRegistration> Options,
        IReadOnlyList<OutboxHarvestEntry> OutboxHarvest,
        IReadOnlyList<RefusalProblemEntry> RefusalProblems,
        IReadOnlyList<string>? Usings = null);

    /// <summary>
    ///     Renders one module's module wiring class as C#: DI service and options
    ///     registration, the LiteBus mediation pipeline, and startup producer
    ///     verification. Refusal, message contract, outbox, and recurring job
    ///     wiring live in their own focused classes.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<RefusalEntry> refusals, IReadOnlyList<WiredUseCase> useCases, string @namespace) =>
        RenderDotnet(module, refusals, useCases, @namespace, new GeneratedServices([], [], [], RefusalProblemsOf(refusals)));

    /// <summary>
    ///     Renders one module's module wiring class as C#: DI service and options
    ///     registration, the LiteBus mediation pipeline, and startup producer
    ///     verification. Refusal, message contract, outbox, and recurring job
    ///     wiring live in their own focused classes.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<RefusalEntry> refusals, IReadOnlyList<WiredUseCase> useCases, string @namespace, GeneratedServices services) =>
        RenderDotnet(module, refusals, useCases, @namespace, services, liteBus: null);

    /// <summary>
    ///     Renders one module's module wiring class as C# including the LiteBus
    ///     mediation registrations the specification states.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <param name="inboundEventTypes">Optional inbound integration event type names for producer verification.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        string module,
        IReadOnlyList<RefusalEntry> refusals,
        IReadOnlyList<WiredUseCase> useCases,
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus,
        IReadOnlyList<string>? inboundEventTypes = null) =>
        RenderModuleWiringDotnet(module, @namespace, services, liteBus, inboundEventTypes);

    /// <summary>
    ///     Renders one module's generated entry type as C#: a public sealed partial class named
    ///     <c>{Module}Module</c> implementing <c>IModule</c> by delegating to the module
    ///     wiring helpers, plus the one sanctioned partial hook
    ///     <c>ConfigureCustomAdapters(IServiceCollection, IConfiguration)</c> the optional
    ///     hand-written <c>{Module}Module.cs</c> at the module root may implement. Under
    ///     the <c>marten</c> binding the entry also implements <c>ConfigureStore</c> by
    ///     calling each generated store configuration type; the <c>efcore</c> binding
    ///     carries no store member on <c>IModule</c>, so none is emitted.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="persistenceDialect">The closed persistence dialect: <c>marten</c> or <c>efcore</c>.</param>
    /// <param name="storeConfigurationTypes">The fully qualified generated store configuration type names <c>ConfigureStore</c> calls under the <c>marten</c> binding.</param>
    /// <param name="contractsAssemblyAnchorType">Optional fully qualified public type declared in the module's separate contracts assembly, registered on <c>commands.Contracts</c> when present.</param>
    /// <param name="httpClientRegistrations">Optional generated external-system HttpClient registration methods called from <c>AddServices</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderModuleEntryDotnet(
        string module,
        string @namespace,
        string persistenceDialect,
        IReadOnlyList<string> storeConfigurationTypes,
        string? contractsAssemblyAnchorType = null,
        IReadOnlyList<(string Namespace, string MethodName)>? httpClientRegistrations = null)
    {
        var name = SyncNaming.ModulePascal(module);
        var root = @namespace.Split('.')[0];
        var isMarten = string.Equals(persistenceDialect, "marten", StringComparison.OrdinalIgnoreCase);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "LiteBus.Commands",
            "LiteBus.Extensions.AspNetCore",
            "LiteBus.Messaging.Abstractions",
            "LiteBus.Outbox.Abstractions",
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.DependencyInjection",
            root + ".Platform.Modules",
        };

        if (isMarten)
        {
            usings.Add("Marten");

            foreach (var typeName in storeConfigurationTypes)
            {
                var dot = typeName.LastIndexOf('.');
                if (dot > 0)
                {
                    usings.Add(typeName[..dot]);
                }
            }
        }

        if (httpClientRegistrations is { Count: > 0 })
        {
            foreach (var (regNs, _) in httpClientRegistrations)
            {
                if (!string.IsNullOrWhiteSpace(regNs))
                {
                    usings.Add(regNs);
                }
            }
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.AddRange(
        [
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>The generated entry type of the {module} module: it registers the module services,",
            "/// store, commands, refusals and outbox decisions through the platform <c>IModule</c> contract.</summary>",
            SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}"),
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            $"public sealed partial class {name}Module : IModule",
            "{",
            "    /// <inheritdoc />",
            "    public void AddServices(IServiceCollection services, IConfiguration configuration)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(services);",
            "        ArgumentNullException.ThrowIfNull(configuration);",
            $"        services.Add{name}GeneratedServices();",
        ]);

        if (httpClientRegistrations is { Count: > 0 })
        {
            foreach (var (_, methodName) in httpClientRegistrations)
            {
                lines.Add($"        services.{methodName}(configuration);");
            }
        }

        lines.AddRange(
        [
            "        ConfigureCustomAdapters(services, configuration);",
            "    }",
            "",
            "    /// <summary>Registers the custom adapters the hand-written module file wires; the generated entry calls it from",
            "    /// <see cref=\"AddServices\" />.</summary>",
            "    /// <param name=\"services\">The service collection.</param>",
            "    /// <param name=\"configuration\">The host configuration.</param>",
            "    partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration);",
        ]);

        if (isMarten)
        {
            lines.Add("");
            lines.Add("    /// <inheritdoc />");
            lines.Add("    public void ConfigureStore(StoreOptions options)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(options);");

            foreach (var typeName in storeConfigurationTypes)
            {
                var dot = typeName.LastIndexOf('.');
                var simple = dot > 0 && dot < typeName.Length - 1 ? typeName[(dot + 1)..] : typeName;
                lines.Add($"        {simple}.Configure(options);");
            }

            lines.Add("    }");
        }

        lines.AddRange(
        [
            "",
            "    /// <inheritdoc />",
            "    public void ContributeCommands(CommandModuleBuilder commands)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(commands);",
            $"        commands.Contracts.AddFromAssembly(typeof({name}Module).Assembly);",
        ]);

        if (!string.IsNullOrWhiteSpace(contractsAssemblyAnchorType))
        {
            lines.Add($"        commands.Contracts.AddFromAssembly(typeof(global::{contractsAssemblyAnchorType}).Assembly);");
        }

        lines.AddRange(
        [
            $"        {name}RecurringJobWiring.AddRecurringJobs(commands);",
            "    }",
            "",
            "    /// <inheritdoc />",
            "    public void ContributeRefusals(IRefusalWriter refusals)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(refusals);",
            $"        {name}RefusalWiring.ContributeGeneratedRefusals(refusals);",
            "    }",
            "",
            "    /// <inheritdoc />",
            "    public void ContributeRefusalProblems(IRefusalProblemCatalog catalog)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(catalog);",
            $"        {name}RefusalWiring.ContributeGeneratedRefusalProblems(catalog);",
            "    }",
            "",
            "    /// <inheritdoc />",
            "    public void ContributeOutbox(OutboxModuleBuilder outbox)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(outbox);",
            $"        {name}OutboxWiring.ConfigureGeneratedOutbox(outbox);",
            "    }",
            "}",
        ]);

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders a standalone hoisted entry record file: one top-level record whose name matches the file stem.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="usings">The using namespaces the record declaration needs.</param>
    /// <param name="declarationLines">The documentation and record declaration lines.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderRecordDotnet(string module, string @namespace, IReadOnlyList<string> usings, IReadOnlyList<string> declarationLines)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        var summaryCount = 0;

        foreach (var declarationLine in declarationLines)
        {
            summaryCount++;

            if (declarationLine.Contains("</summary>", StringComparison.Ordinal))
            {
                break;
            }
        }

        lines.AddRange(declarationLines.Take(summaryCount));
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.AddRange(declarationLines.Skip(summaryCount));

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the standalone message contract record of one module.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessageContractRecordDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);

        return RenderRecordDotnet(module, @namespace, [], [
            $"/// <summary>One message contract the {module} module publishes, for the generated registration helper.</summary>",
            "/// <param name=\"UseCaseId\">The use case identifier.</param>",
            "/// <param name=\"Kind\">The use case kind: command or query.</param>",
            $"public sealed record {name}MessageContract(string UseCaseId, string Kind);",
        ]);
    }

    /// <summary>Renders the standalone refusal problem entry record of one module.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRefusalProblemEntryRecordDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);

        return RenderRecordDotnet(module, @namespace, [], [
            $"/// <summary>One refusal problem catalog entry the {module} module publishes: a refusal code,",
            "/// its HTTP status, its meaning and its owning module.</summary>",
            "/// <param name=\"Code\">The refusal code.</param>",
            "/// <param name=\"Status\">The HTTP status the refusal answers with.</param>",
            "/// <param name=\"Meaning\">What the refusal says to the caller.</param>",
            "/// <param name=\"Owner\">The module name that declares the refusal.</param>",
            $"public sealed record {name}RefusalProblemEntry(string Code, int Status, string Meaning, string Owner);",
        ]);
    }

    /// <summary>Renders the standalone outbox harvest entry record of one module.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderOutboxHarvestEntryRecordDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);

        return RenderRecordDotnet(module, @namespace, [], [
            $"/// <summary>One outbox harvest entry the {module} module publishes: the aggregate whose domain events the outbox harvests.</summary>",
            "/// <param name=\"AggregateName\">The harvested aggregate type name.</param>",
            $"public sealed record {name}OutboxHarvestEntry(string AggregateName);",
        ]);
    }

    /// <summary>Renders the standalone reaction failure policy entry record of one module.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderReactionFailurePolicyEntryRecordDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);

        return RenderRecordDotnet(module, @namespace, ["System"], [
            $"/// <summary>One declared failure policy for a reaction or recurring job of the {module} module.</summary>",
            "/// <param name=\"RecordId\">The reaction or job identifier.</param>",
            "/// <param name=\"SourceKind\">The record kind: reaction or job.</param>",
            "/// <param name=\"Mode\">The failure mode: retry, skip-and-log, or discard.</param>",
            "/// <param name=\"MaxAttempts\">The maximum delivery attempts when retrying.</param>",
            "/// <param name=\"InitialDelay\">The initial retry delay, or null.</param>",
            "/// <param name=\"MaxDelay\">The maximum retry delay, or null.</param>",
            "/// <param name=\"Backoff\">The retry backoff shape, or null.</param>",
            "/// <param name=\"IfExhausted\">The exhaustion policy, or null.</param>",
            "/// <param name=\"DeadLetterAfter\">The dead-letter window, or null.</param>",
            "/// <param name=\"DeadLetterAction\">The operator dead-letter action, or null.</param>",
            "/// <param name=\"SurfacesIn\">The entry point surfacing dead-lettered items, or null.</param>",
            "/// <param name=\"Runbook\">The runbook identifier for exhausted failures, or null.</param>",
            $"public sealed record {name}ReactionFailurePolicyEntry(",
            "    string RecordId,",
            "    string SourceKind,",
            "    string Mode,",
            "    int? MaxAttempts,",
            "    TimeSpan? InitialDelay,",
            "    TimeSpan? MaxDelay,",
            "    string? Backoff,",
            "    string? IfExhausted,",
            "    TimeSpan? DeadLetterAfter,",
            "    string? DeadLetterAction,",
            "    string? SurfacesIn,",
            "    string? Runbook);",
        ]);
    }

    /// <summary>Renders the standalone recurring job policy entry record of one module.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRecurringJobPolicyEntryRecordDotnet(string module, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);

        return RenderRecordDotnet(module, @namespace, ["System"], [
            $"/// <summary>One declared recurring job registration summary of the {module} module.</summary>",
            "/// <param name=\"JobId\">The job identifier.</param>",
            "/// <param name=\"Interval\">The repeat interval, or null.</param>",
            "/// <param name=\"Cron\">The cron expression, or null.</param>",
            "/// <param name=\"TimeZone\">The IANA time zone identifier, or null.</param>",
            "/// <param name=\"RunAtStartup\">Whether the job runs at startup.</param>",
            "/// <param name=\"LeaseName\">The distributed lease name, or null.</param>",
            "/// <param name=\"LeaseDuration\">The distributed lease duration, or null.</param>",
            $"public sealed record {name}RecurringJobPolicyEntry(",
            "    string JobId,",
            "    TimeSpan? Interval,",
            "    string? Cron,",
            "    string? TimeZone,",
            "    bool RunAtStartup,",
            "    string? LeaseName,",
            "    TimeSpan? LeaseDuration);",
        ]);
    }

    /// <summary>Rewrites the using block of one rendered wiring file in place, keeping only the namespaces <see cref="SyncNaming.TrimUsings" /> retains for the rendered body beyond the using block, and dropping the dependency injection candidate when no dependency injection type appears in the body.</summary>
    /// <param name="lines">The rendered file lines, opening with the unified file header.</param>
    /// <param name="currentNamespace">The namespace the file declares.</param>
    private static void TrimRenderedUsings(List<string> lines, string currentNamespace)
    {
        const int headerLineCount = 4;

        if (lines.Count <= headerLineCount)
        {
            return;
        }

        var candidates = new List<string>();
        var index = headerLineCount;

        while (index < lines.Count
            && lines[index].StartsWith("using ", StringComparison.Ordinal)
            && lines[index].EndsWith(';'))
        {
            candidates.Add(lines[index]["using ".Length..^1].Trim());
            index++;
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var restStart = index;

        if (restStart < lines.Count && lines[restStart].Length == 0)
        {
            restStart++;
        }

        var body = string.Join("\n", lines.Skip(restStart));
        var trimmed = SyncNaming.TrimUsings(candidates, body, currentNamespace).ToList();

        if (trimmed.Contains("Microsoft.Extensions.DependencyInjection")
            && !System.Text.RegularExpressions.Regex.IsMatch(body, @"\b(IServiceCollection|IServiceProvider|ServiceDescriptor|ServiceLifetime)\b"))
        {
            trimmed.Remove("Microsoft.Extensions.DependencyInjection");
        }

        lines.RemoveRange(headerLineCount, restStart - headerLineCount);

        for (var position = 0; position < trimmed.Count; position++)
        {
            lines.Insert(headerLineCount + position, $"using {trimmed[position]};");
        }

        if (trimmed.Count > 0)
        {
            lines.Insert(headerLineCount + trimmed.Count, "");
        }
    }

    /// <summary>Starts one focused wiring class file: the header, usings, namespace, summary, and class opening line.</summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="usings">The using namespaces the class needs.</param>
    /// <param name="summary">The class documentation summary line.</param>
    /// <param name="emitGeneratedCodeAttribute">Whether to stamp <c>[GeneratedCode("LiteSpec.Cli", "7.0.0")]</c>.</param>
    /// <param name="className">The generated class name.</param>
    /// <returns>The opening lines of the file.</returns>
    private static List<string> WiringFileLines(string module, string @namespace, IReadOnlyList<string> usings, string summary, bool emitGeneratedCodeAttribute, string className)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SummaryDocLinesOf(summary));
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");

        if (emitGeneratedCodeAttribute)
        {
            lines.Add("[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]");
        }

        lines.Add($"public static class {className}");
        lines.Add("{");

        return lines;
    }

    /// <summary>The documentation lines of one class summary, word-wrapped so no rendered line exceeds 140 characters.</summary>
    /// <param name="summary">The single-line class documentation summary with its summary tags.</param>
    /// <returns>The summary documentation lines.</returns>
    private static List<string> SummaryDocLinesOf(string summary)
    {
        const string summaryOpen = "/// <summary>";
        const string summaryClose = "</summary>";
        var text = summary;

        if (text.StartsWith(summaryOpen, StringComparison.Ordinal) && text.EndsWith(summaryClose, StringComparison.Ordinal))
        {
            text = text[summaryOpen.Length..^summaryClose.Length];
        }

        var chunks = new List<string>();
        var current = "";

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;

            if (candidate.Length > 120 && current.Length > 0)
            {
                chunks.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0 || chunks.Count == 0)
        {
            chunks.Add(current);
        }

        var lines = new List<string>(chunks.Count);

        for (var index = 0; index < chunks.Count; index++)
        {
            var prefix = index == 0 ? summaryOpen : "/// ";
            var suffix = index == chunks.Count - 1 ? summaryClose : "";
            lines.Add(prefix + chunks[index] + suffix);
        }

        return lines;
    }

    /// <summary>
    ///     Renders one module's module wiring class: DI service and options
    ///     registration, the LiteBus mediation pipeline, and startup producer
    ///     verification. It calls the focused refusal, message contract, outbox,
    ///     and recurring job wiring classes directly.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <param name="inboundEventTypes">Optional inbound integration event type names for producer verification.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderModuleWiringDotnet(
        string module,
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus = null,
        IReadOnlyList<string>? inboundEventTypes = null)
    {
        var name = SyncNaming.ModulePascal(module);
        var className = $"{name}ModuleWiring";
        var orderedServices = services.Services
            .OrderBy(entry => entry.InterfaceName, StringComparer.Ordinal)
            .ThenBy(entry => entry.ImplementationName, StringComparer.Ordinal)
            .ToList();
        var orderedOptions = services.Options.OrderBy(entry => entry.OptionsName, StringComparer.Ordinal).ToList();
        var orderedHarvest = services.OutboxHarvest.OrderBy(entry => entry.AggregateName, StringComparer.Ordinal).ToList();
        var orderedProblems = services.RefusalProblems.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var orderedContractEvents = (liteBus?.ContractEvents ?? [])
            .OrderBy(entry => entry.ContractName, StringComparer.Ordinal)
            .ThenBy(entry => entry.EventType, StringComparer.Ordinal)
            .ToList();
        var orderedCommandContracts = (liteBus?.CommandContracts ?? [])
            .OrderBy(entry => entry.ContractName, StringComparer.Ordinal)
            .ThenBy(entry => entry.CommandType, StringComparer.Ordinal)
            .ToList();
        var orderedTranslators = (liteBus?.Translators ?? [])
            .OrderBy(entry => entry.TranslatorTypeName, StringComparer.Ordinal)
            .ToList();
        var orderedInbound = (inboundEventTypes ?? liteBus?.InboundEventTypes ?? [])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(typeName => typeName, StringComparer.Ordinal)
            .ToList();
        var usings = CollectUsings(@namespace, services, liteBus, [], emitGeneratedCodeAttribute: false, includeModuleExtensionUsings: true);
        var lines = WiringFileLines(
            module,
            @namespace,
            usings,
            $"/// <summary>The generated module wiring of the {module} module: its service registrations, LiteBus mediation pipeline, and startup producer verification.</summary>",
            emitGeneratedCodeAttribute: false,
            className);

        lines.Add("    /// <summary>Inbound integration event type names that originate from external systems rather than local producers.</summary>");
        lines.Add("    private static readonly IReadOnlySet<string> InboundEventTypes = new HashSet<string>(StringComparer.Ordinal)");
        lines.Add("    {");

        foreach (var inbound in orderedInbound)
        {
            lines.Add($"        \"{SyncNaming.EscapeLiteral(inbound)}\",");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Configures LiteBus commands, queries, events, recurring jobs, refusals, outbox wiring, and");
        lines.Add("    /// startup event-producer verification for the module.</summary>");
        lines.Add("    /// <param name=\"liteBus\">The LiteBus builder.</param>");
        lines.Add("    /// <returns>The LiteBus builder.</returns>");
        lines.Add("    public static ILiteBusBuilder ConfigureGeneratedLiteBus(this ILiteBusBuilder liteBus)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(liteBus);");
        lines.Add("");
        lines.Add("        liteBus.AddMessaging(messaging =>");
        lines.Add("        {");
        lines.Add($"            {name}RefusalWiring.ContributeGeneratedRefusals(messaging.Refusals);");
        lines.Add("            messaging.ValidateComposition(VerifyEventProducers);");
        lines.Add("        });");
        lines.Add("        liteBus.AddCommands(commands =>");
        lines.Add("        {");
        lines.Add($"            commands.RegisterFromAssembly(typeof({className}).Assembly);");

        foreach (var commandContract in orderedCommandContracts)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"commands.Contracts.Register<{commandContract.CommandType}>(",
                [
                    $"\"{SyncNaming.EscapeLiteral(commandContract.ContractName)}\"",
                    commandContract.Version.ToString(CultureInfo.InvariantCulture),
                ],
                ");",
                "            "));
        }

        lines.Add($"            {name}RecurringJobWiring.AddRecurringJobs(commands);");
        lines.Add("        });");
        lines.Add("        liteBus.AddQueries(queries =>");
        lines.Add("        {");
        lines.Add($"            queries.RegisterFromAssembly(typeof({className}).Assembly);");
        lines.Add("        });");
        lines.Add("        liteBus.AddEvents(events =>");
        lines.Add("        {");
        lines.Add($"            events.RegisterFromAssembly(typeof({className}).Assembly);");

        foreach (var contractEvent in orderedContractEvents)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"events.Contracts.Register<{contractEvent.EventType}>(",
                [
                    $"\"{SyncNaming.EscapeLiteral(contractEvent.ContractName)}\"",
                    contractEvent.Version.ToString(CultureInfo.InvariantCulture),
                ],
                ");",
                "            "));
        }

        lines.Add("        });");
        lines.Add($"        liteBus.AddOutbox({name}OutboxWiring.ConfigureGeneratedOutbox);");
        lines.Add("");
        lines.Add("        return liteBus;");
        lines.Add("    }");
        lines.Add("");

        AppendVerifyEventProducers(lines, className);
        lines.Add("");
        lines.Add("    /// <summary>Registers every generated service of the module: its repositories, port adapters, read-model");
        lines.Add("    /// readers, domain services, and translators, its marked options validated on start, and its outbox");
        lines.Add("    /// harvest and refusal problem catalog entries.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection.</param>");
        lines.Add("    /// <returns>The service collection.</returns>");
        lines.Add($"    public static IServiceCollection Add{name}GeneratedServices(this IServiceCollection services)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(services);");

        foreach (var service in orderedServices)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"services.Add{LifetimeOf(service.Lifetime)}<",
                [service.InterfaceName, service.ImplementationName],
                ">();",
                "        "));
        }

        foreach (var translator in orderedTranslators)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                "services.AddScoped<",
                [$"IDomainEventTranslator<{translator.DomainEventType}>", translator.TranslatorTypeName],
                ">();",
                "        "));
        }

        foreach (var options in orderedOptions)
        {
            lines.AddRange(SyncNaming.WrapFluentChain(
                $"services.AddOptions<{options.OptionsName}>()",
                [
                    $".BindConfiguration(\"{SyncNaming.EscapeLiteral(SectionOf(options))}\")",
                    ".ValidateOnStart()",
                ],
                "        ",
                ";"));
        }

        if (orderedHarvest.Count > 0)
        {
            lines.Add($"        foreach (var entry in {name}OutboxWiring.OutboxHarvestEntries)");
            lines.Add("        {");
            lines.Add("            services.AddSingleton(entry);");
            lines.Add("        }");
        }

        if (orderedProblems.Count > 0)
        {
            lines.Add($"        foreach (var entry in {name}RefusalWiring.RefusalProblemCatalog)");
            lines.Add("        {");
            lines.Add("            services.AddSingleton(entry);");
            lines.Add("        }");
        }

        lines.Add($"        {name}MessageContracts.Add{name}MessageContracts(services);");
        lines.Add("");
        lines.Add("        return services;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Composable helper registering every generated service of the module, called by the generated module entry type.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection.</param>");
        lines.Add("    /// <returns>The service collection.</returns>");
        lines.Add($"    public static IServiceCollection AddGeneratedServices(this IServiceCollection services) => Add{name}GeneratedServices(services);");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one module's refusal wiring class: the refusal map pointing at
    ///     the generated refusal constants, the refusal problem catalog, and the
    ///     refusal contribution helpers.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRefusalWiringDotnet(
        string module,
        IReadOnlyList<RefusalEntry> refusals,
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus = null)
    {
        var name = SyncNaming.ModulePascal(module);
        var className = $"{name}RefusalWiring";
        var orderedRefusals = refusals.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var refusalConstNames = RefusalCodesRenderer.ConstNamesOf(orderedRefusals);
        var orderedProblems = services.RefusalProblems.OrderBy(entry => entry.Code, StringComparer.Ordinal).ToList();
        var orderedContributions = BuildRefusalContributions(module, orderedRefusals, refusalConstNames, orderedProblems, liteBus);
        var usings = CollectUsings(@namespace, services, liteBus, [], emitGeneratedCodeAttribute: false, includeModuleExtensionUsings: false);
        var lines = WiringFileLines(
            module,
            @namespace,
            usings,
            $"/// <summary>The generated refusal wiring of the {module} module: its refusal map, problem catalog, and refusal contributions.</summary>",
            emitGeneratedCodeAttribute: false,
            className);

        lines.Add("    /// <summary>Every refusal the module declares, by refusal code, pointing at the generated refusal constants.</summary>");
        lines.Add("    public static readonly IReadOnlyDictionary<string, string> RefusalMap = new Dictionary<string, string>(StringComparer.Ordinal)");
        lines.Add("    {");

        foreach (var entry in orderedRefusals)
        {
            var refExpr = liteBus is { RefusalCodesNamespace: null }
                ? $"\"{SyncNaming.EscapeLiteral(entry.Code)}\""
                : $"{name}RefusalCodes.{refusalConstNames[entry.Code]}";
            lines.Add($"        [\"{SyncNaming.EscapeLiteral(entry.Code)}\"] = {refExpr},");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Every refusal problem catalog entry of the module, in refusal code order.</summary>");
        lines.Add($"    public static readonly IReadOnlyList<{name}RefusalProblemEntry> RefusalProblemCatalog = new List<{name}RefusalProblemEntry>");
        lines.Add("    {");

        foreach (var problem in orderedProblems)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"new {name}RefusalProblemEntry(",
                [
                    $"\"{SyncNaming.EscapeLiteral(problem.Code)}\"",
                    problem.Status.ToString(CultureInfo.InvariantCulture),
                    $"\"{SyncNaming.EscapeLiteral(problem.Meaning)}\"",
                    $"\"{SyncNaming.EscapeLiteral(problem.Owner)}\"",
                ],
                "),",
                "        "));
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Copies the module refusal map into the registry, so the module root registers refusals");
        lines.Add("    /// without hand-writing the map.</summary>");
        lines.Add("    /// <param name=\"registry\">The refusal registry the host builds.</param>");
        lines.Add($"    public static void Add{name}RefusalMap(System.Collections.Generic.IDictionary<string, string> registry)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(registry);");
        lines.Add("        foreach (var entry in RefusalMap)");
        lines.Add("        {");
        lines.Add("            registry[entry.Key] = entry.Value;");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Maps every declared refusal from <c>refusals.yaml</c> into LiteBus transport-neutral refusal definitions.</summary>");
        lines.Add("    /// <param name=\"refusals\">The refusal writer the host configures.</param>");
        lines.Add("    public static void ContributeGeneratedRefusals(IRefusalWriter refusals)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(refusals);");

        foreach (var contribution in orderedContributions)
        {
            var codeExpr = RefusalCodeExpression(name, contribution, liteBus);
            var owner = contribution.Owner ?? module;
            lines.AddRange(SyncNaming.WrapArguments(
                "refusals.Map(",
                [
                    codeExpr,
                    $"RefusalKind.{contribution.Kind}",
                    $"\"{SyncNaming.EscapeLiteral(contribution.Meaning)}\"",
                    $"retryable: {(contribution.Retryable ? "true" : "false")}",
                    $"owner: \"{SyncNaming.EscapeLiteral(owner)}\"",
                ],
                ");",
                "        "));
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Maps every declared refusal with an HTTP status into the ASP.NET Core refusal problem catalog.</summary>");
        lines.Add("    /// <param name=\"catalog\">The refusal problem catalog the host configures.</param>");
        lines.Add("    public static void ContributeGeneratedRefusalProblems(IRefusalProblemCatalog catalog)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(catalog);");

        foreach (var contribution in orderedContributions.Where(item => item.Status is not null))
        {
            var codeExpr = RefusalCodeExpression(name, contribution, liteBus);
            var owner = contribution.Owner ?? module;
            lines.AddRange(SyncNaming.WrapArguments(
                "catalog.Replace(",
                [
                    codeExpr,
                    contribution.Status!.Value.ToString(CultureInfo.InvariantCulture),
                    $"\"{SyncNaming.EscapeLiteral(contribution.Meaning)}\"",
                    $"\"{SyncNaming.EscapeLiteral(owner)}\"",
                ],
                ");",
                "        "));
        }

        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one module's message contracts class: the message contract
    ///     table in identifier order and its registration helper.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessageContractsDotnet(string module, IReadOnlyList<WiredUseCase> useCases, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);
        var className = $"{name}MessageContracts";
        var orderedContracts = useCases.OrderBy(entry => entry.UseCaseId, StringComparer.Ordinal).ToList();
        var lines = WiringFileLines(
            module,
            @namespace,
            ["Microsoft.Extensions.DependencyInjection", "System", "System.Collections.Generic"],
            $"/// <summary>The generated message contracts of the {module} module, in identifier order.</summary>",
            emitGeneratedCodeAttribute: false,
            className);

        lines.Add("    /// <summary>Every message contract the module publishes, in identifier order.</summary>");
        lines.Add($"    public static readonly IReadOnlyList<{name}MessageContract> MessageContracts = new List<{name}MessageContract>");
        lines.Add("    {");

        foreach (var useCase in orderedContracts)
        {
            lines.Add($"        new {name}MessageContract(\"{SyncNaming.EscapeLiteral(useCase.UseCaseId)}\", \"{SyncNaming.EscapeLiteral(useCase.Kind)}\"),");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Registers the module message contracts as singletons, so the module root keeps only DI and options wiring.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection.</param>");
        lines.Add("    /// <returns>The service collection.</returns>");
        lines.Add($"    public static IServiceCollection Add{name}MessageContracts(this IServiceCollection services)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(services);");
        lines.Add("        foreach (var contract in MessageContracts)");
        lines.Add("        {");
        lines.Add("            services.AddSingleton(contract);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return services;");
        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one module's outbox wiring class: outbox harvest entries,
    ///     outbox decisions, outbox contract registrations, and reaction retry
    ///     policies. It registers no refusals.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <param name="useStagedDomainEvents">Whether the harvest reads <c>StagedDomainEvents</c>; false reads <c>DomainEvents</c>, for a kernel whose aggregate root declares no staged-events member.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderOutboxWiringDotnet(
        string module,
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus = null,
        bool useStagedDomainEvents = true)
    {
        var name = SyncNaming.ModulePascal(module);
        var className = $"{name}OutboxWiring";
        var orderedHarvest = services.OutboxHarvest.OrderBy(entry => entry.AggregateName, StringComparer.Ordinal).ToList();
        var orderedDecisions = (liteBus?.OutboxDecisions ?? [])
            .OrderBy(entry => entry.DomainEventType, StringComparer.Ordinal)
            .ToList();
        var orderedContractEvents = (liteBus?.ContractEvents ?? [])
            .OrderBy(entry => entry.ContractName, StringComparer.Ordinal)
            .ThenBy(entry => entry.EventType, StringComparer.Ordinal)
            .ToList();
        var orderedPolicies = (liteBus?.FailurePolicies ?? [])
            .OrderBy(entry => entry.RecordId, StringComparer.Ordinal)
            .ToList();
        var usings = CollectUsings(@namespace, services, liteBus, [], emitGeneratedCodeAttribute: true, includeModuleExtensionUsings: false);
        var lines = WiringFileLines(
            module,
            @namespace,
            usings,
            $"/// <summary>The generated outbox wiring of the {module} module: its harvest entries, decisions, contract registrations, and reaction retry policies.</summary>",
            emitGeneratedCodeAttribute: true,
            className);

        lines.Add("    /// <summary>Every outbox harvest entry of the module, in aggregate name order.</summary>");
        lines.Add($"    public static readonly IReadOnlyList<{name}OutboxHarvestEntry> OutboxHarvestEntries = new List<{name}OutboxHarvestEntry>");
        lines.Add("    {");

        foreach (var harvest in orderedHarvest)
        {
            lines.Add($"        new {name}OutboxHarvestEntry(\"{SyncNaming.EscapeLiteral(harvest.AggregateName)}\"),");
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Configures the module outbox decisions, domain event translators, contract registrations,");
        lines.Add("    /// aggregate event harvesting, and reaction retry policies.</summary>");
        lines.Add("    /// <param name=\"outbox\">The outbox module builder.</param>");
        lines.Add("    public static void ConfigureGeneratedOutbox(OutboxModuleBuilder outbox)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(outbox);");

        var harvestMember = useStagedDomainEvents ? "StagedDomainEvents" : "DomainEvents";

        foreach (var harvest in orderedHarvest)
        {
            lines.Add($"        outbox.HarvestDomainEvents<{harvest.AggregateName}>(");
            lines.Add($"            aggregate => aggregate.{harvestMember}.Select(domainEvent => (object)domainEvent),");
            lines.Add("            aggregate => aggregate.DrainDomainEvents());");
        }

        foreach (var decision in orderedDecisions)
        {
            switch (decision.DecisionKind)
            {
                case "ignore":
                    lines.Add($"        outbox.IgnoreDomainEvent<{decision.DomainEventType}>();");
                    break;
                case "translate" when decision.TranslatorTypeName is { Length: > 0 } translator:
                    lines.Add($"        outbox.TranslateDomainEvent<{decision.DomainEventType}, {translator}>();");
                    break;
                case "stage":
                    lines.Add($"        outbox.StageDomainEvent<{decision.DomainEventType}>();");
                    break;
            }
        }

        foreach (var contractEvent in orderedContractEvents)
        {
            lines.AddRange(SyncNaming.WrapArguments(
                $"outbox.Contracts.Register<{contractEvent.EventType}>(",
                [
                    $"\"{SyncNaming.EscapeLiteral(contractEvent.ContractName)}\"",
                    contractEvent.Version.ToString(CultureInfo.InvariantCulture),
                ],
                ");",
                "        "));
        }

        AppendOutboxFailurePolicies(lines, orderedPolicies);
        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one module's recurring job wiring class: reaction failure
    ///     policies, recurring job policies, and recurring job registration.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRecurringJobWiringDotnet(
        string module,
        string @namespace,
        LiteBusWiringSpec? liteBus = null)
    {
        var name = SyncNaming.ModulePascal(module);
        var className = $"{name}RecurringJobWiring";
        var orderedPolicies = (liteBus?.FailurePolicies ?? [])
            .OrderBy(entry => entry.RecordId, StringComparer.Ordinal)
            .ToList();
        var orderedJobs = (liteBus?.RecurringJobs ?? [])
            .OrderBy(entry => entry.JobId, StringComparer.Ordinal)
            .ToList();
        var usings = CollectUsings(@namespace, new GeneratedServices([], [], [], []), liteBus, orderedJobs, emitGeneratedCodeAttribute: true, includeModuleExtensionUsings: false);
        var lines = WiringFileLines(
            module,
            @namespace,
            usings,
            $"/// <summary>The generated recurring job wiring of the {module} module: its failure policies, job policies, and job registrations.</summary>",
            emitGeneratedCodeAttribute: true,
            className);

        lines.Add("    /// <summary>Every reaction and job failure policy declared for the module, in identifier order.</summary>");
        lines.Add($"    public static readonly IReadOnlyList<{name}ReactionFailurePolicyEntry> ReactionFailurePolicies =");
        lines.Add($"        new List<{name}ReactionFailurePolicyEntry>");
        lines.Add("    {");

        foreach (var policy in orderedPolicies)
        {
            lines.AddRange(FormatFailurePolicyEntry(policy, name));
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Every recurring job schedule and lease policy declared for the module, in identifier order.</summary>");
        lines.Add($"    public static readonly IReadOnlyList<{name}RecurringJobPolicyEntry> RecurringJobPolicies = new List<{name}RecurringJobPolicyEntry>");
        lines.Add("    {");

        foreach (var job in orderedJobs)
        {
            lines.AddRange(FormatRecurringJobPolicyEntry(job, name));
        }

        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Configures the module recurring jobs and lease policies on the LiteBus command builder.</summary>");
        lines.Add("    /// <param name=\"commands\">The command module builder.</param>");
        lines.Add("    public static void AddRecurringJobs(CommandModuleBuilder commands)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(commands);");
        AppendRecurringJobsBody(lines, orderedJobs);
        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders the focused wiring class for a module wiring or outbox wiring
    ///     request. The module wiring class owns DI registration, LiteBus
    ///     mediation, and producer verification; the outbox wiring class owns
    ///     harvest entries and outbox decisions. Refusal, message contract, and
    ///     recurring job wiring render through their own focused renderers.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="className">The generated class name.</param>
    /// <param name="emitGeneratedCodeAttribute">Whether to stamp <c>[GeneratedCode("LiteSpec.Cli", "7.0.0")]</c>.</param>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <param name="useCases">The module's declared use cases with their kinds.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <param name="services">Every generated service registration of the module.</param>
    /// <param name="liteBus">Optional record-derived LiteBus wiring.</param>
    /// <param name="isOutboxWiring">Whether the class renders outbox wiring instead of module wiring.</param>
    /// <param name="useStagedDomainEvents">Whether the outbox harvest reads <c>StagedDomainEvents</c> instead of <c>DomainEvents</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    internal static string RenderWiringClass(
        string module,
        string className,
        bool emitGeneratedCodeAttribute,
        IReadOnlyList<RefusalEntry> refusals,
        IReadOnlyList<WiredUseCase> useCases,
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus,
        bool isOutboxWiring = false,
        bool useStagedDomainEvents = true) =>
        isOutboxWiring
            ? RenderOutboxWiringDotnet(module, @namespace, services, liteBus, useStagedDomainEvents)
            : RenderModuleWiringDotnet(module, @namespace, services, liteBus);

    /// <summary>Maps a LiteSpec refusal category name to its LiteBus <c>RefusalKind</c> member and retryable flag.</summary>
    /// <param name="category">The category from <c>refusals.yaml</c>, or null.</param>
    /// <param name="status">The resolved HTTP status code, or null.</param>
    /// <returns>The <c>RefusalKind</c> property name and whether the refusal is retryable.</returns>
    internal static (string Kind, bool Retryable) RefusalKindOf(string? category, int? status) =>
        category switch
        {
            "not-found" or "gone" => ("NotFound", false),
            "conflict" => ("Conflict", false),
            "forbidden" => ("Denied", false),
            "rate-limited" or "unavailable" => ("Unavailable", true),
            "invalid-input" or "precondition" => ("Invalid", false),
            _ => status switch
            {
                404 or 410 => ("NotFound", false),
                409 => ("Conflict", false),
                403 => ("Denied", false),
                429 or 503 => ("Unavailable", true),
                _ => ("Invalid", false),
            },
        };

    /// <summary>Collects the sorted set of C# <c>using</c> namespaces needed by the rendered wiring class.</summary>
    /// <param name="namespace">The target namespace of the rendered wiring class.</param>
    /// <param name="services">The generated services descriptor.</param>
    /// <param name="liteBus">The optional LiteBus wiring specification.</param>
    /// <param name="orderedJobs">The ordered recurring job entries.</param>
    /// <param name="emitGeneratedCodeAttribute">Whether <c>[GeneratedCode]</c> is emitted.</param>
    /// <param name="includeModuleExtensionUsings">Whether the class emits the module-owned extension methods whose command contract and translator types need their namespaces.</param>
    /// <returns>The distinct, sorted using namespaces.</returns>
    private static List<string> CollectUsings(
        string @namespace,
        GeneratedServices services,
        LiteBusWiringSpec? liteBus,
        List<RecurringJobEntry> orderedJobs,
        bool emitGeneratedCodeAttribute,
        bool includeModuleExtensionUsings = true)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Linq",
            "System.Text.Json",
            "LiteBus.Commands",
            "LiteBus.Events",
            "LiteBus.Events.Abstractions",
            "LiteBus.Extensions.AspNetCore",
            "LiteBus.Messaging",
            "LiteBus.Messaging.Abstractions",
            "LiteBus.Outbox",
            "LiteBus.Outbox.Abstractions",
            "LiteBus.Queries",
            "LiteBus.Runtime.Abstractions",
            "Microsoft.Extensions.DependencyInjection",
        };

        if (emitGeneratedCodeAttribute)
        {
            usings.Add("System.CodeDom.Compiler");
        }

        if (orderedJobs.Count > 0)
        {
            usings.Add("LiteBus.Commands.Recurring");

            if (orderedJobs.Any(job => job.Cron is { Length: > 0 }))
            {
                usings.Add("LiteBus.Commands.Recurring.Schedules.Cron");
            }
        }

        if (services.Usings is { Count: > 0 })
        {
            foreach (var extra in services.Usings.Where(ns => !string.IsNullOrWhiteSpace(ns)))
            {
                usings.Add(extra);
            }
        }

        foreach (var service in services.Services)
        {
            AddOptionalNamespace(usings, NamespaceOfQualified(service.InterfaceName));
            AddOptionalNamespace(usings, NamespaceOfQualified(service.ImplementationName));
        }

        if (liteBus is not null)
        {
            AddOptionalNamespace(usings, liteBus.RefusalCodesNamespace);

            foreach (var decision in liteBus.OutboxDecisions)
            {
                AddOptionalNamespace(usings, decision.DomainEventNamespace);
                AddOptionalNamespace(usings, decision.TranslatorNamespace);
            }

            foreach (var contractEvent in liteBus.ContractEvents)
            {
                AddOptionalNamespace(usings, contractEvent.Namespace);
            }

            if (includeModuleExtensionUsings)
            {
                foreach (var commandContract in liteBus.CommandContracts)
                {
                    AddOptionalNamespace(usings, commandContract.Namespace);
                }

                foreach (var translator in liteBus.Translators)
                {
                    AddOptionalNamespace(usings, translator.DomainEventNamespace);
                    AddOptionalNamespace(usings, translator.TranslatorNamespace);
                }
            }

            foreach (var job in orderedJobs)
            {
                if (string.Equals(job.Kind, "recurring-command", StringComparison.Ordinal))
                {
                    AddOptionalNamespace(usings, job.JobNamespace);
                }

                if (job.BatchSourceType is { Length: > 0 })
                {
                    AddOptionalNamespace(usings, job.JobNamespace);
                }

                if (job.CanInstantiateCommand)
                {
                    AddOptionalNamespace(usings, job.PrimaryCommandNamespace);
                }
            }
        }

        usings.Remove(@namespace);
        return [.. usings];
    }

    /// <summary>The namespace portion of a qualified service type name (everything before the last dot), or null for a simple name or a generic type name.</summary>
    /// <param name="typeName">The service interface or implementation name as written.</param>
    /// <returns>The namespace, or null when the name carries none.</returns>
    private static string? NamespaceOfQualified(string typeName)
    {
        if (typeName.Contains('<', StringComparison.Ordinal))
        {
            return null;
        }

        var dot = typeName.LastIndexOf('.');

        return dot > 0 && dot < typeName.Length - 1 ? typeName[..dot] : null;
    }

    /// <summary>Adds a non-empty namespace string to the target <see cref="SortedSet{T}"/>.</summary>
    /// <param name="usings">The target namespace set.</param>
    /// <param name="candidate">The optional namespace candidate.</param>
    private static void AddOptionalNamespace(SortedSet<string> usings, string? candidate)
    {
        if (candidate is { Length: > 0 })
        {
            usings.Add(candidate);
        }
    }

    /// <summary>Builds the ordered list of refusal contributions from either the explicit LiteBus spec or the legacy refusal/problem lists.</summary>
    /// <param name="module">The owning module name.</param>
    /// <param name="orderedRefusals">The declared refusals sorted by code.</param>
    /// <param name="refusalConstNames">The constant member names keyed by refusal code.</param>
    /// <param name="orderedProblems">The refusal problem entries sorted by code.</param>
    /// <param name="liteBus">The optional LiteBus wiring specification.</param>
    /// <returns>The ordered refusal contribution entries.</returns>
    private static List<RefusalContributionEntry> BuildRefusalContributions(
        string module,
        List<RefusalEntry> orderedRefusals,
        IReadOnlyDictionary<string, string> refusalConstNames,
        List<RefusalProblemEntry> orderedProblems,
        LiteBusWiringSpec? liteBus)
    {
        if (liteBus is not null)
        {
            return [.. liteBus.Refusals.OrderBy(entry => entry.Code, StringComparer.Ordinal)];
        }

        var statusByCode = orderedProblems
            .GroupBy(entry => entry.Code, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Status, StringComparer.Ordinal);
        var entries = new List<RefusalContributionEntry>(orderedRefusals.Count);

        foreach (var refusal in orderedRefusals)
        {
            int? status = refusal.Status ?? (statusByCode.TryGetValue(refusal.Code, out var matchedStatus) ? matchedStatus : null);
            var (kind, retryable) = RefusalKindOf(category: null, status);

            entries.Add(new RefusalContributionEntry(
                refusal.Code,
                kind,
                refusal.Meaning,
                retryable,
                status,
                refusalConstNames[refusal.Code],
                module));
        }

        foreach (var problem in orderedProblems)
        {
            if (entries.Any(existing => string.Equals(existing.Code, problem.Code, StringComparison.Ordinal)))
            {
                continue;
            }

            var (kind, retryable) = RefusalKindOf(category: null, problem.Status);
            entries.Add(new RefusalContributionEntry(
                problem.Code,
                kind,
                problem.Meaning,
                retryable,
                problem.Status,
                ConstantName: null,
                Owner: problem.Owner));
        }

        return [.. entries.OrderBy(entry => entry.Code, StringComparer.Ordinal)];
    }

    /// <summary>Resolves the C# expression identifying a refusal code: constant reference when declared, else string literal.</summary>
    /// <param name="modulePascal">The PascalCase module name.</param>
    /// <param name="contribution">The refusal contribution entry.</param>
    /// <param name="liteBus">The optional LiteBus wiring specification.</param>
    /// <returns>The C# expression representing the refusal code.</returns>
    private static string RefusalCodeExpression(string modulePascal, RefusalContributionEntry contribution, LiteBusWiringSpec? liteBus)
    {
        if (contribution.ConstantName is { Length: > 0 } constantName
            && (liteBus is null || liteBus.RefusalCodesNamespace is { Length: > 0 }))
        {
            return $"{modulePascal}RefusalCodes.{constantName}";
        }

        return $"\"{SyncNaming.EscapeLiteral(contribution.Code)}\"";
    }

    /// <summary>Appends <c>UseReactionRetry</c> and <c>UseProcessorOptions</c> configuration derived from reaction <c>onFailure</c> policies.</summary>
    /// <param name="lines">The output lines list.</param>
    /// <param name="orderedPolicies">The failure policy entries sorted by identifier.</param>
    private static void AppendOutboxFailurePolicies(List<string> lines, List<FailurePolicyEntry> orderedPolicies)
    {
        var reactionPolicies = orderedPolicies
            .Where(policy => string.Equals(policy.SourceKind, "reaction", StringComparison.Ordinal))
            .ToList();

        if (reactionPolicies.Count == 0)
        {
            return;
        }

        var retryPolicies = reactionPolicies
            .Where(policy => string.Equals(policy.Mode, "retry", StringComparison.Ordinal))
            .ToList();

        if (retryPolicies.Count == 0)
        {
            lines.Add("        outbox.UseReactionRetry(retry => retry.Enabled = false);");
            return;
        }

        var maxAttempts = retryPolicies.Max(policy => policy.MaxAttempts ?? 3);
        var initialTicks = retryPolicies.Min(policy => policy.InitialDelayTicks ?? TimeSpan.FromSeconds(5).Ticks);
        var maxTicks = retryPolicies.Max(policy => policy.MaxDelayTicks ?? TimeSpan.FromMinutes(5).Ticks);

        if (maxTicks < initialTicks)
        {
            maxTicks = initialTicks;
        }

        var backoff = retryPolicies.Any(policy => string.Equals(policy.Backoff, "exponential", StringComparison.Ordinal))
            ? "RetryBackoff.Exponential"
            : "RetryBackoff.Fixed";

        lines.Add("        outbox.UseReactionRetry(retry =>");
        lines.Add("        {");
        lines.Add("            retry.Enabled = true;");
        lines.Add($"            retry.MaxAttempts = {maxAttempts.ToString(CultureInfo.InvariantCulture)};");
        lines.Add($"            retry.InitialDelay = {FormatTimeSpan(initialTicks)};");
        lines.Add($"            retry.MaxDelay = {FormatTimeSpan(maxTicks)};");
        lines.Add("            retry.UseJitter = true;");
        lines.Add("        });");
        lines.Add("        outbox.UseProcessorOptions(outbox.ProcessorOptions with");
        lines.Add("        {");
        lines.Add("            Retry = outbox.ProcessorOptions.Retry with");
        lines.Add("            {");
        lines.Add($"                MaxAttempts = {maxAttempts.ToString(CultureInfo.InvariantCulture)},");
        lines.Add($"                InitialDelay = {FormatTimeSpan(initialTicks)},");
        lines.Add($"                MaxDelay = {FormatTimeSpan(maxTicks)},");
        lines.Add($"                Backoff = {backoff},");
        lines.Add("                UseJitter = true,");
        lines.Add("            },");
        lines.Add("        });");
    }

    /// <summary>Appends recurring job registrations and, for scheduled jobs, <c>RecurringCommandHostOptions</c> configuration. A <c>recurring-command</c> job delegates to its generated registration type, which owns its command construction and options.</summary>
    /// <param name="lines">The output lines list.</param>
    /// <param name="orderedJobs">The recurring job entries sorted by identifier.</param>
    private static void AppendRecurringJobsBody(List<string> lines, List<RecurringJobEntry> orderedJobs)
    {
        foreach (var job in orderedJobs)
        {
            var failure = $"Configure{job.Folder}Options";

            if (string.Equals(job.Kind, "recurring-command", StringComparison.Ordinal))
            {
                lines.Add($"        {job.Folder}RecurringRegistration.Register(commands);");
            }
            else if (job.BatchSourceType is { Length: > 0 } batchSource)
            {
                lines.Add($"        commands.AddRecurringBatch<{batchSource}>({failure});");
            }
            else if (job.CanInstantiateCommand && job.PrimaryCommandType is { Length: > 0 } commandType && !job.RunAtStartup)
            {
                lines.Add($"        commands.AddRecurring(() => new {commandType}(), {failure}, _ => ExecutionIdentity.System);");
            }
            else
            {
                lines.Add($"        // Configure {SyncNaming.EscapeLiteral(job.JobId)} via {failure}(RecurringCommandHostOptions).");
            }
        }

        var scheduledJobs = orderedJobs
            .Where(job => !string.Equals(job.Kind, "recurring-command", StringComparison.Ordinal))
            .ToList();

        if (scheduledJobs.Count == 0)
        {
            return;
        }

        foreach (var job in scheduledJobs)
        {
            lines.Add("    }");
            lines.Add("");
            lines.Add($"    /// <summary>Configures recurring execution options for {SyncNaming.EscapeXml(job.JobId)}.</summary>");
            lines.Add("    /// <param name=\"options\">The recurring command host options.</param>");
            lines.Add($"    public static void Configure{job.Folder}Options(RecurringCommandHostOptions options)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(options);");
            lines.Add("        options.Enabled = true;");

            if (job.Cron is { Length: > 0 } cron)
            {
                var tzExpr = job.TimeZoneLiteral is { Length: > 0 } tz
                    ? $"TimeZoneInfo.FindSystemTimeZoneById(\"{SyncNaming.EscapeLiteral(tz)}\")"
                    : "TimeZoneInfo.Utc";
                lines.AddRange(SyncNaming.WrapArguments(
                    "options.Schedule = CronSchedules.FromExpression(",
                    [
                        $"\"{SyncNaming.EscapeLiteral(cron)}\"",
                        tzExpr,
                    ],
                    ");",
                    "        "));
            }
            else if (job.IntervalTicks is { } intervalTicks)
            {
                lines.Add($"        options.Interval = {FormatTimeSpan(intervalTicks)};");
            }

            if (job.LeaseName is { Length: > 0 } leaseName)
            {
                lines.Add("        options.RequireLease = true;");
                lines.Add($"        options.LeaseName = \"{SyncNaming.EscapeLiteral(leaseName)}\";");
            }

            if (job.ErrorBackoffTicks is { } errorBackoffTicks)
            {
                lines.Add($"        options.ErrorBackoff = {FormatTimeSpan(errorBackoffTicks)};");
            }
        }
    }

    /// <summary>Appends the startup composition check verifying that every registered reaction handler's subscribed event has a registered producer.</summary>
    /// <param name="lines">The output lines list.</param>
    /// <param name="className">The generated wiring class name whose assembly is checked.</param>
    private static void AppendVerifyEventProducers(List<string> lines, string className)
    {
        lines.Add("    /// <summary>Asserts at host composition startup that every registered reaction handler's subscribed event");
        lines.Add("    /// in this module has a registered producer or outbound outbox decision in the composed host.</summary>");
        lines.Add("    /// <param name=\"composition\">The composed LiteBus model across all modules.</param>");
        lines.Add("    public static void VerifyEventProducers(ICompositionModel composition)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(composition);");
        lines.Add("");
        lines.Add("        var producedTypes = new HashSet<Type>();");
        lines.Add("        var producedNames = new HashSet<string>(StringComparer.Ordinal);");
        lines.Add("");
        lines.Add("        foreach (var contract in composition.Contracts)");
        lines.Add("        {");
        lines.Add("            if (typeof(IEvent).IsAssignableFrom(contract.MessageType))");
        lines.Add("            {");
        lines.Add("                producedTypes.Add(contract.MessageType);");
        lines.Add("                if (contract.MessageType.FullName is { Length: > 0 } fullName)");
        lines.Add("                {");
        lines.Add("                    producedNames.Add(fullName);");
        lines.Add("                }");
        lines.Add("");
        lines.Add("                producedNames.Add(contract.MessageType.Name);");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        foreach (var section in composition.Sections)");
        lines.Add("        {");
        lines.Add("            if (!string.Equals(section.SectionName, \"outbox-domain-events\", StringComparison.Ordinal))");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            var root = JsonSerializer.SerializeToElement(section.GetData());");
        lines.Add("");
        lines.Add("            if (root.ValueKind != JsonValueKind.Object)");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            foreach (var prop in root.EnumerateObject())");
        lines.Add("            {");
        lines.Add("                if (!string.Equals(prop.Name, \"decisions\", StringComparison.OrdinalIgnoreCase)");
        lines.Add("                    || prop.Value.ValueKind != JsonValueKind.Array)");
        lines.Add("                {");
        lines.Add("                    continue;");
        lines.Add("                }");
        lines.Add("");
        lines.Add("                foreach (var decision in prop.Value.EnumerateArray())");
        lines.Add("                {");
        lines.Add("                    if (decision.ValueKind != JsonValueKind.Object)");
        lines.Add("                    {");
        lines.Add("                        continue;");
        lines.Add("                    }");
        lines.Add("");
        lines.Add("                    string? eventType = null;");
        lines.Add("                    string? kind = null;");
        lines.Add("");
        lines.Add("                    foreach (var field in decision.EnumerateObject())");
        lines.Add("                    {");
        lines.Add("                        if (string.Equals(field.Name, \"eventType\", StringComparison.OrdinalIgnoreCase))");
        lines.Add("                        {");
        lines.Add("                            eventType = field.Value.ValueKind == JsonValueKind.String ? field.Value.GetString() : field.Value.ToString();");
        lines.Add("                        }");
        lines.Add("                        else if (string.Equals(field.Name, \"kind\", StringComparison.OrdinalIgnoreCase))");
        lines.Add("                        {");
        lines.Add("                            kind = field.Value.ValueKind == JsonValueKind.String ? field.Value.GetString() : field.Value.ToString();");
        lines.Add("                        }");
        lines.Add("                    }");
        lines.Add("");
        lines.Add("                    if (!string.IsNullOrWhiteSpace(eventType)");
        lines.Add("                        && (string.Equals(kind, \"Stage\", StringComparison.OrdinalIgnoreCase)");
        lines.Add("                            || string.Equals(kind, \"PublishInProcess\", StringComparison.OrdinalIgnoreCase)))");
        lines.Add("                    {");
        lines.Add("                        producedNames.Add(eventType);");
        lines.Add("                    }");
        lines.Add("                }");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add($"        var moduleAssembly = typeof({className}).Assembly;");
        lines.Add("");
        lines.Add("        foreach (var handler in composition.Handlers)");
        lines.Add("        {");
        lines.Add("            if (handler.HandlerType.Assembly != moduleAssembly");
        lines.Add("                || handler.Indirect");
        lines.Add("                || !string.Equals(handler.Stage, \"Main\", StringComparison.OrdinalIgnoreCase)");
        lines.Add("                || handler.MessageType.IsInterface)");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            var isEventHandler = handler.HandlerType");
        lines.Add("                .GetInterfaces()");
        lines.Add("                .Any(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(IEventHandler<>));");
        lines.Add("");
        lines.Add("            if (!isEventHandler)");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            var subscribedFullName = handler.MessageType.FullName ?? handler.MessageType.Name;");
        lines.Add("");
        lines.Add("            if (InboundEventTypes.Contains(subscribedFullName) || InboundEventTypes.Contains(handler.MessageType.Name))");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            var hasProducer = producedTypes.Contains(handler.MessageType)");
        lines.Add("                || producedNames.Contains(subscribedFullName)");
        lines.Add("                || producedNames.Contains(handler.MessageType.Name);");
        lines.Add("");
        lines.Add("            if (!hasProducer)");
        lines.Add("            {");
        lines.Add("                throw new InvalidOperationException(");
        lines.Add("                    $\"Reaction handler '{handler.HandlerType.FullName}' subscribes to event '{subscribedFullName}', \" +");
        lines.Add("                    \"which has no registered producer or outbox contract in the composed host.\");");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("    }");
    }

    /// <summary>Formats one <see cref="FailurePolicyEntry"/> initialization line for <c>ReactionFailurePolicies</c>.</summary>
    /// <param name="policy">The failure policy entry.</param>
    /// <param name="moduleName">The PascalCase module name prefixing the entry record.</param>
    /// <returns>The formatted C# constructor expression lines.</returns>
    private static IReadOnlyList<string> FormatFailurePolicyEntry(FailurePolicyEntry policy, string moduleName)
    {
        var maxAttempts = policy.MaxAttempts is { } attempts ? attempts.ToString(CultureInfo.InvariantCulture) : "null";
        var initialDelay = policy.InitialDelayTicks is { } initial ? FormatTimeSpan(initial) : "null";
        var maxDelay = policy.MaxDelayTicks is { } max ? FormatTimeSpan(max) : "null";
        var backoff = FormatNullableString(policy.Backoff);
        var ifExhausted = FormatNullableString(policy.IfExhausted);
        var deadLetterAfter = policy.DeadLetterAfterTicks is { } after ? FormatTimeSpan(after) : "null";
        var deadLetterAction = FormatNullableString(policy.DeadLetterAction);
        var surfacesIn = FormatNullableString(policy.SurfacesIn);
        var runbook = FormatNullableString(policy.Runbook);

        return SyncNaming.WrapArguments(
            $"new {moduleName}ReactionFailurePolicyEntry(",
            [
                $"\"{SyncNaming.EscapeLiteral(policy.RecordId)}\"",
                $"\"{SyncNaming.EscapeLiteral(policy.SourceKind)}\"",
                $"\"{SyncNaming.EscapeLiteral(policy.Mode)}\"",
                maxAttempts,
                initialDelay,
                maxDelay,
                backoff,
                ifExhausted,
                deadLetterAfter,
                deadLetterAction,
                surfacesIn,
                runbook,
            ],
            "),",
            "        ");
    }

    /// <summary>Formats one <see cref="RecurringJobEntry"/> initialization line for <c>RecurringJobPolicies</c>.</summary>
    /// <param name="job">The recurring job entry.</param>
    /// <param name="moduleName">The PascalCase module name prefixing the entry record.</param>
    /// <returns>The formatted C# constructor expression lines.</returns>
    private static IReadOnlyList<string> FormatRecurringJobPolicyEntry(RecurringJobEntry job, string moduleName)
    {
        var interval = job.IntervalTicks is { } ticks ? FormatTimeSpan(ticks) : "null";
        var cron = FormatNullableString(job.Cron);
        var tz = FormatNullableString(job.TimeZoneLiteral);
        var runAtStartup = job.RunAtStartup ? "true" : "false";
        var leaseName = FormatNullableString(job.LeaseName);
        var leaseDuration = job.LeaseDurationTicks is { } leaseTicks ? FormatTimeSpan(leaseTicks) : "null";

        return SyncNaming.WrapArguments(
            $"new {moduleName}RecurringJobPolicyEntry(",
            [
                $"\"{SyncNaming.EscapeLiteral(job.JobId)}\"",
                interval,
                cron,
                tz,
                runAtStartup,
                leaseName,
                leaseDuration,
            ],
            "),",
            "        ");
    }

    /// <summary>Formats an optional string literal as either a quoted string or <c>null</c>.</summary>
    /// <param name="value">The optional string value.</param>
    /// <returns>A quoted C# string literal or <c>null</c>.</returns>
    private static string FormatNullableString(string? value) =>
        value is { Length: > 0 } ? $"\"{SyncNaming.EscapeLiteral(value)}\"" : "null";

    /// <summary>Formats a tick count as the cleanest <c>TimeSpan.From*</c> expression.</summary>
    /// <param name="ticks">The duration ticks.</param>
    /// <returns>The C# <c>TimeSpan</c> expression.</returns>
    internal static string FormatTimeSpan(long ticks)
    {
        if (ticks == 0)
        {
            return "TimeSpan.Zero";
        }

        if (ticks % TimeSpan.TicksPerDay == 0)
        {
            return $"TimeSpan.FromDays({(ticks / TimeSpan.TicksPerDay).ToString(CultureInfo.InvariantCulture)})";
        }

        if (ticks % TimeSpan.TicksPerHour == 0)
        {
            return $"TimeSpan.FromHours({(ticks / TimeSpan.TicksPerHour).ToString(CultureInfo.InvariantCulture)})";
        }

        if (ticks % TimeSpan.TicksPerMinute == 0)
        {
            return $"TimeSpan.FromMinutes({(ticks / TimeSpan.TicksPerMinute).ToString(CultureInfo.InvariantCulture)})";
        }

        if (ticks % TimeSpan.TicksPerSecond == 0)
        {
            return $"TimeSpan.FromSeconds({(ticks / TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture)})";
        }

        if (ticks % TimeSpan.TicksPerMillisecond == 0)
        {
            return $"TimeSpan.FromMilliseconds({(ticks / TimeSpan.TicksPerMillisecond).ToString(CultureInfo.InvariantCulture)})";
        }

        return $"TimeSpan.FromTicks({ticks.ToString(CultureInfo.InvariantCulture)}L)";
    }

    /// <summary>The refusal problem entries the refusal records state a status for, in code order.</summary>
    /// <param name="refusals">The module's declared refusals.</param>
    /// <returns>The refusal problem entries with a stated status.</returns>
    private static List<RefusalProblemEntry> RefusalProblemsOf(IReadOnlyList<RefusalEntry> refusals) =>
        [.. refusals
            .Where(entry => entry.Status is not null)
            .OrderBy(entry => entry.Code, StringComparer.Ordinal)
            .Select(entry => new RefusalProblemEntry(entry.Code, entry.Status!.Value, entry.Meaning, entry.Module))];

    /// <summary>The DI registration method name of one lifetime as written: Scoped, Singleton or Transient; any other value registers scoped.</summary>
    /// <param name="lifetime">The lifetime as written.</param>
    /// <returns>The registration method suffix.</returns>
    private static string LifetimeOf(string lifetime) => lifetime switch
    {
        "Singleton" => "Singleton",
        "Transient" => "Transient",
        _ => "Scoped",
    };

    /// <summary>The configuration section of one options registration: its stated section, else the kebab-case options type name without its Options suffix.</summary>
    /// <param name="options">The options registration.</param>
    /// <returns>The configuration section name.</returns>
    private static string SectionOf(OptionsRegistration options)
    {
        if (options.SectionName is { Length: > 0 } section)
        {
            return section;
        }

        var simple = SimpleNameOf(options.OptionsName);
        var stem = simple.EndsWith("Options", StringComparison.Ordinal) ? simple[..^"Options".Length] : simple;

        return SyncNaming.Kebab(stem);
    }

    /// <summary>The simple name of a type name as written: the last segment after any dot.</summary>
    /// <param name="typeName">The type name as written.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleNameOf(string typeName)
    {
        var dot = typeName.LastIndexOf('.');

        return dot >= 0 ? typeName[(dot + 1)..] : typeName;
    }
}

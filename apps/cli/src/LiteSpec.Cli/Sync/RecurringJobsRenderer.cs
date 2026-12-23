using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders recurring job output from the job records under
///     <c>Application/Jobs/{Job}/</c>: one
///     <c>internal static class {Job}RecurringRegistration</c> for scheduled and
///     <c>recurring-command</c> jobs, one <c>internal sealed class {Job}BatchSource</c>
///     implementing LiteBus 8.3's <c>IRecurringCommandBatchSource&lt;TCommand&gt;</c> when
///     the job declares <c>perTenant: true</c> or <c>scope: tenant</c>, one
///     <c>internal static class {Job}Schedule</c> of schedule constants plus a DI
///     registration hook for <c>fan-out-worker</c> jobs, and one
///     <c>internal sealed class {Job}FanOutWorker</c> when the job declares a structured
///     <c>selection</c> and/or literal <c>defaults</c>: the worker selects due identities
///     through the read context or a custom selection reader, builds the <c>runs</c>
///     command from each selected identity and the declared defaults, and dispatches it
///     through <c>ICommandMediator</c> under the system identity.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class RecurringJobsRenderer
{
    /// <summary>Resolved recurring job registration and optional per-tenant batch source specification.</summary>
    /// <param name="JobId">The job record identifier.</param>
    /// <param name="Title">The job title.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Folder">The PascalCase job folder name.</param>
    /// <param name="JobNamespace">The C# namespace under <c>Application.Jobs.{Folder}</c>.</param>
    /// <param name="Kind">The job kind (<c>scheduled</c>, <c>recurring-command</c>, or <c>fan-out-worker</c>).</param>
    /// <param name="Command">The target <c>runs</c> command descriptor, or null for a <c>fan-out-worker</c> job.</param>
    /// <param name="PerTenant">Whether the job runs per tenant via <c>IRecurringCommandBatchSource&lt;TCommand&gt;</c>.</param>
    /// <param name="IntervalTicks">The repeat interval in ticks, or null when cron or startup is used.</param>
    /// <param name="Cron">The cron expression, or null.</param>
    /// <param name="TimeZoneLiteral">The literal IANA time zone identifier, or null.</param>
    /// <param name="RunAtStartup">Whether the schedule runs the job once at host startup.</param>
    /// <param name="BatchSize">The configured batch size limit, or null.</param>
    /// <param name="LeaseName">The declared distributed lease name, or null.</param>
    /// <param name="ErrorBackoffTicks">Optional initial error backoff duration in ticks from <c>onFailure</c>.</param>
    /// <param name="ExtraUsings">Additional namespaces required by typed tenant parameters.</param>
    /// <param name="Selection">The resolved structured <c>selection</c> of the job, or null when the job declares none or a plain-string selection.</param>
    /// <param name="Defaults">The literal <c>defaults</c> values supplied to the dispatched command, or null when the job declares none.</param>
    public sealed record RecurringJobSpec(
        string JobId,
        string Title,
        string Module,
        string Folder,
        string JobNamespace,
        string Kind,
        ReactionDispatchRenderer.ResolvedCommand? Command,
        bool PerTenant,
        long? IntervalTicks,
        string? Cron,
        string? TimeZoneLiteral,
        bool RunAtStartup,
        int? BatchSize,
        string? LeaseName,
        long? ErrorBackoffTicks,
        IReadOnlyList<string> ExtraUsings,
        JobSelectionSpec? Selection = null,
        IReadOnlyList<JobDefaultValue>? Defaults = null);

    /// <summary>One literal default value a job record supplies to the command it dispatches.</summary>
    /// <param name="Name">The input name as written in <c>defaults</c>.</param>
    /// <param name="Literal">The generic C# literal text of the value: a quoted string, the number text, or <c>true</c>/<c>false</c>.</param>
    /// <param name="StringValue">The scalar text of the value used for text and typed-identifier conversions.</param>
    public sealed record JobDefaultValue(string Name, string Literal, string StringValue);

    /// <summary>The resolved structured <c>selection</c> of a job record: the entity it selects over and the translated predicate, ordering, and batch bound of one fan-out pass.</summary>
    /// <param name="SourceId">The aggregate or read-model identifier selected over.</param>
    /// <param name="IsReadModel">Whether the selection source is a read model rather than an aggregate.</param>
    /// <param name="EntityTypeName">The PascalCase entity type name selected over.</param>
    /// <param name="EntityNamespace">The namespace declaring the entity type.</param>
    /// <param name="Kind">The selection kind (<c>retention-cutoff</c>, <c>deadline</c>, or <c>custom-reader</c>), or null for a <c>where</c> selection.</param>
    /// <param name="Predicate">The translated C# predicate over <c>candidate</c>, or null when the pass selects without a predicate or through a custom reader.</param>
    /// <param name="OrderByProperty">The PascalCase ordering property, or null when the pass applies no ordering.</param>
    /// <param name="BatchSize">The maximum number of identities one pass selects.</param>
    /// <param name="UseEfCore">Whether the pass selects through EF Core instead of Marten.</param>
    /// <param name="ReadContextNamespace">The namespace declaring <c>IReadDbContext</c> under EF Core, or null under Marten.</param>
    /// <param name="UseQueryMethod">Whether <c>IReadDbContext</c> exposes <c>Query</c> instead of <c>Set</c>.</param>
    /// <param name="PortInterfaceName">The custom selection reader interface name, or null for a direct query.</param>
    /// <param name="PortNamespace">The namespace declaring <paramref name="PortInterfaceName" />, or null for a direct query.</param>
    /// <param name="ReaderMethod">The custom selection reader method name, or null for a direct query.</param>
    /// <param name="CutoffExpression">The cutoff expression built from the selection window, or null when no clock bound applies.</param>
    /// <param name="NeedsNowVariable">Whether the predicate reads the <c>now</c> variable the pass defines from its clock.</param>
    public sealed record JobSelectionSpec(
        string SourceId,
        bool IsReadModel,
        string EntityTypeName,
        string EntityNamespace,
        string? Kind,
        string? Predicate,
        string? OrderByProperty,
        int BatchSize,
        bool UseEfCore,
        string? ReadContextNamespace,
        bool UseQueryMethod,
        string? PortInterfaceName,
        string? PortNamespace,
        string? ReaderMethod,
        string? CutoffExpression,
        bool NeedsNowVariable);

    /// <summary>Inspection findings for hand-written files in one job folder.</summary>
    /// <param name="Suppressed">Whether a hand-written file replaces the generated type.</param>
    /// <param name="SuppressorPath">The absolute path of the suppressing file, or null.</param>
    /// <param name="Trigger">The audit suppression trigger, or null.</param>
    /// <param name="TypeName">The hand-written type name suppressing generation, or null.</param>
    /// <param name="TypeNamespace">The namespace declaring the hand-written type, or null.</param>
    private sealed record SuppressInspection(bool Suppressed, string? SuppressorPath, string? Trigger, string? TypeName = null, string? TypeNamespace = null);

    /// <summary>The member names the generated fan-out schedule class declares, matched against hand-written schedule companions.</summary>
    private static readonly string[] FanOutScheduleMembers =
    [
        "JobId",
        "Interval",
        "CronExpression",
        "TimeZoneId",
        "RunAtStartup",
        "BatchSize",
        "LeaseName",
        "Register",
    ];

    /// <summary>
    ///     Collects generated <c>{Job}RecurringRegistration.generated.cs</c> and optional
    ///     <c>{Job}BatchSource.generated.cs</c> files for every scheduled or
    ///     <c>recurring-command</c> <c>job</c> record that declares <c>runs</c> and a
    ///     <c>schedule</c> or <c>cadence</c>, plus the <c>{Job}Schedule.generated.cs</c>
    ///     constants for every <c>fan-out-worker</c> job record.
    /// </summary>
    /// <param name="model">The built project model holding the job records.</param>
    /// <param name="target">The validated <c>recurring-jobs</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        foreach (var job in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Job && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(job.Id, out _, out var module, out var name)
                || module is null
                || name.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(job.Id))
            {
                continue;
            }

            if (!TryReadSpec(model, target, job, module, name, out var spec, errors) || spec is null)
            {
                continue;
            }

            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var dir = Path.Combine(moduleFolder, "Application", "Jobs", spec.Folder);
            var bypass = SyncPlan.CurrentOptions.BypassSuppression;

            if (string.Equals(spec.Kind, "fan-out-worker", StringComparison.Ordinal))
            {
                var scheduleName = spec.Folder + "Schedule";
                var schedulePath = Path.Combine(dir, scheduleName + ".generated.cs");
                var scheduleInspection = InspectHandWrittenJobFile(
                    dir,
                    scheduleName,
                    FanOutScheduleMembers,
                    interfaceName: null,
                    commandTypeName: null);

                if (scheduleInspection.Suppressed && !bypass)
                {
                    RecordAudit(
                        model,
                        target.Kind,
                        module,
                        job.Id,
                        schedulePath,
                        "suppressed",
                        scheduleInspection.SuppressorPath ?? Path.Combine(dir, scheduleName + ".cs"),
                        scheduleInspection.Trigger ?? "non-partial-type",
                        $"Hand-written {scheduleName} suppresses the generated fan-out schedule.");
                }
                else
                {
                    files.Add(new SyncPlan.SyncedFile(schedulePath, RenderScheduleDotnet(spec)));
                }

                AddFanOutWorkerFile(model, target, spec, dir, module, files);
                continue;
            }

            if (!spec.PerTenant && FindCustomBatchJobFile(dir) is { } customBatchFile)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    job.Id,
                    Path.Combine(dir, spec.Folder + "RecurringRegistration.generated.cs"),
                    "shape-refused",
                    customBatchFile,
                    "shape-gate",
                    "Hand-written recurring batch job uses IRecurringCommandBatchSource or custom batch selection.");
                continue;
            }

            string? handWrittenBatchType = null;
            string? handWrittenBatchNamespace = null;

            if (spec.PerTenant)
            {
                var batchName = spec.Folder + "BatchSource";
                var batchPath = Path.Combine(dir, batchName + ".generated.cs");
                var batchInspection = InspectHandWrittenJobFile(
                    dir,
                    batchName,
                    ["CreateBatchAsync"],
                    interfaceName: "IRecurringCommandBatchSource",
                    commandTypeName: spec.Command?.MessageName);

                if (batchInspection.Suppressed && !bypass)
                {
                    handWrittenBatchType = batchInspection.TypeName;
                    handWrittenBatchNamespace = batchInspection.TypeNamespace;
                    RecordAudit(
                        model,
                        target.Kind,
                        module,
                        job.Id,
                        batchPath,
                        "suppressed",
                        batchInspection.SuppressorPath ?? Path.Combine(dir, batchName + ".cs"),
                        batchInspection.Trigger ?? "non-partial-type",
                        $"Hand-written {batchName} suppresses the generated batch source.");
                }
                else
                {
                    files.Add(new SyncPlan.SyncedFile(batchPath, RenderBatchSourceDotnet(spec)));
                }
            }

            var regName = spec.Folder + "RecurringRegistration";
            var regPath = Path.Combine(dir, regName + ".generated.cs");
            string[] regMembers = string.Equals(spec.Kind, "recurring-command", StringComparison.Ordinal)
                ? ["Register", "ConfigureOptions", "CreateCommand", "SystemIdentity"]
                : ["Register", "ConfigureOptions", "CreateCommand"];
            var regInspection = InspectHandWrittenJobFile(
                dir,
                regName,
                regMembers,
                interfaceName: null,
                commandTypeName: null);

            if (regInspection.Suppressed && !bypass)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    job.Id,
                    regPath,
                    "suppressed",
                    regInspection.SuppressorPath ?? Path.Combine(dir, regName + ".cs"),
                    regInspection.Trigger ?? "non-partial-type",
                    $"Hand-written {regName} suppresses the generated recurring registration.");
            }
            else
            {
                files.Add(new SyncPlan.SyncedFile(regPath, RenderRegistrationDotnet(spec, handWrittenBatchType, handWrittenBatchNamespace)));
            }

            AddFanOutWorkerFile(model, target, spec, dir, module, files);
        }
    }

    /// <summary>Adds the generated fan-out worker file of one job when the job declares a structured <c>selection</c> and/or literal <c>defaults</c> and its command builds from them, honoring a hand-written worker of the generated name.</summary>
    /// <param name="model">The built project model holding the job records.</param>
    /// <param name="target">The validated <c>recurring-jobs</c> sync target.</param>
    /// <param name="spec">The resolved recurring job specification.</param>
    /// <param name="dir">The absolute job folder path.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="files">The output list to append the generated file to.</param>
    private static void AddFanOutWorkerFile(
        ProjectModel model,
        SyncTarget target,
        RecurringJobSpec spec,
        string dir,
        string module,
        List<SyncPlan.SyncedFile> files)
    {
        if (spec.Selection is null && spec.Defaults is not { Count: > 0 })
        {
            return;
        }

        if (spec.Command is null
            || BuildCommandArguments(
                spec.Command,
                spec.Defaults,
                spec.Selection is not null ? "itemId" : null,
                spec.Selection) is null)
        {
            return;
        }

        var workerName = spec.Folder + "FanOutWorker";
        var workerPath = Path.Combine(dir, workerName + ".generated.cs");
        var inspection = InspectHandWrittenJobFile(
            dir,
            workerName,
            ["RunOnceAsync"],
            interfaceName: null,
            commandTypeName: null);

        if (inspection.Suppressed && !SyncPlan.CurrentOptions.BypassSuppression)
        {
            RecordAudit(
                model,
                target.Kind,
                module,
                spec.JobId,
                workerPath,
                "suppressed",
                inspection.SuppressorPath ?? Path.Combine(dir, workerName + ".cs"),
                inspection.Trigger ?? "non-partial-type",
                $"Hand-written {workerName} suppresses the generated fan-out worker.");
            return;
        }

        var useHandledClock = PlatformTypeLocator.UseHandledClockOf(model);
        files.Add(new SyncPlan.SyncedFile(workerPath, RenderFanOutWorkerDotnet(spec, useHandledClock)));
    }

    /// <summary>Renders the sealed <c>{Job}RecurringRegistration</c> class wiring the job onto LiteBus.</summary>
    /// <param name="spec">The resolved recurring job specification.</param>
    /// <param name="batchTypeName">The hand-written batch source type name to register when generation of the batch source was suppressed, or null to register the generated batch type.</param>
    /// <param name="batchNamespace">The namespace declaring <paramref name="batchTypeName" /> when it differs from the job namespace, or null.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderRegistrationDotnet(RecurringJobSpec spec, string? batchTypeName = null, string? batchNamespace = null)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var isRecurringCommand = string.Equals(spec.Kind, "recurring-command", StringComparison.Ordinal);
        var command = spec.Command
            ?? throw new InvalidOperationException(
                $"Recurring job '{spec.JobId}' declares kind '{spec.Kind}', which renders no command registration; declare a scheduled or recurring-command job with a runs command.");

        var kebab = Naming.Kebab(spec.Folder);
        var regName = spec.Folder + "RecurringRegistration";
        var batchName = batchTypeName is { Length: > 0 } ? batchTypeName : spec.Folder + "BatchSource";
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "LiteBus.Commands",
            "LiteBus.Commands.Recurring",
        };

        if (spec.Cron is { Length: > 0 })
        {
            usings.Add("LiteBus.Commands.Recurring.Schedules.Cron");
        }

        if (isRecurringCommand)
        {
            usings.Add("LiteBus.Messaging.Abstractions");
        }

        if (!spec.PerTenant)
        {
            usings.Add(command.InputsNamespace);
        }
        else if (batchNamespace is { Length: > 0 }
            && !string.Equals(batchNamespace, spec.JobNamespace, StringComparison.Ordinal))
        {
            usings.Add(batchNamespace);
        }

        usings.Remove(spec.JobNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.JobNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? $"Registers the {SyncNaming.EscapeXml(kebab)} recurring job ({SyncNaming.EscapeXml(spec.Title)})."
            : $"Registers the {SyncNaming.EscapeXml(kebab)} recurring job.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.JobId));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");

        if (isRecurringCommand)
        {
            lines.Add("[SingleInstancePass]");
        }

        lines.Add($"internal static class {regName}");
        lines.Add("{");
        lines.Add($"    /// <summary>Registers the {SyncNaming.EscapeXml(kebab)} recurring job on the LiteBus command module.</summary>");
        lines.Add("    /// <param name=\"commands\">The LiteBus command module builder.</param>");
        lines.Add("    public static void Register(CommandModuleBuilder commands)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(commands);");
        lines.Add("");

        if (spec.PerTenant)
        {
            lines.Add($"        commands.AddRecurringBatch<{batchName}>(ConfigureOptions);");
        }
        else if (isRecurringCommand)
        {
            lines.Add("        commands.AddRecurring(CreateCommand, ConfigureOptions, SystemIdentity);");
        }
        else
        {
            lines.Add("        commands.AddRecurring(CreateCommand, ConfigureOptions);");
        }

        lines.Add("    }");

        if (!spec.PerTenant)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Creates the <see cref=\"{command.MessageName}\"/> command dispatched on each pass.</summary>");
            lines.Add("    /// <returns>The command instance.</returns>");
            lines.Add($"    private static {command.MessageName} CreateCommand()");
            lines.Add("    {");

            var declaredDefaultArgs = spec.Defaults is { Count: > 0 }
                ? BuildCommandArguments(command, spec.Defaults, itemIdExpression: null, selection: null)
                : null;

            if (declaredDefaultArgs is not null)
            {
                var ctor = ReactionDispatchRenderer.BuildCommandConstruction(command, declaredDefaultArgs);
                lines.Add($"        return {ctor};");
            }
            else if (command.Inputs.All(input => !input.Required) && command.CanConstructWithDefaults)
            {
                var defaultArgs = command.Inputs.Select(_ => "default").ToList();
                var ctor = ReactionDispatchRenderer.BuildCommandConstruction(command, defaultArgs);
                lines.Add($"        return {ctor};");
            }
            else if (isRecurringCommand)
            {
                throw new InvalidOperationException(
                    $"Recurring job '{spec.JobId}' declares kind 'recurring-command' running '{command.MessageName}', which cannot be constructed from its declared inputs; declare a command with only optional inputs.");
            }
            else
            {
                lines.Add($"        {command.MessageName}? command = null;");
                var constructMessage = $"\"Recurring job '{SyncNaming.EscapeLiteral(spec.JobId)}' cannot construct {command.MessageName} from its declared inputs.\"";
                var constructLine = $"        return command ?? throw new InvalidOperationException({constructMessage});";

                if (constructLine.Length <= 140)
                {
                    lines.Add(constructLine);
                }
                else
                {
                    lines.Add("        return command ?? throw new InvalidOperationException(");
                    lines.Add($"            {constructMessage});");
                }
            }

            lines.Add("    }");
        }

        if (isRecurringCommand && !spec.PerTenant)
        {
            lines.Add("");
            lines.Add("    /// <summary>Computes the system mediation identity every pass sends under.</summary>");
            lines.Add($"    /// <param name=\"command\">The command built for the pass.</param>");
            lines.Add("    /// <returns>The system execution identity.</returns>");
            lines.Add($"    private static ExecutionIdentity SystemIdentity({command.MessageName} command)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(command);");
            lines.Add("        return ExecutionIdentity.System;");
            lines.Add("    }");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Configures the recurring command host options for {SyncNaming.EscapeXml(spec.JobId)}.</summary>");
        lines.Add("    /// <param name=\"options\">The recurring command host options.</param>");
        lines.Add("    private static void ConfigureOptions(RecurringCommandHostOptions options)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(options);");
        lines.Add("        options.Enabled = true;");

        if (spec.Cron is { Length: > 0 } cron)
        {
            var tzExpr = spec.TimeZoneLiteral is { Length: > 0 } tz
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
        else if (spec.IntervalTicks is { } intervalTicks)
        {
            lines.Add($"        options.Interval = {ModuleWiringRenderer.FormatTimeSpan(intervalTicks)};");
        }

        if (spec.LeaseName is { Length: > 0 } leaseName)
        {
            lines.Add("        options.RequireLease = true;");
            lines.Add($"        options.LeaseName = \"{SyncNaming.EscapeLiteral(leaseName)}\";");
        }

        if (spec.ErrorBackoffTicks is { } errorBackoffTicks)
        {
            lines.Add($"        options.ErrorBackoff = {ModuleWiringRenderer.FormatTimeSpan(errorBackoffTicks)};");
        }

        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the sealed <c>{Job}BatchSource</c> implementing <c>IRecurringCommandBatchSource&lt;TCommand&gt;</c> for per-tenant jobs.</summary>
    /// <param name="spec">The resolved recurring job specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderBatchSourceDotnet(RecurringJobSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var command = spec.Command
            ?? throw new InvalidOperationException(
                $"Recurring job '{spec.JobId}' declares kind '{spec.Kind}', which renders no batch source; declare a per-tenant scheduled job with a runs command.");

        var kebab = Naming.Kebab(spec.Folder);
        var batchName = spec.Folder + "BatchSource";
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            "LiteBus.Commands.Recurring",
            command.InputsNamespace,
        };

        foreach (var extra in spec.ExtraUsings)
        {
            usings.Add(extra);
        }

        usings.Remove(spec.JobNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.JobNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? $"Enumerates tenants and builds per-tenant commands for the {SyncNaming.EscapeXml(kebab)} recurring job ({SyncNaming.EscapeXml(spec.Title)})."
            : $"Enumerates tenants and builds per-tenant commands for the {SyncNaming.EscapeXml(kebab)} recurring job.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.JobId));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"internal sealed class {batchName} : IRecurringCommandBatchSource<{command.MessageName}>");
        lines.Add("{");
        lines.Add("    /// <summary>The recurring tenant source enumerated on each pass.</summary>");
        lines.Add("    private readonly IRecurringTenantSource _tenantSource;");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{batchName}\"/> class.</summary>");
        lines.Add("    /// <param name=\"tenantSource\">The recurring tenant source.</param>");
        lines.Add($"    public {batchName}(IRecurringTenantSource tenantSource)");
        lines.Add("    {");
        lines.Add("        _tenantSource = tenantSource ?? throw new ArgumentNullException(nameof(tenantSource));");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public async Task<RecurringCommandBatch<{command.MessageName}>> CreateBatchAsync(CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add($"        var items = new List<{command.MessageName}>();");
        lines.Add("        var hasMoreWork = false;");
        lines.Add("");
        lines.Add("        await foreach (var tenantId in _tenantSource.GetTenantsAsync(cancellationToken).ConfigureAwait(false))");
        lines.Add("        {");

        if (spec.BatchSize is { } batchSize)
        {
            lines.Add($"            if (items.Count >= {batchSize.ToString(CultureInfo.InvariantCulture)})");
            lines.Add("            {");
            lines.Add("                hasMoreWork = true;");
            lines.Add("                break;");
            lines.Add("            }");
            lines.Add("");
        }

        EmitTenantCommandBuild(command, lines, spec.Defaults);
        lines.Add("");
        lines.Add("            if (command is not null)");
        lines.Add("            {");
        lines.Add("                items.Add(command);");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add($"        return RecurringCommandBatch<{command.MessageName}>.From(items, hasMoreWork);");
        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the static <c>{Job}Schedule</c> constants and DI registration hook for a <c>fan-out-worker</c> job.</summary>
    /// <param name="spec">The resolved recurring job specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderScheduleDotnet(RecurringJobSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var kebab = Naming.Kebab(spec.Folder);
        var scheduleName = spec.Folder + "Schedule";
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            "using System;",
            "using Microsoft.Extensions.DependencyInjection;",
            "using Microsoft.Extensions.Hosting;",
            "",
        };

        lines.Add($"namespace {spec.JobNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? $"The schedule constants of the {SyncNaming.EscapeXml(kebab)} fan-out worker job ({SyncNaming.EscapeXml(spec.Title)})."
            : $"The schedule constants of the {SyncNaming.EscapeXml(kebab)} fan-out worker job.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.JobId));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"internal static class {scheduleName}");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the job record identifier.</summary>");
        lines.Add($"    public const string JobId = \"{SyncNaming.EscapeLiteral(spec.JobId)}\";");

        if (spec.IntervalTicks is { } intervalTicks)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets the repeat interval between worker passes.</summary>");
            lines.Add($"    public static readonly TimeSpan Interval = {ModuleWiringRenderer.FormatTimeSpan(intervalTicks)};");
        }

        if (spec.Cron is { Length: > 0 } cron)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets the cron expression aligning worker passes to wall-clock occurrences.</summary>");
            lines.Add($"    public const string CronExpression = \"{SyncNaming.EscapeLiteral(cron)}\";");
        }

        if (spec.TimeZoneLiteral is { Length: > 0 } timeZone)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets the IANA time zone identifier the cron schedule reads in.</summary>");
            lines.Add($"    public const string TimeZoneId = \"{SyncNaming.EscapeLiteral(timeZone)}\";");
        }

        lines.Add("");
        lines.Add("    /// <summary>Gets a value indicating whether the worker runs once at host startup.</summary>");
        lines.Add($"    public const bool RunAtStartup = {(spec.RunAtStartup ? "true" : "false")};");

        if (spec.BatchSize is { } batchSize)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets the maximum number of records one worker pass fans out across.</summary>");
            lines.Add($"    public const int BatchSize = {batchSize.ToString(CultureInfo.InvariantCulture)};");
        }

        if (spec.LeaseName is { Length: > 0 } leaseName)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets the distributed lease name keeping one worker pass in flight at a time.</summary>");
            lines.Add($"    public const string LeaseName = \"{SyncNaming.EscapeLiteral(leaseName)}\";");
        }

        lines.Add("");
        lines.Add("    /// <summary>Registers the hand-written fan-out worker as a hosted service.</summary>");
        lines.Add("    /// <typeparam name=\"TWorker\">The hand-written background worker type owning the fan-out work.</typeparam>");
        lines.Add("    /// <param name=\"services\">The service collection to register the worker on.</param>");
        lines.Add("    public static void Register<TWorker>(IServiceCollection services)");
        lines.Add("        where TWorker : BackgroundService");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(services);");
        lines.Add("        services.AddHostedService<TWorker>();");
        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the sealed <c>{Job}FanOutWorker</c> running one complete fan-out pass: select due identities, build the target command from each identity and the declared defaults, and dispatch it through <c>ICommandMediator</c>.</summary>
    /// <param name="spec">The resolved recurring job specification.</param>
    /// <param name="useHandledClock">Whether the platform declares <c>IHandledClock</c>; false reads the current instant through an injected <c>TimeProvider</c> instead.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    /// <exception cref="InvalidOperationException">The job declares no command, or its command cannot be constructed from the selection and defaults.</exception>
    public static string RenderFanOutWorkerDotnet(RecurringJobSpec spec, bool useHandledClock = true)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var command = spec.Command
            ?? throw new InvalidOperationException(
                $"Recurring job '{spec.JobId}' declares kind '{spec.Kind}', which renders no fan-out worker; declare a runs command with a structured selection or defaults.");

        var selection = spec.Selection;
        var workerName = spec.Folder + "FanOutWorker";
        var kebab = Naming.Kebab(spec.Folder);
        var rootNamespace = spec.JobNamespace.Split('.')[0];
        var needsClock = selection is not null && (selection.NeedsNowVariable || selection.CutoffExpression is not null);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Messaging.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            command.InputsNamespace,
        };

        if (selection is not null)
        {
            usings.Add("System.Linq");
        }

        if (selection is { PortInterfaceName: not null, PortNamespace: { } portNamespace })
        {
            usings.Add(portNamespace);
        }
        else if (selection is not null)
        {
            if (selection.UseEfCore)
            {
                usings.Add("Microsoft.EntityFrameworkCore");
            }
            else
            {
                usings.Add("Marten");
            }

            usings.Add(selection.EntityNamespace);

            if (selection.ReadContextNamespace is { Length: > 0 } readNamespace)
            {
                usings.Add(readNamespace);
            }
        }

        if (needsClock && useHandledClock)
        {
            usings.Add(rootNamespace + ".Platform.Persistence.Clock");
        }

        usings.Remove(spec.JobNamespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.JobNamespace};");
        lines.Add("");

        var summary = spec.Title.Length > 0
            ? $"Runs one fan-out pass of the {SyncNaming.EscapeXml(kebab)} recurring job ({SyncNaming.EscapeXml(spec.Title)})."
            : $"Runs one fan-out pass of the {SyncNaming.EscapeXml(kebab)} recurring job.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.JobId));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"internal sealed class {workerName}");
        lines.Add("{");

        var sourceField = "none";
        var sourceParameter = "none";
        var sourceCreate = "none = throw new ArgumentNullException(nameof(none));";

        if (selection is { PortInterfaceName: { } portInterface })
        {
            sourceField = portInterface + " _selection";
            sourceParameter = portInterface + " selection";
            sourceCreate = "_selection = selection ?? throw new ArgumentNullException(nameof(selection));";
        }
        else if (selection is { UseEfCore: true })
        {
            sourceField = "IReadDbContext _readContext";
            sourceParameter = "IReadDbContext readContext";
            sourceCreate = "_readContext = readContext ?? throw new ArgumentNullException(nameof(readContext));";
        }
        else if (selection is not null)
        {
            sourceField = "IQuerySession _session";
            sourceParameter = "IQuerySession session";
            sourceCreate = "_session = session ?? throw new ArgumentNullException(nameof(session));";
        }

        if (selection is not null)
        {
            lines.Add($"    private readonly {sourceField};");
        }

        lines.Add("    private readonly ICommandMediator _commands;");

        if (needsClock)
        {
            lines.Add(useHandledClock
                ? "    private readonly IHandledClock _handledClock;"
                : "    private readonly TimeProvider _timeProvider;");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{workerName}\"/> class.</summary>");

        if (selection is { PortInterfaceName: not null })
        {
            lines.Add("    /// <param name=\"selection\">The selection reader returning due identities.</param>");
        }
        else if (selection is { UseEfCore: true })
        {
            lines.Add("    /// <param name=\"readContext\">The EF Core read context selecting due identities.</param>");
        }
        else if (selection is not null)
        {
            lines.Add("    /// <param name=\"session\">The Marten query session selecting due identities.</param>");
        }

        lines.Add("    /// <param name=\"commands\">The command mediator dispatching each built command.</param>");

        if (needsClock)
        {
            lines.Add(useHandledClock
                ? "    /// <param name=\"handledClock\">The clock providing the current instant.</param>"
                : "    /// <param name=\"timeProvider\">The time provider providing the current instant.</param>");
        }

        lines.Add($"    public {workerName}(");

        if (selection is not null)
        {
            lines.Add($"        {sourceParameter},");
        }

        lines.Add("        ICommandMediator commands" + (needsClock ? "," : ")"));

        if (needsClock)
        {
            lines.Add(useHandledClock ? "        IHandledClock handledClock)" : "        TimeProvider timeProvider)");
        }

        lines.Add("    {");

        if (selection is not null)
        {
            lines.Add($"        {sourceCreate}");
        }

        lines.Add("        _commands = commands ?? throw new ArgumentNullException(nameof(commands));");

        if (needsClock)
        {
            lines.Add(useHandledClock
                ? "        _handledClock = handledClock ?? throw new ArgumentNullException(nameof(handledClock));"
                : "        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Runs one fan-out pass, dispatching the target command once per selected identity.</summary>");
        lines.Add("    /// <param name=\"cancellationToken\">Cancels the pass.</param>");
        lines.Add("    /// <returns>The number of commands dispatched.</returns>");
        lines.Add("    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)");
        lines.Add("    {");

        var arguments = BuildCommandArguments(
            command,
            spec.Defaults,
            selection is not null ? "itemId" : null,
            selection)
            ?? throw new InvalidOperationException(
                $"Recurring job '{spec.JobId}' running '{command.MessageName}' cannot be constructed from its selection and defaults; declare a defaults entry for every required input the selection does not identify.");
        var construction = ReactionDispatchRenderer.BuildCommandConstruction(command, arguments);

        if (selection is null)
        {
            lines.Add("        var settings = new CommandMediationSettings { Identity = ExecutionIdentity.System };");
            lines.Add("");
            lines.Add($"        await _commands.SendAsync({construction}, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("");
            lines.Add("        return 1;");
        }
        else
        {
            if (selection.NeedsNowVariable)
            {
                lines.Add(useHandledClock ? "        var now = _handledClock.Now;" : "        var now = _timeProvider.GetUtcNow();");
                lines.Add("");
            }

            if (selection.CutoffExpression is { Length: > 0 } cutoff)
            {
                lines.Add($"        var cutoff = {cutoff};");
                lines.Add("");
            }

            lines.Add($"        var batchSize = {selection.BatchSize.ToString(CultureInfo.InvariantCulture)};");

            if (selection.PortInterfaceName is not null && selection.ReaderMethod is { } readerMethod)
            {
                var cutoffArgument = selection.CutoffExpression is not null ? "cutoff" : useHandledClock ? "_handledClock.Now" : "_timeProvider.GetUtcNow()";
                lines.Add($"        var ids = await _selection.{readerMethod}({cutoffArgument}, batchSize, cancellationToken).ConfigureAwait(false);");
            }
            else if (selection.UseEfCore)
            {
                var sourceMethod = selection.UseQueryMethod ? "Query" : "Set";
                lines.Add($"        var ids = await _readContext.{sourceMethod}<{selection.EntityTypeName}>().AsNoTracking()");
                AddSelectionQueryLines(selection, lines);
            }
            else
            {
                lines.Add($"        var ids = await _session.Query<{selection.EntityTypeName}>()");
                AddSelectionQueryLines(selection, lines);
            }

            lines.Add("");
            lines.Add("        var settings = new CommandMediationSettings { Identity = ExecutionIdentity.System };");
            lines.Add("        var processed = 0;");
            lines.Add("");
            lines.Add("        foreach (var itemId in ids)");
            lines.Add("        {");
            lines.Add($"            await _commands.SendAsync({construction}, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("            processed++;");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return processed;");
        }

        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Appends the predicate, ordering, bound, and identity projection of one direct selection query.</summary>
    /// <param name="selection">The resolved structured selection.</param>
    /// <param name="lines">The generated method lines list.</param>
    private static void AddSelectionQueryLines(JobSelectionSpec selection, List<string> lines)
    {
        if (selection.Predicate is { Length: > 0 } predicate)
        {
            lines.Add("            .Where(candidate =>");
            lines.Add($"                {predicate})");
        }

        if (selection.OrderByProperty is { Length: > 0 } orderBy)
        {
            lines.Add($"            .OrderBy(candidate => candidate.{orderBy})");
        }

        lines.Add("            .Take(batchSize)");
        lines.Add("            .Select(candidate => candidate.Id)");
        lines.Add("            .ToListAsync(cancellationToken)");
        lines.Add("            .ConfigureAwait(false);");
    }

    /// <summary>Builds one C# argument expression per command input from the selection identity and the declared defaults, or null when a required input binds from neither.</summary>
    /// <param name="command">The resolved dispatched command contract.</param>
    /// <param name="defaults">The literal <c>defaults</c> values of the job, or null.</param>
    /// <param name="itemIdExpression">The expression carrying one selected identity, or null for a single dispatch.</param>
    /// <param name="selection">The resolved structured selection identifying the selected entity, or null.</param>
    /// <param name="targetInputName">The declared name of the input carrying the selected identity, or null.</param>
    /// <returns>One argument expression per input in record order, or null when a required input is unbound.</returns>
    internal static List<string>? BuildCommandArguments(
        ReactionDispatchRenderer.ResolvedCommand command,
        IReadOnlyList<JobDefaultValue>? defaults,
        string? itemIdExpression,
        JobSelectionSpec? selection,
        string? targetInputName = null)
    {
        var selectionIndex = -1;

        if (itemIdExpression is not null)
        {
            if (targetInputName is { Length: > 0 } declaredTarget)
            {
                selectionIndex = IndexOfInput(command, input => string.Equals(input.Name, declaredTarget, StringComparison.Ordinal));
            }

            if (selectionIndex < 0 && selection is not null)
            {
                selectionIndex = IndexOfInput(
                    command,
                    input => input.Identifies is not null
                        && string.Equals(Naming.StripFragment(input.Identifies), selection.SourceId, StringComparison.Ordinal));
            }

            if (selectionIndex < 0 && selection is not null)
            {
                var expectedName = selection.EntityTypeName + "Id";
                selectionIndex = IndexOfInput(
                    command,
                    input => string.Equals(SyncNaming.Pascal(input.Name), expectedName, StringComparison.Ordinal));
            }

            if (selectionIndex < 0)
            {
                var requiredIdInputs = command.Inputs
                    .Select((input, index) => (input, index))
                    .Where(pair => pair.input.Required && string.Equals(pair.input.Type, "id", StringComparison.Ordinal))
                    .ToList();

                if (requiredIdInputs.Count == 1)
                {
                    selectionIndex = requiredIdInputs[0].index;
                }
            }
        }

        var arguments = new List<string>();

        foreach (var (input, index) in command.Inputs.Select((input, index) => (input, index)))
        {
            if (index == selectionIndex)
            {
                arguments.Add(itemIdExpression!);
            }
            else if (FindDefaultValue(defaults, input.Name) is { } declared)
            {
                arguments.Add(DefaultLiteralForInput(declared, input));
            }
            else if (!input.Required)
            {
                arguments.Add("default");
            }
            else
            {
                return null;
            }
        }

        return arguments;
    }

    /// <summary>Returns the zero-based index of the first command input matching <paramref name="predicate" />, or -1 when none matches.</summary>
    /// <param name="command">The resolved dispatched command contract.</param>
    /// <param name="predicate">The input match predicate.</param>
    /// <returns>The matching input index, or -1.</returns>
    private static int IndexOfInput(ReactionDispatchRenderer.ResolvedCommand command, Func<ScaffoldPlan.ScaffoldInput, bool> predicate)
    {
        for (var index = 0; index < command.Inputs.Count; index++)
        {
            if (predicate(command.Inputs[index]))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Finds the declared default value named <paramref name="inputName" />, matched without regard to case.</summary>
    /// <param name="defaults">The declared default values, or null.</param>
    /// <param name="inputName">The command input name as written in the record.</param>
    /// <returns>The declared default value, or null.</returns>
    internal static JobDefaultValue? FindDefaultValue(IReadOnlyList<JobDefaultValue>? defaults, string inputName)
    {
        if (defaults is null)
        {
            return null;
        }

        foreach (var candidate in defaults)
        {
            if (string.Equals(candidate.Name, inputName, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Converts one declared default value to the C# literal its input type takes: typed identifiers parse from their text, text inputs take the quoted scalar, and other inputs take the literal as written.</summary>
    /// <param name="value">The declared default value.</param>
    /// <param name="input">The command input the value supplies.</param>
    /// <returns>The C# argument expression.</returns>
    internal static string DefaultLiteralForInput(JobDefaultValue value, ScaffoldPlan.ScaffoldInput input)
    {
        var quoted = value.Literal.Length > 0 && value.Literal[0] == '"';

        if (string.Equals(input.Type, "id", StringComparison.Ordinal) && quoted)
        {
            var idType = input.Identifies is not null ? ScaffoldNaming.IdType(input.Identifies) : "Guid";
            return string.Equals(idType, "Guid", StringComparison.Ordinal)
                ? $"Guid.Parse(\"{SyncNaming.EscapeLiteral(value.StringValue)}\")"
                : $"{idType}.Parse(\"{SyncNaming.EscapeLiteral(value.StringValue)}\", null)";
        }

        if (string.Equals(input.Type, "text", StringComparison.Ordinal) && !quoted)
        {
            return $"\"{SyncNaming.EscapeLiteral(value.StringValue)}\"";
        }

        return value.Literal;
    }

    /// <summary>Translates one declared <c>where</c> predicate to a C# predicate over the candidate parameter: field identifiers become candidate properties, single-quoted text becomes a C# string literal, and <c>now</c> becomes the supplied clock expression.</summary>
    /// <param name="where">The predicate text as written in the record.</param>
    /// <param name="candidateName">The lambda parameter name the predicate filters on.</param>
    /// <param name="nowExpression">The C# expression <c>now</c> translates to.</param>
    /// <param name="error">The refusal reason when the predicate carries a character outside the closed predicate alphabet, or null.</param>
    /// <returns>The translated predicate, or null when refused.</returns>
    internal static string? TranslateWherePredicate(string where, string candidateName, string nowExpression, out string? error)
    {
        error = null;

        foreach (var character in where)
        {
            if (!char.IsLetterOrDigit(character)
                && character is not ('_' or '.' or '<' or '>' or '=' or '!' or '&' or '|' or '(' or ')' or ',' or '\'' or '"' or '-' or '+' or '%' or ' ' or '\t'))
            {
                error = $"the predicate '{where}' carries the unsupported character '{character}'";
                return null;
            }
        }

        var segments = System.Text.RegularExpressions.Regex.Split(where, "'([^']*)'");
        var builder = new System.Text.StringBuilder();

        for (var index = 0; index < segments.Length; index++)
        {
            if (index % 2 == 1)
            {
                builder.Append('"').Append(SyncNaming.EscapeLiteral(segments[index])).Append('"');
                continue;
            }

            builder.Append(System.Text.RegularExpressions.Regex.Replace(
                segments[index],
                @"(?<![\w.])[A-Za-z_][A-Za-z0-9_]*",
                match =>
                {
                    var identifier = match.Value;

                    if (string.Equals(identifier, "now", StringComparison.Ordinal))
                    {
                        return nowExpression;
                    }

                    if (identifier is "true" or "false" or "null"
                        || string.Equals(identifier, candidateName, StringComparison.Ordinal))
                    {
                        return identifier;
                    }

                    return candidateName + "." + SyncNaming.Pascal(identifier);
                }));
        }

        return builder.ToString();
    }

    /// <summary>Translates one declared <c>where</c> predicate, refusing an unsupported character with <see cref="InvalidOperationException" />.</summary>
    /// <param name="where">The predicate text as written in the record.</param>
    /// <param name="candidateName">The lambda parameter name the predicate filters on.</param>
    /// <param name="nowExpression">The C# expression <c>now</c> translates to.</param>
    /// <returns>The translated predicate.</returns>
    /// <exception cref="InvalidOperationException">The predicate carries a character outside the closed predicate alphabet.</exception>
    internal static string TranslateWherePredicate(string where, string candidateName, string nowExpression) =>
        TranslateWherePredicate(where, candidateName, nowExpression, out var error) is { } translated
            ? translated
            : throw new InvalidOperationException(error);

    /// <summary>Reads the literal scalar entries of one <c>defaults</c> object in declaration order.</summary>
    /// <param name="node">The <c>defaults</c> JSON object.</param>
    /// <param name="ownerId">The owning record identifier named in a refusal.</param>
    /// <param name="defaults">The declared default values when the object is valid.</param>
    /// <param name="error">The refusal reason when an entry is not a literal scalar, or null.</param>
    /// <returns>True when every entry is a literal scalar; otherwise false.</returns>
    internal static bool TryReadDefaults(JsonElement node, string ownerId, out List<JobDefaultValue> defaults, out string? error)
    {
        defaults = [];
        error = null;

        if (node.ValueKind != JsonValueKind.Object)
        {
            error = $"Record '{ownerId}' declares defaults that are not an object of literal scalar values.";
            return false;
        }

        foreach (var property in node.EnumerateObject())
        {
            switch (property.Value.ValueKind)
            {
                case JsonValueKind.String:
                    var text = property.Value.GetString() ?? "";
                    defaults.Add(new JobDefaultValue(property.Name, $"\"{SyncNaming.EscapeLiteral(text)}\"", text));
                    break;
                case JsonValueKind.Number:
                    var number = property.Value.GetRawText();
                    defaults.Add(new JobDefaultValue(property.Name, number, number));
                    break;
                case JsonValueKind.True:
                    defaults.Add(new JobDefaultValue(property.Name, "true", "true"));
                    break;
                case JsonValueKind.False:
                    defaults.Add(new JobDefaultValue(property.Name, "false", "false"));
                    break;
                default:
                    error = $"Record '{ownerId}' defaults entry '{property.Name}' is not a literal scalar value; declare a string, number, or boolean literal.";
                    return false;
            }
        }

        return true;
    }

    /// <summary>Whether the job record declares a structured object <c>selection</c> rather than a plain string or none.</summary>
    /// <param name="job">The source job record.</param>
    /// <returns>True when <c>selection</c> is a JSON object.</returns>
    private static bool HasStructuredSelection(Record job) =>
        job.Raw.ValueKind == JsonValueKind.Object
        && job.Raw.TryGetProperty(RecordFields.Selection, out var selection)
        && selection.ValueKind == JsonValueKind.Object;

    /// <summary>Emits default command construction for a tenant loop when all required inputs can bind from <c>tenantId</c> and the declared <c>defaults</c>.</summary>
    /// <param name="command">The resolved dispatched command contract.</param>
    /// <param name="lines">The generated method lines list.</param>
    /// <param name="defaults">The literal <c>defaults</c> values of the job, or null.</param>
    private static void EmitTenantCommandBuild(ReactionDispatchRenderer.ResolvedCommand command, List<string> lines, IReadOnlyList<JobDefaultValue>? defaults = null)
    {
        var requiredInputs = command.Inputs.Where(input => input.Required).ToList();
        var defaultsBindAllRequired = requiredInputs.All(input => FindDefaultValue(defaults, input.Name) is not null);

        string NonTenantArgument(ScaffoldPlan.ScaffoldInput input) =>
            FindDefaultValue(defaults, input.Name) is { } declared
                ? DefaultLiteralForInput(declared, input)
                : "default";

        if ((requiredInputs.Count == 0 || defaultsBindAllRequired)
            && (command.CanConstructWithDefaults || defaultsBindAllRequired))
        {
            var args = command.Inputs.Select(NonTenantArgument).ToList();
            var ctor = ReactionDispatchRenderer.BuildCommandConstruction(command, args);
            lines.Add($"            {command.MessageName}? command = {ctor};");
            return;
        }

        if (requiredInputs.Count == 1
            && command.CanConstructWithDefaults
            && ReactionDispatchRenderer.IsTenantField(requiredInputs[0].Name, requiredInputs[0].Identifies))
        {
            var tenantInput = requiredInputs[0];

            if (tenantInput.Type == "text")
            {
                var args = command.Inputs.Select(i => ReferenceEquals(i, tenantInput) ? "tenantId" : NonTenantArgument(i)).ToList();
                var ctor = ReactionDispatchRenderer.BuildCommandConstruction(command, args);
                lines.Add($"            {command.MessageName}? command = {ctor};");
                return;
            }

            if (tenantInput.Type == "id")
            {
                var idType = ScaffoldNaming.IdType(tenantInput.Identifies);
                var tryParse = idType == "Guid"
                    ? "Guid.TryParse(tenantId, out var parsedTenantId)"
                    : $"{idType}.TryParse(tenantId, null, out var parsedTenantId)";
                var args = command.Inputs.Select(i => ReferenceEquals(i, tenantInput) ? "parsedTenantId" : NonTenantArgument(i)).ToList();
                var ctor = ReactionDispatchRenderer.BuildCommandConstruction(command, args);
                lines.Add($"            {command.MessageName}? command = {tryParse}");
                lines.Add($"                ? {ctor}");
                lines.Add("                : null;");
                return;
            }
        }

        lines.Add($"            {command.MessageName}? command = null;");
    }

    /// <summary>Reads and validates one scheduled job record into a <see cref="RecurringJobSpec"/>, returning false when skipped or invalid.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>recurring-jobs</c> sync target.</param>
    /// <param name="job">The source job record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The job record short name.</param>
    /// <param name="spec">The resolved job specification when valid.</param>
    /// <param name="errors">The sync error list to append validation errors to.</param>
    /// <returns>True when the job is a valid scheduled recurring job; otherwise false.</returns>
    private static bool TryReadSpec(
        ProjectModel model,
        SyncTarget target,
        Record job,
        string module,
        string name,
        out RecurringJobSpec? spec,
        List<string> errors)
    {
        spec = null;

        var kind = job.Field(RecordFields.Kind)?.Trim().ToLowerInvariant() ?? "scheduled";

        if (kind is not ("scheduled" or "one-off" or "recurring-command" or "fan-out-worker"))
        {
            errors.Add($"Job '{job.Id}' declares unsupported kind '{kind}'; declare kind scheduled, recurring-command, or fan-out-worker.");
            return false;
        }

        if (!TryReadScheduleNode(job, out var scheduleNode, out var cadenceText))
        {
            return false;
        }

        var isFanOutWorker = string.Equals(kind, "fan-out-worker", StringComparison.Ordinal);
        var structuredSelection = HasStructuredSelection(job);
        var defaults = new List<JobDefaultValue>();

        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.Defaults, out var defaultsNode)
            && !TryReadDefaults(defaultsNode, job.Id, out defaults, out var defaultsError))
        {
            errors.Add(defaultsError!);
            return false;
        }

        ReactionDispatchRenderer.ResolvedCommand? command = null;
        var needsCommand = !isFanOutWorker || structuredSelection || defaults.Count > 0;

        if (needsCommand)
        {
            var runsId = ReadRunsCommandId(job);

            if (runsId.Length == 0)
            {
                if (isFanOutWorker)
                {
                    errors.Add($"Job '{job.Id}' declares a structured selection or defaults but names no runs or dispatches command for the fan-out worker to dispatch.");
                    return false;
                }

                return false;
            }

            if (!ReactionDispatchRenderer.TryResolveCommand(model, target, job.Id, runsId, out command, out var cmdError)
                || command is null)
            {
                errors.Add(cmdError!);
                return false;
            }
        }

        long? intervalTicks = null;
        string? cron = null;
        string? tzLiteral = null;
        var runAtStartup = false;

        if (scheduleNode is { ValueKind: JsonValueKind.Object } schedule)
        {
            var everyRaw = SyncPlan.EntryText(schedule, RecordFields.Every);
            var cronRaw = SyncPlan.EntryText(schedule, RecordFields.Cron);

            if (everyRaw.Length > 0)
            {
                if (everyRaw.StartsWith("setting/", StringComparison.Ordinal))
                {
                    if (!model.ById.TryGetValue(everyRaw, out var settingRecord)
                        || settingRecord.Derived
                        || settingRecord.Type != RecordTypes.Setting)
                    {
                        errors.Add($"Job '{job.Id}' schedule 'every' names unknown setting '{everyRaw}'.");
                        return false;
                    }

                    if (TryReadSettingDefaultDuration(settingRecord, out var defaultTicks))
                    {
                        intervalTicks = defaultTicks;
                    }
                }
                else if (ReactionDispatchRenderer.TryParseIsoDuration(everyRaw, out var parsedInterval))
                {
                    intervalTicks = parsedInterval.Ticks;
                }
                else
                {
                    errors.Add($"Job '{job.Id}' schedule 'every' value '{everyRaw}' is neither a valid ISO 8601 duration nor a setting identifier.");
                    return false;
                }
            }

            if (cronRaw.Length > 0)
            {
                cron = cronRaw;
            }

            if (string.Equals(SyncPlan.EntryText(schedule, RecordFields.At), "startup", StringComparison.OrdinalIgnoreCase))
            {
                runAtStartup = true;
            }

            if (schedule.TryGetProperty(RecordFields.TimeZone, out var tzNode))
            {
                if (tzNode.ValueKind == JsonValueKind.String && tzNode.GetString() is { Length: > 0 } tzText)
                {
                    tzLiteral = tzText;
                }
                else if (tzNode.ValueKind == JsonValueKind.Object)
                {
                    var settingRef = SyncPlan.EntryText(tzNode, RecordFields.Setting);
                    if (settingRef.Length > 0)
                    {
                        if (!model.ById.TryGetValue(settingRef, out var tzSettingRecord)
                            || tzSettingRecord.Derived
                            || tzSettingRecord.Type != RecordTypes.Setting)
                        {
                            errors.Add($"Job '{job.Id}' schedule 'timeZone.setting' names unknown setting '{settingRef}'.");
                            return false;
                        }

                        tzLiteral = ReadSettingDefaultString(tzSettingRecord);
                    }
                }
            }
        }
        else if (cadenceText is { Length: > 0 })
        {
            if (ReactionDispatchRenderer.TryParseIsoDuration(cadenceText, out var parsedCadence))
            {
                intervalTicks = parsedCadence.Ticks;
            }
            else if (string.Equals(cadenceText, "startup", StringComparison.OrdinalIgnoreCase))
            {
                runAtStartup = true;
            }
            else
            {
                cron = cadenceText;
            }
        }

        int? batchSize = null;
        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.BatchSize, out var batchNode)
            && batchNode.ValueKind == JsonValueKind.Number
            && batchNode.TryGetInt32(out var parsedBatch))
        {
            if (parsedBatch <= 0)
            {
                errors.Add($"Job '{job.Id}' declares non-positive batchSize '{parsedBatch}'.");
                return false;
            }

            batchSize = parsedBatch;
        }

        string? leaseName = null;
        if (job.Raw.ValueKind == JsonValueKind.Object
            && job.Raw.TryGetProperty(RecordFields.Lease, out var leaseNode)
            && leaseNode.ValueKind == JsonValueKind.Object)
        {
            var rawLeaseName = SyncPlan.EntryText(leaseNode, RecordFields.Name);
            var rawLeaseDuration = SyncPlan.EntryText(leaseNode, RecordFields.Duration);

            if (rawLeaseName.Length == 0)
            {
                errors.Add($"Job '{job.Id}' declares a lease without a name.");
                return false;
            }

            if (rawLeaseDuration.Length == 0 || !ReactionDispatchRenderer.TryParseIsoDuration(rawLeaseDuration, out _))
            {
                errors.Add($"Job '{job.Id}' lease duration '{rawLeaseDuration}' is not a valid ISO 8601 duration.");
                return false;
            }

            leaseName = rawLeaseName;
        }

        var perTenant = !isFanOutWorker && IsPerTenant(job, scheduleNode);

        if (string.Equals(kind, "recurring-command", StringComparison.Ordinal))
        {
            if (perTenant)
            {
                errors.Add($"Job '{job.Id}' declares kind 'recurring-command' per tenant; a recurring-command job dispatches one tenantless command under the system identity.");
                return false;
            }

            var hasRequiredInputs = command is not null && command.Inputs.Any(input => input.Required);
            var defaultsBindAllRequired = command is not null
                && command.Inputs.Where(input => input.Required).All(input => FindDefaultValue(defaults, input.Name) is not null);

            if (command is null
                || (hasRequiredInputs && !defaultsBindAllRequired)
                || (!command.CanConstructWithDefaults && !defaultsBindAllRequired)
                || (!hasRequiredInputs && !command.CanConstructWithDefaults && defaults.Count == 0))
            {
                errors.Add($"Job '{job.Id}' declares kind 'recurring-command' running '{command?.MessageName}', which cannot be constructed from its declared inputs; declare a command with only optional inputs or defaults for every required input.");
                return false;
            }
        }

        JobSelectionSpec? selectionSpec = null;

        if (structuredSelection)
        {
            if (!TryReadJobSelection(model, target, job, module, batchSize, out selectionSpec, errors) || selectionSpec is null)
            {
                return false;
            }

            if (command is not null
                && BuildCommandArguments(command, defaults, "itemId", selectionSpec) is null)
            {
                errors.Add($"Job '{job.Id}' structured selection cannot construct '{command.MessageName}'; declare a defaults entry for every required input the selection does not identify.");
                return false;
            }
        }
        else if (isFanOutWorker && defaults.Count > 0 && command is not null)
        {
            if (BuildCommandArguments(command, defaults, itemIdExpression: null, selection: null) is null)
            {
                errors.Add($"Job '{job.Id}' defaults cannot construct '{command.MessageName}'; declare a defaults entry for every required input.");
                return false;
            }
        }

        var folder = Naming.Pascal(name);
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
        var jobNamespace = $"{moduleNamespace}.Application.Jobs.{folder}";
        var extraUsings = command is not null
            ? CollectBatchUsings(model, target, module, command, perTenant)
            : new List<string>();
        var errorBackoffTicks = ReadErrorBackoffTicks(job);

        spec = new RecurringJobSpec(
            job.Id,
            job.Title,
            module,
            folder,
            jobNamespace,
            kind,
            command,
            perTenant,
            intervalTicks,
            cron,
            tzLiteral,
            runAtStartup,
            batchSize,
            leaseName,
            errorBackoffTicks,
            extraUsings,
            selectionSpec,
            defaults);

        return true;
    }

    /// <summary>Resolves the structured <c>selection</c> object of one job record into a <see cref="JobSelectionSpec" />, translating its <c>where</c> predicate or building its cutoff predicate and ordering.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated <c>recurring-jobs</c> sync target.</param>
    /// <param name="job">The source job record.</param>
    /// <param name="module">The owning module name of the job.</param>
    /// <param name="jobBatchSize">The job-level <c>batchSize</c>, used when the selection declares none.</param>
    /// <param name="selection">The resolved selection when valid.</param>
    /// <param name="errors">The sync error list to append validation errors to.</param>
    /// <returns>True when the selection resolves; otherwise false.</returns>
    private static bool TryReadJobSelection(
        ProjectModel model,
        SyncTarget target,
        Record job,
        string module,
        int? jobBatchSize,
        out JobSelectionSpec? selection,
        List<string> errors)
    {
        selection = null;
        var node = job.Raw.GetProperty(RecordFields.Selection);
        var kind = SyncPlan.EntryText(node, RecordFields.Kind);
        var aggregateId = SyncPlan.EntryText(node, RecordFields.Aggregate);
        var readModelId = SyncPlan.EntryText(node, "readModel");
        var where = SyncPlan.EntryText(node, "where");
        var timestampField = SyncPlan.EntryText(node, "timestampField");
        var window = SyncPlan.EntryText(node, "window");
        var excludeErasedField = SyncPlan.EntryText(node, "excludeErasedField");
        var excludeHoldField = SyncPlan.EntryText(node, "excludeHoldField");
        var orderBy = SyncPlan.EntryText(node, "orderBy");
        var port = SyncPlan.EntryText(node, "port");
        var method = SyncPlan.EntryText(node, RecordFields.Method);

        int? selectionBatchSize = null;

        if (node.TryGetProperty(RecordFields.BatchSize, out var batchNode)
            && batchNode.ValueKind == JsonValueKind.Number
            && batchNode.TryGetInt32(out var parsedBatch))
        {
            if (parsedBatch <= 0)
            {
                errors.Add($"Job '{job.Id}' selection declares non-positive batchSize '{parsedBatch}'.");
                return false;
            }

            selectionBatchSize = parsedBatch;
        }

        var batchSize = selectionBatchSize ?? jobBatchSize ?? 100;
        var persistence = PersistenceResolution.Resolve(model, target);
        var isCustomReader = string.Equals(kind, "custom-reader", StringComparison.Ordinal) || port.Length > 0;

        if (isCustomReader)
        {
            if (port.Length == 0)
            {
                errors.Add($"Job '{job.Id}' selection kind 'custom-reader' requires a port naming the selection reader interface.");
                return false;
            }

            var (portInterface, portNamespace) = ResolveSelectionPort(port, target, module);
            var useHandledClock = PlatformTypeLocator.UseHandledClockOf(model);
            var customCutoffExpression = SweepPersistenceRenderer.BuildCutoffExpression(
                kind.Length > 0 ? kind : "deadline",
                window.Length > 0 ? window : null,
                useHandledClock);
            selection = new JobSelectionSpec(
                aggregateId.Length > 0 ? aggregateId : readModelId,
                readModelId.Length > 0 && aggregateId.Length == 0,
                aggregateId.Length > 0 ? SyncNaming.ModulePascal(SelectionNameOf(aggregateId)) : "",
                "",
                "custom-reader",
                null,
                null,
                batchSize,
                persistence.IsEfCore,
                null,
                false,
                portInterface,
                portNamespace,
                method.Length > 0 ? method : "ListDueAsync",
                customCutoffExpression,
                false);
            return true;
        }

        var sourceId = aggregateId.Length > 0 ? aggregateId : readModelId;

        if (sourceId.Length == 0)
        {
            errors.Add($"Job '{job.Id}' declares a structured selection without an aggregate, a readModel, or a custom-reader port; declare one selection source.");
            return false;
        }

        var isReadModel = aggregateId.Length == 0;
        var sourceName = SelectionNameOf(sourceId);
        var sourceModule = module;

        if (Identifiers.TrySplit(sourceId, out _, out var splitModule, out _) && splitModule is not null)
        {
            sourceModule = splitModule;
        }

        var entityTypeName = SyncNaming.ModulePascal(sourceName);
        var entityNamespace = isReadModel
            ? SyncPlan.ReadModelHomeOf(model, target, sourceModule, sourceName).Namespace
            : SyncNaming.ResolveModule(target.Namespace, sourceModule) + ".Domain." + Naming.PluralPascal(sourceName);
        string? predicate = null;
        string? cutoffExpression = null;
        var needsNowVariable = false;

        if (where.Length > 0)
        {
            predicate = TranslateWherePredicate(where, "candidate", "now", out var whereError);

            if (predicate is null)
            {
                errors.Add($"Job '{job.Id}' selection where is refused: {whereError}.");
                return false;
            }

            needsNowVariable = System.Text.RegularExpressions.Regex.IsMatch(predicate, @"\bnow\b");
        }
        else if (kind is "retention-cutoff" or "deadline")
        {
            if (timestampField.Length == 0)
            {
                errors.Add($"Job '{job.Id}' selection kind '{kind}' requires a timestampField or a where predicate.");
                return false;
            }

            var clauses = new List<string>
            {
                kind == "deadline"
                    ? $"candidate.{SyncNaming.Pascal(timestampField)} <= cutoff"
                    : $"candidate.{SyncNaming.Pascal(timestampField)} < cutoff",
            };

            if (excludeErasedField.Length > 0)
            {
                clauses.Add($"candidate.{SyncNaming.Pascal(excludeErasedField)} == null");
            }

            if (excludeHoldField.Length > 0)
            {
                clauses.Add($"!candidate.{SyncNaming.Pascal(excludeHoldField)}");
            }

            predicate = string.Join(" && ", clauses);
            var useHandledClock = PlatformTypeLocator.UseHandledClockOf(model);
            cutoffExpression = SweepPersistenceRenderer.BuildCutoffExpression(kind, window.Length > 0 ? window : null, useHandledClock);
        }

        var orderByProperty = orderBy.Length > 0
            ? SyncNaming.Pascal(orderBy)
            : timestampField.Length > 0 && predicate is not null
                ? SyncNaming.Pascal(timestampField)
                : null;
        string? readContextNamespace = null;
        var useQueryMethod = false;

        if (persistence.IsEfCore)
        {
            var rootNamespace = SyncNaming.ResolveModule(target.Namespace, sourceModule).Split('.')[0];
            (readContextNamespace, useQueryMethod, _, _, _) = PlatformTypeLocator.InspectReadDbContext(
                model,
                rootNamespace + ".Platform.Persistence");
        }

        selection = new JobSelectionSpec(
            sourceId,
            isReadModel,
            entityTypeName,
            entityNamespace,
            kind.Length > 0 ? kind : null,
            predicate,
            orderByProperty,
            batchSize,
            persistence.IsEfCore,
            readContextNamespace,
            useQueryMethod,
            null,
            null,
            null,
            cutoffExpression,
            needsNowVariable);
        return true;
    }

    /// <summary>Splits a selection port declaration into its interface name and namespace: a qualified declaration keeps its namespace, a bare name sits under the module <c>Ports</c> folder of its stem.</summary>
    /// <param name="port">The port declaration text as written in the record.</param>
    /// <param name="target">The validated <c>recurring-jobs</c> sync target.</param>
    /// <param name="module">The owning module name of the job.</param>
    /// <returns>The interface name and its namespace.</returns>
    private static (string InterfaceName, string Namespace) ResolveSelectionPort(string port, SyncTarget target, string module)
    {
        var trimmed = port.Trim();
        var dot = trimmed.LastIndexOf('.');

        if (dot > 0 && dot < trimmed.Length - 1)
        {
            return (trimmed[(dot + 1)..], trimmed[..dot]);
        }

        var interfaceName = trimmed.Length > 1 && trimmed[0] == 'I' && char.IsUpper(trimmed[1])
            ? trimmed
            : "I" + trimmed;
        var stem = interfaceName[1..];
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
        return (interfaceName, moduleNamespace + ".Ports." + stem);
    }

    /// <summary>The name segment of one aggregate or read-model identifier, or the identifier alone when it carries no module segment.</summary>
    /// <param name="sourceId">The selection source identifier.</param>
    /// <returns>The source name in kebab-case.</returns>
    private static string SelectionNameOf(string sourceId) =>
        Identifiers.TrySplit(Naming.StripFragment(sourceId), out _, out _, out var name) && name.Length > 0
            ? name
            : Naming.StripFragment(sourceId);

    /// <summary>Reads either <c>schedule</c> or <c>cadence</c> from a job record, returning false when neither is present or when <c>kind: one-off</c>.</summary>
    /// <param name="job">The source job record.</param>
    /// <param name="scheduleNode">The structured <c>schedule</c> or object <c>cadence</c> JSON element when present.</param>
    /// <param name="cadenceText">The scalar <c>cadence</c> string when present.</param>
    /// <returns>True when the job declares a recurring schedule or cadence; otherwise false.</returns>
    private static bool TryReadScheduleNode(Record job, out JsonElement? scheduleNode, out string? cadenceText)
    {
        scheduleNode = null;
        cadenceText = null;

        if (job.Raw.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var kind = job.Field(RecordFields.Kind);
        if (string.Equals(kind, "one-off", StringComparison.Ordinal))
        {
            return false;
        }

        if (job.Raw.TryGetProperty(RecordFields.Schedule, out var schedule)
            && schedule.ValueKind == JsonValueKind.Object)
        {
            scheduleNode = schedule;
            return true;
        }

        if (job.Raw.TryGetProperty("cadence", out var cadence))
        {
            if (cadence.ValueKind == JsonValueKind.Object)
            {
                scheduleNode = cadence;
                return true;
            }

            if (cadence.ValueKind == JsonValueKind.String && cadence.GetString() is { Length: > 0 } text)
            {
                cadenceText = text.Trim();
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads the primary <c>runs</c> use-case identifier from <c>effects[].runs</c> or top-level <c>runs</c>.</summary>
    /// <param name="job">The source job record.</param>
    /// <returns>The referenced use-case identifier, or an empty string when absent.</returns>
    private static string ReadRunsCommandId(Record job)
    {
        foreach (var entry in job.Objects(RecordFields.Effects))
        {
            var runs = SyncPlan.EntryText(entry, RecordFields.Runs);
            if (runs.Length > 0)
            {
                return runs;
            }

            var dispatches = SyncPlan.EntryText(entry, "dispatches");
            if (dispatches.Length > 0)
            {
                return dispatches;
            }
        }

        var topLevelRuns = SyncPlan.EntryText(job.Raw, RecordFields.Runs);

        if (topLevelRuns.Length > 0)
        {
            return topLevelRuns;
        }

        return SyncPlan.EntryText(job.Raw, "dispatches");
    }

    /// <summary>Whether the job declares <c>perTenant: true</c> or <c>scope: tenant</c>.</summary>
    /// <param name="job">The source job record.</param>
    /// <param name="scheduleNode">The optional schedule object node.</param>
    /// <returns>True when the job runs per tenant; otherwise false.</returns>
    private static bool IsPerTenant(Record job, JsonElement? scheduleNode)
    {
        if (SyncPlan.EntryFlag(job.Raw, "perTenant")
            || string.Equals(SyncPlan.EntryText(job.Raw, RecordFields.Scope), "tenant", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return scheduleNode is { ValueKind: JsonValueKind.Object } schedule
            && (SyncPlan.EntryFlag(schedule, "perTenant")
                || string.Equals(SyncPlan.EntryText(schedule, RecordFields.Scope), "tenant", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Collects typed tenant identifier usings when a per-tenant batch source parses into a typed ID.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="fallbackModule">The module name owning the job.</param>
    /// <param name="command">The resolved command invoked per tenant.</param>
    /// <param name="perTenant">Whether the job executes per tenant.</param>
    /// <returns>A list of additional namespaces required for tenant identifier parsing.</returns>
    private static List<string> CollectBatchUsings(
        ProjectModel model,
        SyncTarget target,
        string fallbackModule,
        ReactionDispatchRenderer.ResolvedCommand command,
        bool perTenant)
    {
        if (!perTenant)
        {
            return [];
        }

        var requiredInputs = command.Inputs.Where(input => input.Required).ToList();
        if (requiredInputs.Count != 1
            || !ReactionDispatchRenderer.IsTenantField(requiredInputs[0].Name, requiredInputs[0].Identifies)
            || requiredInputs[0].Type != "id"
            || !SyncNaming.TrySplitAggregateIdentifies(requiredInputs[0].Identifies, out var home, out var aggName))
        {
            return [];
        }

        if (home is null)
        {
            var bare = Naming.StripFragment(requiredInputs[0].Identifies!);
            home = model.Records
                .FirstOrDefault(r => r.Type == RecordTypes.Aggregate && string.Equals(r.Id, bare, StringComparison.Ordinal))
                ?.Module ?? fallbackModule;
        }

        return [SyncPlan.TypedIdNamespaceOf(model, target, home, aggName)];
    }

    /// <summary>Reads optional <c>onFailure.retry.initialDelay</c> duration in ticks.</summary>
    /// <param name="job">The source job record.</param>
    /// <returns>The retry initial delay in ticks, or null.</returns>
    private static long? ReadErrorBackoffTicks(Record job)
    {
        if (job.Raw.ValueKind != JsonValueKind.Object
            || !job.Raw.TryGetProperty(RecordFields.OnFailure, out var onFailure)
            || onFailure.ValueKind != JsonValueKind.Object
            || !onFailure.TryGetProperty(RecordFields.Retry, out var retry)
            || retry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var initialDelay = SyncPlan.EntryText(retry, RecordFields.InitialDelay);
        return ReactionDispatchRenderer.TryParseIsoDuration(initialDelay, out var parsed)
            ? parsed.Ticks
            : null;
    }

    /// <summary>Reads a duration default in ticks from a setting record, if present and valid.</summary>
    /// <param name="setting">The setting record.</param>
    /// <param name="ticks">The parsed duration in ticks.</param>
    /// <returns>True when the setting provides a valid ISO 8601 duration default; otherwise false.</returns>
    private static bool TryReadSettingDefaultDuration(Record setting, out long ticks)
    {
        ticks = 0;

        if (setting.Raw.ValueKind != JsonValueKind.Object
            || !setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var defaultText = SyncPlan.EntryText(valueNode, RecordFields.Default);

        if (ReactionDispatchRenderer.TryParseIsoDuration(defaultText, out var parsed))
        {
            ticks = parsed.Ticks;
            return true;
        }

        return false;
    }

    /// <summary>Reads a string default from a setting record, if present.</summary>
    /// <param name="setting">The setting record.</param>
    /// <returns>The trimmed default string value, or null.</returns>
    private static string? ReadSettingDefaultString(Record setting)
    {
        if (setting.Raw.ValueKind != JsonValueKind.Object
            || !setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var text = SyncPlan.EntryText(valueNode, RecordFields.Default);
        return text.Length > 0 ? text : null;
    }

    /// <summary>Inspects non-generated C# files in a job folder for hand-written suppressors of the sealed generated type, honoring <see cref="SyncPlan.IsDeletedPath"/>.</summary>
    /// <param name="jobFolder">The absolute job folder path.</param>
    /// <param name="typeName">The expected generated type name.</param>
    /// <param name="generatedMembers">The member names emitted by the generator.</param>
    /// <param name="interfaceName">Optional generic contract interface name to check for independent implementations.</param>
    /// <param name="commandTypeName">Optional command type argument name matching <paramref name="interfaceName"/>.</param>
    /// <returns>The suppression inspection result.</returns>
    private static SuppressInspection InspectHandWrittenJobFile(
        string jobFolder,
        string typeName,
        IReadOnlyList<string> generatedMembers,
        string? interfaceName,
        string? commandTypeName)
    {
        if (!Directory.Exists(jobFolder))
        {
            return new SuppressInspection(false, null, null);
        }

        var memberSet = generatedMembers.ToHashSet(StringComparer.Ordinal);

        try
        {
            foreach (var file in Directory.EnumerateFiles(jobFolder, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                string text;
                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                var root = CSharpSyntaxTree.ParseText(text).GetRoot();
                var fileNamespace = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";

                foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var isExpectedName = string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal);

                    if (interfaceName is not null
                        && commandTypeName is not null
                        && declaration.BaseList is not null
                        && !isExpectedName)
                    {
                        foreach (var baseType in declaration.BaseList.Types)
                        {
                            if (ImplementsGenericContract(baseType.Type, interfaceName, commandTypeName))
                            {
                                return new SuppressInspection(true, file, "interface-impl", declaration.Identifier.ValueText, fileNamespace);
                            }
                        }
                    }

                    if (!isExpectedName)
                    {
                        continue;
                    }

                    var isPartial = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

                    if (!isPartial)
                    {
                        return new SuppressInspection(true, file, "non-partial-type", typeName, fileNamespace);
                    }

                    foreach (var member in declaration.Members)
                    {
                        var memberName = member switch
                        {
                            MethodDeclarationSyntax method => method.Identifier.ValueText,
                            PropertyDeclarationSyntax property => property.Identifier.ValueText,
                            _ => null,
                        };

                        if (memberName is not null && memberSet.Contains(memberName))
                        {
                            return new SuppressInspection(true, file, "method-decl", typeName, fileNamespace);
                        }
                    }

                    // A partial declaration without a generated member does not suppress
                    // the sealed generated type; generation proceeds beside it.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new SuppressInspection(false, null, null);
        }

        return new SuppressInspection(false, null, null);
    }

    /// <summary>Whether <paramref name="type"/> names <paramref name="interfaceName"/> for <paramref name="commandTypeName"/>.</summary>
    /// <param name="type">The base type syntax node.</param>
    /// <param name="interfaceName">The interface identifier to match.</param>
    /// <param name="commandTypeName">The expected command type argument name.</param>
    /// <returns>True when <paramref name="type"/> implements <paramref name="interfaceName"/> for <paramref name="commandTypeName"/>; otherwise false.</returns>
    private static bool ImplementsGenericContract(TypeSyntax type, string interfaceName, string commandTypeName)
    {
        var generic = type switch
        {
            GenericNameSyntax direct => direct,
            QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
            _ => null,
        };

        if (generic is null
            || !string.Equals(generic.Identifier.ValueText, interfaceName, StringComparison.Ordinal)
            || generic.TypeArgumentList.Arguments.Count != 1)
        {
            return false;
        }

        var arg = generic.TypeArgumentList.Arguments[0] switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => generic.TypeArgumentList.Arguments[0].ToString(),
        };

        return string.Equals(arg, commandTypeName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Finds a hand-written recurring batch job or selection file inside <paramref name="jobDirectory" /> whose selection behavior cannot be replaced by single-command generation, deciding from Roslyn syntax: a type implementing <c>IRecurringCommandBatchSource</c> or an <c>AddRecurringBatch</c> invocation.</summary>
    /// <param name="jobDirectory">The <c>Application/Jobs/{Job}</c> folder path on disk.</param>
    /// <returns>The path of the custom batch job file, or null when none exists.</returns>
    internal static string? FindCustomBatchJobFile(string jobDirectory)
    {
        if (!Directory.Exists(jobDirectory))
        {
            return null;
        }

        string[] candidates;
        try
        {
            candidates = Directory.GetFiles(jobDirectory, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var file in candidates.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || SyncPlan.IsDeletedPath(file))
            {
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();

            if (HasCustomBatchSelection(root))
            {
                return file;
            }
        }

        return null;
    }

    /// <summary>Whether one parsed file selects a recurring batch by hand: a type implementing <c>IRecurringCommandBatchSource</c> in its base list, or an <c>AddRecurringBatch</c> invocation.</summary>
    /// <param name="root">The syntax root of the parsed file.</param>
    /// <returns>True when the file declares a custom batch selection.</returns>
    private static bool HasCustomBatchSelection(SyntaxNode root) =>
        root.DescendantNodes().OfType<TypeDeclarationSyntax>().Any(declaration =>
            declaration.Parent is not TypeDeclarationSyntax
            && declaration.BaseList is not null
            && declaration.BaseList.Types.Any(baseType =>
                string.Equals(SimpleBaseTypeName(baseType.Type), "IRecurringCommandBatchSource", StringComparison.Ordinal)))
        || root.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
            string.Equals(InvokedNameOf(invocation), "AddRecurringBatch", StringComparison.Ordinal));

    /// <summary>The simple name of one base type syntax node, unwrapping generic, qualified and alias-qualified forms.</summary>
    /// <param name="type">The base type syntax node.</param>
    /// <returns>The simple type name, or an empty string when the node names no simple type.</returns>
    private static string SimpleBaseTypeName(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleBaseTypeName(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleBaseTypeName(alias.Name),
        _ => "",
    };

    /// <summary>The simple invoked name of one invocation expression, for a member access, a plain identifier, or a generic invocation.</summary>
    /// <param name="invocation">The invocation expression syntax node.</param>
    /// <returns>The simple invoked name, or an empty string when the invocation target names none.</returns>
    private static string InvokedNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => "",
    };

    /// <summary>Records one audit entry when the active sync build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The job record identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">The audit status string.</param>
    /// <param name="absoluteSuppressorPath">The optional absolute path of the suppressing hand-written file.</param>
    /// <param name="trigger">The optional suppression trigger identifier.</param>
    /// <param name="reason">The optional human-readable reason.</param>
    private static void RecordAudit(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string? trigger,
        string? reason = null)
    {
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            Path.GetRelativePath(model.Config.Root, absoluteTargetPath).Replace('\\', '/'),
            status,
            absoluteSuppressorPath is null
                ? null
                : Path.GetRelativePath(model.Config.Root, absoluteSuppressorPath).Replace('\\', '/'),
            trigger,
            reason));
    }
}

/// <summary>The recurring jobs part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated recurring job registration and per-tenant batch source files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectRecurringJobs(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        RecurringJobsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402

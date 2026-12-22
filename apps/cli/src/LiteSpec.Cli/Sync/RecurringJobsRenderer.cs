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
///     the job declares <c>perTenant: true</c> or <c>scope: tenant</c>, and one
///     <c>internal static class {Job}Schedule</c> of schedule constants plus a DI
///     registration hook for <c>fan-out-worker</c> jobs, whose hand-written
///     <c>BackgroundService</c> worker owns the fan-out work.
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
        IReadOnlyList<string> ExtraUsings);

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
        }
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

            if (command.Inputs.All(input => !input.Required) && command.CanConstructWithDefaults)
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

        EmitTenantCommandBuild(command, lines);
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

    /// <summary>Emits default command construction for a tenant loop when all required inputs can bind from <c>tenantId</c>.</summary>
    /// <param name="command">The resolved dispatched command contract.</param>
    /// <param name="lines">The generated method lines list.</param>
    private static void EmitTenantCommandBuild(ReactionDispatchRenderer.ResolvedCommand command, List<string> lines)
    {
        var requiredInputs = command.Inputs.Where(input => input.Required).ToList();

        if (requiredInputs.Count == 0 && command.CanConstructWithDefaults)
        {
            var args = command.Inputs.Select(_ => "default").ToList();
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
                var args = command.Inputs.Select(i => ReferenceEquals(i, tenantInput) ? "tenantId" : "default").ToList();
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
                var args = command.Inputs.Select(i => ReferenceEquals(i, tenantInput) ? "parsedTenantId" : "default").ToList();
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
        ReactionDispatchRenderer.ResolvedCommand? command = null;

        if (!isFanOutWorker)
        {
            var runsId = ReadRunsCommandId(job);

            if (runsId.Length == 0)
            {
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

            if (command is null || command.Inputs.Any(input => input.Required) || !command.CanConstructWithDefaults)
            {
                errors.Add($"Job '{job.Id}' declares kind 'recurring-command' running '{command?.MessageName}', which cannot be constructed from its declared inputs; declare a command with only optional inputs.");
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
            extraUsings);

        return true;
    }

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
        }

        return SyncPlan.EntryText(job.Raw, RecordFields.Runs);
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
            var bare = SyncNaming.StripFragment(requiredInputs[0].Identifies!);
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

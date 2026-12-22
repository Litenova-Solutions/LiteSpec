using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves the recurring-jobs renderer by job kind: a <c>recurring-command</c> job
///     renders a <c>[SingleInstancePass]</c> registration whose command factory returns
///     the constructed command directly and whose identity factory returns
///     <c>ExecutionIdentity.System</c>, with no <c>?? throw new InvalidOperationException</c>
///     stub; a <c>fan-out-worker</c> job renders only the schedule constants and DI
///     registration hook, never a generated worker; and a legacy <c>scheduled</c> job
///     keeps its existing registration shape.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class RecurringJobsPrecisionTests
{
    private const string RecurringStubs = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Collections.Generic;

        namespace LiteBus.Commands
        {
            public sealed class CommandModuleBuilder { }
        }

        namespace LiteBus.Messaging.Abstractions
        {
            public sealed record ExecutionIdentity(string Subject)
            {
                public static ExecutionIdentity System { get; } = new("system");
            }
        }

        namespace LiteBus.Commands.Recurring
        {
            using LiteBus.Commands;
            using LiteBus.Messaging.Abstractions;

            [AttributeUsage(AttributeTargets.Class)]
            public sealed class SingleInstancePassAttribute : Attribute { }

            public interface ISchedule { }

            public sealed class RecurringCommandHostOptions
            {
                public bool Enabled { get; set; }
                public TimeSpan Interval { get; set; }
                public ISchedule? Schedule { get; set; }
                public bool RequireLease { get; set; }
                public string? LeaseName { get; set; }
                public TimeSpan ErrorBackoff { get; set; }
            }

            public static class CommandModuleBuilderRecurringExtensions
            {
                public static readonly List<(Type CommandType, RecurringCommandHostOptions Options, Func<object> Factory, Func<object, ExecutionIdentity>? Identity)> Recorded = [];

                public static CommandModuleBuilder AddRecurring<TCommand>(
                    this CommandModuleBuilder builder,
                    Func<TCommand> commandFactory,
                    Action<RecurringCommandHostOptions>? configure = null)
                    where TCommand : notnull
                {
                    var options = new RecurringCommandHostOptions();
                    configure?.Invoke(options);
                    Recorded.Add((typeof(TCommand), options, () => commandFactory()!, null));
                    return builder;
                }

                public static CommandModuleBuilder AddRecurring<TCommand>(
                    this CommandModuleBuilder builder,
                    Func<TCommand> commandFactory,
                    Action<RecurringCommandHostOptions>? configure,
                    Func<TCommand, ExecutionIdentity> identity)
                    where TCommand : notnull
                {
                    var options = new RecurringCommandHostOptions();
                    configure?.Invoke(options);
                    Recorded.Add((typeof(TCommand), options, () => commandFactory()!, command => identity((TCommand)command)));
                    return builder;
                }
            }
        }

        """;

    [Fact]
    public void RecurringCommandJobRendersSingleInstancePassSystemFactoryAndCompiles()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var commandFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Reminders", "SendDueReminders", "Inputs");
        Directory.CreateDirectory(commandFolder);
        File.WriteAllText(
            Path.Combine(commandFolder, "SendDueRemindersCommand.cs"),
            """
            namespace Claimwick.Spending.Application.UseCases.Reminders.SendDueReminders.Inputs;

            internal sealed record SendDueRemindersCommand();
            """);

        var command = UseCaseRecord(
            temp.Path,
            "use-case/spending.send-due-reminders",
            "spending",
            """
            {
              "title": "Send Due Reminders",
              "kind": "command",
              "inputs": []
            }
            """);
        var job = JobRecord(
            "job/spending.send-due-reminders",
            "spending",
            """
            {
              "title": "Send Due Reminders",
              "kind": "recurring-command",
              "schedule": { "every": "PT5M" },
              "lease": { "name": "send-due-reminders", "duration": "PT1M" },
              "effects": [ { "runs": "use-case/spending.send-due-reminders" } ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);

        var registration = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SendDueRemindersRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("Application/Jobs/SendDueReminders/SendDueRemindersRecurringRegistration.generated.cs", registration.AbsolutePath.Replace('\\', '/'));
        Assert.Contains("[SingleInstancePass]", registration.Content);
        Assert.Contains("using LiteBus.Messaging.Abstractions;", registration.Content);
        Assert.Contains("commands.AddRecurring(CreateCommand, ConfigureOptions, SystemIdentity);", registration.Content);
        Assert.Contains("return new SendDueRemindersCommand();", registration.Content);
        Assert.Contains("return ExecutionIdentity.System;", registration.Content);
        Assert.Contains("options.Interval = TimeSpan.FromMinutes(5);", registration.Content);
        Assert.Contains("options.RequireLease = true;", registration.Content);
        Assert.Contains("options.LeaseName = \"send-due-reminders\";", registration.Content);
        Assert.DoesNotContain("?? throw new InvalidOperationException", registration.Content);
        Assert.DoesNotContain("command = null", registration.Content);

        var commandSource = """
            #nullable enable

            namespace Claimwick.Spending.Application.UseCases.Reminders.SendDueReminders.Inputs;

            internal sealed record SendDueRemindersCommand();
            """;
        var assembly = CompileProbe("RecurringCommandProbe", RecurringStubs, commandSource, registration.Content);
        var registrationType = assembly.GetType("Claimwick.Spending.Application.Jobs.SendDueReminders.SendDueRemindersRecurringRegistration")!;
        Assert.Contains(registrationType.CustomAttributes, attribute => attribute.AttributeType.Name == "SingleInstancePassAttribute");

        var builder = Activator.CreateInstance(assembly.GetType("LiteBus.Commands.CommandModuleBuilder")!)!;
        registrationType.GetMethod("Register")!.Invoke(null, [builder]);

        var recorded = (System.Collections.IList)assembly.GetType("LiteBus.Commands.Recurring.CommandModuleBuilderRecurringExtensions")!
            .GetField("Recorded")!.GetValue(null)!;
        var entry = Assert.Single(recorded.Cast<object>().ToList());
        var entryType = entry.GetType();
        var factory = (Func<object>)entryType.GetField("Item3")!.GetValue(entry)!;
        var identity = (Func<object, object>)entryType.GetField("Item4")!.GetValue(entry)!;
        var produced = factory();
        Assert.Equal("SendDueRemindersCommand", produced.GetType().Name);

        var systemIdentity = assembly.GetType("LiteBus.Messaging.Abstractions.ExecutionIdentity")!
            .GetProperty("System")!.GetValue(null)!;
        Assert.Same(systemIdentity, identity(produced));
    }

    [Fact]
    public void RecurringCommandJobWithRequiredCommandInputIsRefusedAtSync()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var commandFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Reminders", "PurgeStaleReminders", "Inputs");
        Directory.CreateDirectory(commandFolder);
        File.WriteAllText(
            Path.Combine(commandFolder, "PurgeStaleRemindersCommand.cs"),
            """
            namespace Claimwick.Spending.Application.UseCases.Reminders.PurgeStaleReminders.Inputs;

            internal sealed record PurgeStaleRemindersCommand(string TenantId);
            """);

        var command = UseCaseRecord(
            temp.Path,
            "use-case/spending.purge-stale-reminders",
            "spending",
            """
            {
              "title": "Purge Stale Reminders",
              "kind": "command",
              "inputs": [
                {"name": "tenantId", "meaning": "Tenant identifier.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """);
        var job = JobRecord(
            "job/spending.purge-stale-reminders",
            "spending",
            """
            {
              "title": "Purge Stale Reminders",
              "kind": "recurring-command",
              "schedule": { "every": "PT15M" },
              "effects": [ { "runs": "use-case/spending.purge-stale-reminders" } ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Contains(plan.Errors, error => error.Contains("cannot be constructed from its declared inputs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("PurgeStaleRemindersRecurringRegistration.generated.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void FanOutWorkerJobEmitsOnlyScheduleConstantsAndRegistrationHook()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var job = JobRecord(
            "job/spending.sync-reminder-inbox",
            "spending",
            """
            {
              "title": "Sync Reminder Inbox",
              "kind": "fan-out-worker",
              "batchSize": 50,
              "schedule": { "every": "PT15M" },
              "lease": { "name": "sync-reminder-inbox", "duration": "PT2M" },
              "effects": [
                { "runs": "use-case/spending.send-due-reminders" },
                { "runs": "use-case/spending.complete-todo-item" }
              ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), job);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);

        var schedule = Assert.Single(plan.Files);
        Assert.EndsWith("SyncReminderInboxSchedule.generated.cs", schedule.AbsolutePath);
        Assert.Contains("Application/Jobs/SyncReminderInbox/SyncReminderInboxSchedule.generated.cs", schedule.AbsolutePath.Replace('\\', '/'));
        Assert.Contains("public const string JobId = \"job/spending.sync-reminder-inbox\";", schedule.Content);
        Assert.Contains("public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);", schedule.Content);
        Assert.Contains("public const bool RunAtStartup = false;", schedule.Content);
        Assert.Contains("public const int BatchSize = 50;", schedule.Content);
        Assert.Contains("public const string LeaseName = \"sync-reminder-inbox\";", schedule.Content);
        Assert.Contains("public static void Register<TWorker>(IServiceCollection services)", schedule.Content);
        Assert.Contains("services.AddHostedService<TWorker>();", schedule.Content);
        Assert.DoesNotContain("class SyncReminderInboxJob", schedule.Content);
        Assert.DoesNotContain("RecurringRegistration", schedule.Content);
        Assert.DoesNotContain("AddRecurring", schedule.Content);

        var workerSource = """
            #nullable enable
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Hosting;

            namespace Claimwick.Spending.Application.Jobs.SyncReminderInbox;

            internal sealed class SyncReminderInboxWorker : BackgroundService
            {
                protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
            }
            """;
        var assembly = CompileProbe("FanOutWorkerProbe", RecurringStubs, workerSource, schedule.Content);

        var scheduleType = assembly.GetType("Claimwick.Spending.Application.Jobs.SyncReminderInbox.SyncReminderInboxSchedule")!;
        var workerType = assembly.GetType("Claimwick.Spending.Application.Jobs.SyncReminderInbox.SyncReminderInboxWorker")!;
        var servicesType = Type.GetType("Microsoft.Extensions.DependencyInjection.ServiceCollection, Microsoft.Extensions.DependencyInjection")
            ?? Assembly.Load("Microsoft.Extensions.DependencyInjection").GetType("Microsoft.Extensions.DependencyInjection.ServiceCollection");
        Assert.NotNull(servicesType);
        var services = Activator.CreateInstance(servicesType!)!;
        scheduleType.GetMethod("Register")!.MakeGenericMethod(workerType).Invoke(null, [services]);

        var descriptors = ((System.Collections.IEnumerable)services).Cast<object>().ToList();
        Assert.Contains(descriptors, descriptor => workerType.Equals(descriptor.GetType().GetProperty("ImplementationType")!.GetValue(descriptor)));
    }

    [Fact]
    public void FanOutWorkerScheduleIgnoresHandWrittenWorkerButHonorsHandWrittenSchedule()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var workerFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "Jobs", "SyncReminderInbox");
        Directory.CreateDirectory(workerFolder);
        File.WriteAllText(
            Path.Combine(workerFolder, "SyncReminderInboxWorker.cs"),
            """
            using Microsoft.Extensions.Hosting;

            namespace Claimwick.Spending.Application.Jobs.SyncReminderInbox;

            internal sealed class SyncReminderInboxWorker : BackgroundService
            {
            }
            """);

        var scheduleFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "Jobs", "ArchiveStaleItems");
        Directory.CreateDirectory(scheduleFolder);
        File.WriteAllText(
            Path.Combine(scheduleFolder, "ArchiveStaleItemsSchedule.cs"),
            """
            namespace Claimwick.Spending.Application.Jobs.ArchiveStaleItems;

            internal static class ArchiveStaleItemsSchedule
            {
                public const string JobId = "job/spending.archive-stale-items";
            }
            """);

        var workerJob = JobRecord(
            "job/spending.sync-reminder-inbox",
            "spending",
            """
            {
              "title": "Sync Reminder Inbox",
              "kind": "fan-out-worker",
              "schedule": { "every": "PT15M" },
              "effects": [
                { "runs": "use-case/spending.send-due-reminders" },
                { "runs": "use-case/spending.complete-todo-item" }
              ]
            }
            """);
        var suppressedJob = JobRecord(
            "job/spending.archive-stale-items",
            "spending",
            """
            {
              "title": "Archive Stale Items",
              "kind": "fan-out-worker",
              "schedule": { "cron": "0 3 * * *" },
              "effects": [
                { "runs": "use-case/spending.send-due-reminders" },
                { "runs": "use-case/spending.complete-todo-item" }
              ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), workerJob, suppressedJob);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("SyncReminderInboxSchedule.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ArchiveStaleItemsSchedule.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("Worker", StringComparison.Ordinal));
    }

    [Fact]
    public void ScheduledJobKeepsLegacyRegistrationShape()
    {
        var spec = new RecurringJobsRenderer.RecurringJobSpec(
            "job/spending.send-due-reminders",
            "Send Due Reminders",
            "spending",
            "SendDueReminders",
            "Claimwick.Spending.Application.Jobs.SendDueReminders",
            "scheduled",
            ResolvedCommand(),
            false,
            TimeSpan.FromMinutes(5).Ticks,
            null,
            null,
            false,
            null,
            null,
            null,
            []);

        var rendered = RecurringJobsRenderer.RenderRegistrationDotnet(spec);

        Assert.Contains("commands.AddRecurring(CreateCommand, ConfigureOptions);", rendered);
        Assert.Contains("// <auto-generated/>", rendered);
        Assert.DoesNotContain("// <auto-generated />", rendered);
        Assert.Contains("/// <implements>job/spending.send-due-reminders</implements>", rendered);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", rendered);
        Assert.Contains("return new SendDueRemindersCommand();", rendered);
        Assert.DoesNotContain("[SingleInstancePass]", rendered);
        Assert.DoesNotContain("SystemIdentity", rendered);
        Assert.DoesNotContain("ExecutionIdentity.System", rendered);
    }

    [Fact]
    public void FanOutScheduleRendersCronTimeZoneAndStartupConstants()
    {
        var spec = new RecurringJobsRenderer.RecurringJobSpec(
            "job/spending.sync-reminder-inbox",
            "Sync Reminder Inbox",
            "spending",
            "SyncReminderInbox",
            "Claimwick.Spending.Application.Jobs.SyncReminderInbox",
            "fan-out-worker",
            null,
            false,
            null,
            "0 * * * *",
            "Europe/Berlin",
            true,
            null,
            null,
            null,
            []);

        var rendered = RecurringJobsRenderer.RenderScheduleDotnet(spec);

        Assert.Contains("internal static class SyncReminderInboxSchedule", rendered);
        Assert.Contains("public const string CronExpression = \"0 * * * *\";", rendered);
        Assert.Contains("public const string TimeZoneId = \"Europe/Berlin\";", rendered);
        Assert.Contains("public const bool RunAtStartup = true;", rendered);
        Assert.Contains("/// <implements>job/spending.sync-reminder-inbox</implements>", rendered);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", rendered);
        Assert.DoesNotContain("public static readonly TimeSpan Interval", rendered);
        Assert.DoesNotContain("[SingleInstancePass]", rendered);
    }

    private static ReactionDispatchRenderer.ResolvedCommand ResolvedCommand() =>
        new(
            "use-case/spending.send-due-reminders",
            "spending",
            "SendDueRemindersCommand",
            "Claimwick.Spending.Application.UseCases.Reminders.SendDueReminders.Inputs",
            null,
            [],
            false,
            null,
            false);

    private static TempFolder PrepareClaimwickFixture(string syncYaml)
    {
        var temp = ModelFixture.Prepare("small");
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");

        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace(
                "apps/api/src/Modules/Library.Lending",
                "apps/api/src/Modules/Claimwick.Spending\n    kernel: apps/api/src/Claimwick.Kernel",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Kernel"));
        File.AppendAllText(projectFile, "\n" + syncYaml.TrimEnd() + "\n");
        return temp;
    }

    private static Record UseCaseRecord(string root, string id, string module, string json)
    {
        var rootEl = JsonElement.Parse(json);
        var title = rootEl.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        var leaf = Identifiers.TrySplit(id, out _, out _, out var holder) ? holder : id;
        var file = Path.Combine(root, ".litespec", "behavior", "modules", module, "use-cases", leaf, $"{leaf}.yaml");
        return new Record
        {
            Type = RecordTypes.UseCase,
            Id = id,
            Title = title,
            Module = module,
            File = file,
            Raw = rootEl,
        };
    }

    private static Record JobRecord(string id, string module, string json)
    {
        var root = JsonElement.Parse(json);
        var title = root.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        return new Record
        {
            Type = RecordTypes.Job,
            Title = title,
            Id = id,
            Module = module,
            Raw = root,
        };
    }

    private static Assembly CompileProbe(string name, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        var context = new ProbeContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    private sealed class ProbeContext : AssemblyLoadContext
    {
        public ProbeContext()
            : base("RecurringJobsPrecisionProbe", isCollectible: false)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName) => null;
    }
}

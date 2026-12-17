using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <see cref="PlatformTypeLocator" /> and the four sync renderers resolve nested Platform namespaces from the codebase and fall back cleanly when absent.</summary>
public sealed class PlatformTypeLocatorTests
{
    /// <summary>Resolves class, interface, record, and struct declarations across nested Platform namespaces in SourceTrees.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvesAllTypeDeclarationKindsFromSourceTrees()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        var platformBase = Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Platform");

        var ct = TestContext.Current.CancellationToken;
        model.SourceTrees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal)
        {
            [Path.Combine(platformBase, "Messaging", "Communications", "IMessenger.cs")] = CSharpSyntaxTree.ParseText(
                "namespace Claimwick.Platform.Messaging.Communications;\n\npublic interface IMessenger { }\n",
                cancellationToken: ct),
            [Path.Combine(platformBase, "Messaging", "Communications", "NotificationEnvelope.cs")] = CSharpSyntaxTree.ParseText(
                "namespace Claimwick.Platform.Messaging.Communications\n{\n    public sealed record NotificationEnvelope(string TemplateKey);\n}\n",
                cancellationToken: ct),
            [Path.Combine(platformBase, "Persistence", "Marten", "DocumentSql.cs")] = CSharpSyntaxTree.ParseText(
                "namespace Claimwick.Platform.Persistence.Marten;\n\npublic static class DocumentSql { }\n",
                cancellationToken: ct),
            [Path.Combine(platformBase, "Persistence", "Clock", "ClockStamp.cs")] = CSharpSyntaxTree.ParseText(
                "namespace Claimwick.Platform { namespace Persistence.Clock { public readonly struct ClockStamp { } } }\n",
                cancellationToken: ct),
        };

        Assert.Equal(
            "Claimwick.Platform.Messaging.Communications",
            PlatformTypeLocator.ResolveNamespace(model, "IMessenger", "Claimwick.Platform.Messaging"));
        Assert.Equal(
            "Claimwick.Platform.Messaging.Communications",
            PlatformTypeLocator.ResolveNamespace(model, "NotificationEnvelope", "Claimwick.Platform.Messaging"));
        Assert.Equal(
            "Claimwick.Platform.Persistence.Marten",
            PlatformTypeLocator.ResolveNamespace(model, "DocumentSql", "Claimwick.Platform.Persistence"));
        Assert.Equal(
            "Claimwick.Platform.Persistence.Clock",
            PlatformTypeLocator.ResolveNamespace(model, "ClockStamp", "Claimwick.Platform.Messaging"));
    }

    /// <summary>Discovers nested Platform namespaces on disk under *.Platform when SourceTrees is empty, ignoring build output folders, and falls back when absent.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvesFromPlatformDiskFilesAndFallsBackWhenAbsent()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Platform");
        Directory.CreateDirectory(Path.Combine(platformDir, "Persistence", "Clock"));
        Directory.CreateDirectory(Path.Combine(platformDir, "Modules"));
        Directory.CreateDirectory(Path.Combine(platformDir, "obj", "Debug"));

        File.WriteAllText(
            Path.Combine(platformDir, "Persistence", "Clock", "IHandledClock.cs"),
            "namespace Claimwick.Platform.Persistence.Clock;\n\npublic interface IHandledClock { }\n");
        File.WriteAllText(
            Path.Combine(platformDir, "Modules", "IStoreConfiguration.cs"),
            "namespace Claimwick.Platform.Modules;\n\npublic interface IStoreConfiguration { }\n");
        File.WriteAllText(
            Path.Combine(platformDir, "obj", "Debug", "MissingType.cs"),
            "namespace Wrong.Obj.Namespace;\n\npublic class MissingType { }\n");

        var model = TestModel.Model(TestModel.Config(temp.Path));

        Assert.Equal(
            "Claimwick.Platform.Persistence.Clock",
            PlatformTypeLocator.ResolveNamespace(model, "IHandledClock", "Claimwick.Platform.Messaging"));
        Assert.Equal(
            "Claimwick.Platform.Modules",
            PlatformTypeLocator.ResolveNamespace(model, "IStoreConfiguration", "Claimwick.Platform.Persistence"));
        Assert.Equal(
            "Claimwick.Platform.Fallback",
            PlatformTypeLocator.ResolveNamespace(model, "MissingType", "Claimwick.Platform.Fallback"));
        Assert.Equal(
            "Claimwick.Platform.Fallback",
            PlatformTypeLocator.ResolveNamespace(model, "AbsentType", "Claimwick.Platform.Fallback"));
    }

    /// <summary>Discovers nested Kernel namespaces on disk under *.Kernel when SourceTrees does not contain them.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResolvesIntegrationEventNamespaceFromKernelRootOnDisk()
    {
        using var temp = ModelFixture.Prepare("small");
        var kernelMessagingDir = Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Kernel", "Messaging", "Events");
        Directory.CreateDirectory(kernelMessagingDir);
        File.WriteAllText(
            Path.Combine(kernelMessagingDir, "IIntegrationEvent.cs"),
            "namespace Claimwick.Kernel.Messaging.Events;\n\npublic interface IIntegrationEvent { }\n");

        var model = TestModel.Model(TestModel.Config(temp.Path));

        Assert.Equal(
            "Claimwick.Kernel.Messaging.Events",
            PlatformTypeLocator.ResolveNamespace(model, "IIntegrationEvent", "Claimwick.Kernel.Messaging"));
    }

    /// <summary>NotificationsRenderer resolves and deduplicates nested messenger and NotificationEnvelope namespaces in both Dispatcher and JournalAssertions, including when messengerInterface is qualified.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NotificationsRendererResolvesNestedAndQualifiedPlatformNamespaces()
    {
        using var temp = ModelFixture.Prepare("small");
        var messagingDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Messaging");
        Directory.CreateDirectory(Path.Combine(messagingDir, "Communications"));
        Directory.CreateDirectory(Path.Combine(messagingDir, "Envelopes"));

        File.WriteAllText(
            Path.Combine(messagingDir, "Communications", "IMessenger.cs"),
            "namespace Library.Platform.Messaging.Communications;\n\npublic interface IMessenger { }\n");
        File.WriteAllText(
            Path.Combine(messagingDir, "Envelopes", "NotificationEnvelope.cs"),
            "namespace Library.Platform.Messaging.Envelopes;\n\npublic sealed record NotificationEnvelope(string TemplateKey);\n");

        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: notifications
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              portStubPath: apps/api/tests/Library.Stubs/{Module}
            """);

        var notification = TestModel.Record(
            "notification",
            "notification/lending.loan-due-reminder",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "notifications", "loan-due-reminder", "loan-due-reminder.yaml"),
            """
            {
              "title": "Loan due reminder",
              "summary": "The reader hears that a loan is due soon.",
              "template": "loan-due-reminder-reader",
              "audience": ["actor/reader"],
              "channels": ["email"],
              "via": "external-system/mail",
              "deduplicationKey": "loan-due-{loanId}",
              "parameters": ["loanId"],
              "typedParameters": [{"name":"loanId","type":"id","identifies":"aggregate/lending.loan","required":true}],
              "locale": "en"
            }
            """);
        var mail = TestModel.Record(
            "external-system",
            "external-system/mail",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "external-systems", "mail", "mail.yaml"),
            "{\"summary\":\"Sends mail.\",\"vendor\":\"Fixture mail\",\"represents\":\"actor/reader\"}");

        var model = TestModel.Model(TestModel.Config(temp.Path), notification, mail);
        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var dispatcher = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Platform.Messaging.Communications;", dispatcher.Content);
        Assert.Contains("using Library.Platform.Messaging.Envelopes;", dispatcher.Content);
        Assert.DoesNotContain("using Library.Platform.Messaging;", dispatcher.Content);

        var journal = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NotificationJournalAssertions.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Platform.Messaging.Envelopes;", journal.Content);
        Assert.DoesNotContain("using Library.Platform.Messaging;", journal.Content);

        var qualifiedDispatcher = NotificationsRenderer.RenderDispatcherDotnet(
            new NotificationsRenderer.NotificationSpec(
                "notification/lending.loan-due-reminder",
                "loan-due-reminder",
                "The reader hears that a loan is due soon.",
                [new("loanId", "id", "LoanId", "aggregate/lending.loan", true, "LoanId")],
                "ReaderId",
                "en",
                "loan-due-reminder-reader",
                ["email"],
                null,
                "loan-due-{loanId}"),
            "Library.Lending.Application.Notifications.LoanDueReminder",
            "Library",
            "Library.Platform.Messaging.Communications.IMessenger",
            includeSendAsync: true,
            model: model);

        Assert.Contains("using Library.Platform.Messaging.Communications;", qualifiedDispatcher);
        Assert.Contains("using Library.Platform.Messaging.Envelopes;", qualifiedDispatcher);
    }

    /// <summary>CommandHandlersRenderer resolves IHandledClock from its nested Platform namespace instead of hardcoding Platform.Messaging.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CommandHandlersRendererResolvesNestedHandledClockNamespace()
    {
        using var temp = ModelFixture.Prepare("small");
        var clockDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Persistence", "Clock");
        Directory.CreateDirectory(clockDir);
        File.WriteAllText(
            Path.Combine(clockDir, "IHandledClock.cs"),
            "namespace Library.Platform.Persistence.Clock;\n\npublic interface IHandledClock { System.DateTimeOffset Now { get; } }\n");

        var useCasesRoot = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases");

        if (Directory.Exists(useCasesRoot))
        {
            foreach (var handHandler in Directory.EnumerateFiles(useCasesRoot, "*CommandHandler.cs", SearchOption.AllDirectories))
            {
                File.Delete(handHandler);
            }
        }

        var extendLoanPath = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml");
        var text = File.ReadAllText(extendLoanPath);
        text = text.Replace("kind: command\n", "kind: command\nwrites:\n- aggregate/lending.loan\n", StringComparison.Ordinal);
        text = text.Replace(
            "idempotency:",
            "- name: handledAt\n  meaning: The instant the extension is handled.\n  type: date-time\n  required: true\n  origin: caller\n  classification: internal\nidempotency:",
            StringComparison.Ordinal);
        File.WriteAllText(extendLoanPath, text);

        SyncCommandTests.AppendGenerate(
            temp.Path,
            """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              clockAbstraction: handled-clock
            """);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)));
        var handler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommandHandler.generated.cs", StringComparison.Ordinal));

        Assert.Contains("using Library.Platform.Persistence.Clock;", handler.Content);
        Assert.DoesNotContain("using Library.Platform.Messaging;", handler.Content);
    }

    /// <summary>QueryHandlersRenderer emits a using directive for the resolved DocumentSql namespace when Marten state filters emit DocumentSql calls.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void QueryHandlersRendererResolvesDocumentSqlNamespaceWhenReferenced()
    {
        using var temp = ModelFixture.Prepare("small");
        var docSqlDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Persistence", "Documents");
        Directory.CreateDirectory(docSqlDir);
        File.WriteAllText(
            Path.Combine(docSqlDir, "DocumentSql.cs"),
            "namespace Library.Platform.Persistence.Documents;\n\npublic static class DocumentSql { public static string StateIs(string code) => code; }\n");

        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: query-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: marten-standard
            """);

        var listLoansFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "ListLoans");

        if (Directory.Exists(listLoansFolder))
        {
            Directory.Delete(listLoansFolder, recursive: true);
        }

        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """
            {
              "data": [
                {"name": "code", "meaning": "Code.", "type": "text", "required": true}
              ],
              "states": [
                {"name": "active", "meaning": "Active."},
                {"name": "returned", "meaning": "Returned."}
              ]
            }
            """);
        var query = TestModel.Record(
            "use-case",
            "use-case/lending.list-loans",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml"),
            """
            {
              "kind": "query",
              "paging": {"mode": "pages", "defaultLimit": 25, "maxLimit": 100, "order": "Code."},
              "inputs": [
                {"name": "state", "meaning": "State.", "type": "choice", "choices": ["active", "returned"], "required": false, "origin": "caller", "classification": "internal"}
              ],
              "outputs": {
                "include": {
                  "loans": {
                    "reads": ["aggregate/lending.loan"],
                    "fields": [
                      {
                        "name": "loans",
                        "meaning": "Loans.",
                        "type": "list",
                        "items": {"fields": [{"name": "code", "meaning": "Code.", "type": "text", "required": true}]}
                      }
                    ]
                  }
                }
              }
            }
            """);

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), aggregate, query));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("using Library.Platform.Persistence.Documents;", file.Content);
        Assert.Contains("candidate.MatchesSql(DocumentSql.StateIs(query.State))", file.Content);
    }

    /// <summary>MartenConfigurationsRenderer resolves IStoreConfiguration and IModuleDocumentStore namespaces and suppresses generation when a non-partial store configuration already exists.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenConfigurationsRendererResolvesPlatformModulesAndRespectsPartiality()
    {
        using var temp = ModelFixture.Prepare("small");
        var modulesDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Modules");
        Directory.CreateDirectory(modulesDir);
        File.WriteAllText(
            Path.Combine(modulesDir, "IStoreConfiguration.cs"),
            "namespace Library.Platform.Modules;\n\npublic interface IStoreConfiguration { }\npublic interface IModuleDocumentStore { }\n");

        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: marten-configurations
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: marten-module-store
            """);

        var copy = new Record
        {
            Type = RecordTypes.Aggregate,
            Id = "aggregate/lending.copy",
            Title = "aggregate/lending.copy",
            Module = "lending",
            Raw = JsonElement.Parse("{}"),
        };

        var persistenceDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistenceDir);

        // Partial companion allows generated file and resolves Library.Platform.Modules.
        File.WriteAllText(
            Path.Combine(persistenceDir, "LendingStoreConfiguration.cs"),
            "namespace Library.Lending.Infrastructure.Persistence;\n\ninternal sealed partial class LendingStoreConfiguration { }\n");

        var partialPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), copy));
        var partialFile = Assert.Single(partialPlan.Files);
        Assert.Contains("using Library.Platform.Modules;", partialFile.Content);
        Assert.DoesNotContain("using Library.Platform.Persistence;", partialFile.Content);

        // Non-partial hand-written configuration suppresses generation.
        File.WriteAllText(
            Path.Combine(persistenceDir, "LendingStoreConfiguration.cs"),
            "namespace Library.Lending.Infrastructure.Persistence;\n\ninternal sealed class LendingStoreConfiguration { }\n");

        var nonPartialPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), copy));
        Assert.Empty(nonPartialPlan.Files);
    }
}

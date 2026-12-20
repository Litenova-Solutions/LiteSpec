using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves <c>reaction-dispatch</c> process sync generates one
///     <c>{Command}Dispatch</c> factory in the owning module's <c>Contracts</c>
///     folder for every cross-module command a process dispatches, including a
///     command no other module declares public, and none for a same-module command.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class ProcessDispatchPrecisionTests
{
    /// <summary>Expected suffix of the generated cross-module dispatch factory path.</summary>
    private static readonly string FactorySuffix = Path.Combine(
        "Library.Notifications",
        "Contracts",
        "Module",
        "SendReminder",
        "Inputs",
        "SendReminderCommandDispatch.generated.cs");

    /// <summary>
    ///     A process in one module dispatching a command owned by another module
    ///     generates the command's dispatch factory once in that module's Contracts
    ///     folder, even when the command declares no module in <c>via</c>, and
    ///     generates no factory for its same-module completion command.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Cross-module process step generates its CommandDispatch factory in Contracts")]
    public Task CrossModuleProcessStepGeneratesCommandDispatchFactoryInContracts()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(CrossModuleModel(temp.Path, declareVia: false));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(FactorySuffix, factory.AbsolutePath);
        Assert.Contains("namespace Library.Notifications.Contracts.Module.SendReminder.Inputs;", factory.Content);
        Assert.Contains("using Library.Notifications.Application.UseCases.Module.SendReminder.Inputs;", factory.Content);
        Assert.Contains("internal static class SendReminderCommandDispatch", factory.Content);
        Assert.Contains("SendReminderCommand Command, CommandMediationSettings Settings) ForSystem(", factory.Content);
        Assert.Contains("Guid tenantId", factory.Content);
        Assert.DoesNotContain(
            plan.Files,
            file => file.AbsolutePath.Contains("ExtendLoanCommandDispatch", StringComparison.Ordinal));

        var orchestrator = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("LoanFollowUpProcessOrchestrator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("new SendReminderCommand(", orchestrator.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A cross-module command that declares a consuming module in <c>via</c>
    ///     still gets its dispatch factory from the reaction-dispatch plan.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Public cross-module process step also generates its CommandDispatch factory")]
    public Task PublicCrossModuleProcessStepAlsoGeneratesCommandDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(CrossModuleModel(temp.Path, declareVia: true));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(FactorySuffix, factory.AbsolutePath);
        Assert.Contains("public static class SendReminderCommandDispatch", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A hand-written <c>{Command}Dispatch.cs</c> in the Contracts Inputs folder
    ///     suppresses the generated dispatch factory for that command.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Hand-written dispatch factory suppresses the generated factory")]
    public Task HandWrittenDispatchFactorySuppressesGeneratedFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var inputsFolder = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Notifications",
            "Contracts",
            "Module",
            "SendReminder",
            "Inputs");
        Directory.CreateDirectory(inputsFolder);
        File.WriteAllText(
            Path.Combine(inputsFolder, "SendReminderCommandDispatch.cs"),
            "namespace Library.Notifications.Contracts.Module.SendReminder.Inputs;\n");

        var plan = BuildPlan(CrossModuleModel(temp.Path, declareVia: false));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A reaction in one module running a command owned by another module
    ///     generates the command's dispatch factory once in that module's
    ///     Contracts folder.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Cross-module reaction effect generates its CommandDispatch factory in Contracts")]
    public Task CrossModuleReactionEffectGeneratesCommandDispatchFactoryInContracts()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(CrossModuleReactionModel(temp.Path));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(FactorySuffix, factory.AbsolutePath);
        Assert.Contains("using Library.Notifications.Application.UseCases.Module.SendReminder.Inputs;", factory.Content);
        Assert.Contains("internal static class SendReminderCommandDispatch", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     In an unfiltered full build, a public cross-module command referenced by a
    ///     process gets exactly one dispatch factory: the one the
    ///     <c>use-case-messages</c> collect emits, with no duplicate from the
    ///     reaction-dispatch collect at the same path.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Full sync emits a public cross-module dispatch factory exactly once")]
    public Task FullSyncEmitsPublicCrossModuleDispatchFactoryExactlyOnce()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableBothSyncTargets(temp.Path);

        var plan = BuildFullPlan(CrossModuleModel(temp.Path, declareVia: true));

        Assert.Empty(plan.Errors);
        Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        return Task.CompletedTask;
    }

    /// <summary>
    ///     In an unfiltered full build, a module-private cross-module command gets
    ///     exactly one dispatch factory from the reaction-dispatch collect, because
    ///     the <c>use-case-messages</c> collect emits no factory for it.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Full sync emits a private cross-module dispatch factory exactly once")]
    public Task FullSyncEmitsPrivateCrossModuleDispatchFactoryExactlyOnce()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableBothSyncTargets(temp.Path);

        var plan = BuildFullPlan(CrossModuleModel(temp.Path, declareVia: false));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal static class SendReminderCommandDispatch", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A process whose orchestrator specification cannot be built (here a required
    ///     step input the trigger does not carry, the failure a hand-written
    ///     orchestrator suppressor demotes to shape-refused) still generates the
    ///     dispatch factory for its cross-module step command.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Process with unbuildable spec still generates its cross-module dispatch factory")]
    public Task UnbuildableProcessStillGeneratesCrossModuleDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(CrossModuleUnmappableModel(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("loan-follow-up", StringComparison.Ordinal));
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(FactorySuffix, factory.AbsolutePath);
        Assert.Contains("internal static class SendReminderCommandDispatch", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A job in one module running a command owned by another module generates
    ///     the command's dispatch factory once in that module's Contracts folder.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Cross-module job effect generates its CommandDispatch factory in Contracts")]
    public Task CrossModuleJobEffectGeneratesCommandDispatchFactoryInContracts()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var plan = BuildPlan(CrossModuleJobModel(temp.Path));

        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(FactorySuffix, factory.AbsolutePath);
        Assert.Contains("using Library.Notifications.Application.UseCases.Module.SendReminder.Inputs;", factory.Content);
        Assert.Contains("internal static class SendReminderCommandDispatch", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A hand-written command whose record primary constructor carries a derived workspace
    ///     parameter and a money parameter generates a dispatch factory whose <c>ForSystem</c>
    ///     parameters and construction forward the exact constructor parameters in order, with
    ///     the using directives the command file writes.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Hand-written command constructor parameters are mirrored by the dispatch factory")]
    public Task HandWrittenCommandConstructorParametersAreMirroredByDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications", "Application", "UseCases", "Module", "SendReminder", "Inputs"),
            "SendReminderCommand.cs",
            """
            using Library.Notifications.Domain.Workspaces.Identifiers;
            using Library.Notifications.Kernel.Values;

            namespace Library.Notifications.Application.UseCases.Module.SendReminder.Inputs;

            public sealed record SendReminderCommand(ReminderId ReminderId, Money Amount, string Note, WorkspaceId Workspace);
            """);

        var plan = BuildPlan(DerivedCrossModuleModel(temp.Path));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Notifications.Domain.Workspaces.Identifiers;", factory.Content);
        Assert.Contains("using Library.Notifications.Kernel.Values;", factory.Content);
        Assert.Contains("        Money amount,", factory.Content);
        Assert.Contains("        WorkspaceId workspace)", factory.Content);
        Assert.Contains(
            "        var command = new SendReminderCommand(\n"
            + "            reminderId,\n"
            + "            amount,\n"
            + "            note,\n"
            + "            workspace);",
            factory.Content);
        Assert.DoesNotContain("new SendReminderCommand()", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A hand-written command class with an explicit constructor carrying a derived
    ///     workspace parameter generates a dispatch factory that mirrors that exact
    ///     constructor instead of the record inputs.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Hand-written explicit constructor is mirrored by the dispatch factory")]
    public Task HandWrittenExplicitConstructorIsMirroredByDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications", "Application", "UseCases", "Module", "SendReminder", "Inputs"),
            "SendReminderCommand.cs",
            """
            using Library.Notifications.Domain.Workspaces.Identifiers;

            namespace Library.Notifications.Application.UseCases.Module.SendReminder.Inputs;

            public sealed class SendReminderCommand
            {
                public SendReminderCommand(ReminderId reminderId, string note, WorkspaceId workspace)
                {
                    ReminderId = reminderId;
                    Note = note;
                    Workspace = workspace;
                }

                public ReminderId ReminderId { get; }

                public string Note { get; }

                public WorkspaceId Workspace { get; }
            }
            """);

        var plan = BuildPlan(DerivedCrossModuleModel(temp.Path));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Notifications.Domain.Workspaces.Identifiers;", factory.Content);
        Assert.Contains(
            "        var command = new SendReminderCommand(\n"
            + "            reminderId,\n"
            + "            note,\n"
            + "            workspace);",
            factory.Content);
        Assert.DoesNotContain("Money amount", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A command declared in a separate Contracts project whose constructor carries a
    ///     parameter type declared only in the module domain folder generates no dispatch
    ///     factory; the skip is reported as a warning and a shape-refused audit entry.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Contracts project command with a domain-only parameter type skips its dispatch factory")]
    public Task ContractsProjectCommandWithDomainOnlyParameterSkipsDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications.Contracts", "Module", "SendReminder", "Inputs"),
            "SendReminderCommand.cs",
            """
            using Library.Notifications.Domain.Ledgers.Identifiers;

            namespace Library.Notifications.Contracts.Module.SendReminder.Inputs;

            public sealed record SendReminderCommand(LedgerReference Ledger, ReminderId ReminderId, string Note);
            """);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications.Contracts", "Domain", "Reminders", "Identifiers"),
            "ReminderId.cs",
            """
            namespace Library.Notifications.Domain.Reminders.Identifiers;

            public readonly record struct ReminderId(System.Guid Value);
            """);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications", "Domain", "Ledgers", "Identifiers"),
            "LedgerReference.cs",
            """
            namespace Library.Notifications.Domain.Ledgers.Identifiers;

            public readonly record struct LedgerReference(System.Guid Value);
            """);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            ContractsDerivedModel(temp.Path),
            new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", AuditSink: audit));

        Assert.DoesNotContain(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(
            plan.Errors,
            error => error.Contains("LedgerReference", StringComparison.Ordinal)
                && error.Contains("skipped", StringComparison.Ordinal));
        Assert.Contains(
            audit,
            entry => entry.Status == "shape-refused" && entry.RecordId == "use-case/notifications.send-reminder");
        return Task.CompletedTask;
    }

    /// <summary>
    ///     A public command declared in Contracts whose required init properties reference
    ///     typed identifiers declared in per-aggregate files (a generated file in its own
    ///     Contracts aggregate folder and a hand-written file in another module's Contracts
    ///     aggregate folder) generates its dispatch factory cleanly with exact property
    ///     names and usings.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact(DisplayName = "Contracts command using per-aggregate typed identifier files generates its dispatch factory")]
    public Task ContractsCommandWithPerAggregateTypedIdFilesGeneratesDispatchFactory()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications.Contracts", "Module", "SendReminder", "Inputs"),
            "SendReminderCommand.cs",
            """
            using Library.Notifications.Contracts;
            using Library.Tenancy.Contracts;

            namespace Library.Notifications.Contracts.Module.SendReminder.Inputs;

            public sealed record SendReminderCommand
            {
                public required TenantWorkspaceId Workspace { get; init; }
                public required ReminderId ReminderId { get; init; }
                public required string Note { get; init; }
            }
            """);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Notifications.Contracts", "Reminders"),
            "ReminderId.generated.cs",
            """
            namespace Library.Notifications.Contracts;

            public readonly record struct ReminderId(System.Guid Value);
            """);
        WriteCommandFile(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Tenancy.Contracts", "TenantWorkspaces"),
            "TenantWorkspaceId.cs",
            """
            namespace Library.Tenancy.Contracts;

            public readonly record struct TenantWorkspaceId(System.Guid Value);
            """);

        var plan = BuildPlan(ContractsDerivedModel(temp.Path));

        Assert.Empty(plan.Errors);
        var factory = Assert.Single(
            plan.Files,
            file => file.AbsolutePath.EndsWith("SendReminderCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Notifications.Contracts;", factory.Content);
        Assert.Contains("using Library.Tenancy.Contracts;", factory.Content);
        Assert.Contains("TenantWorkspaceId workspace,", factory.Content);
        Assert.Contains("ReminderId reminderId,", factory.Content);
        Assert.Contains("Workspace = workspace,", factory.Content);
        Assert.Contains("ReminderId = reminderId,", factory.Content);
        return Task.CompletedTask;
    }

    /// <summary>Builds a model whose lending processes dispatch a notifications command and complete with a lending command.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <param name="declareVia">Whether the notifications command declares the lending module in <c>via</c>.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel CrossModuleModel(string root, bool declareVia)
    {
        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true},
                {"name": "note", "type": "text", "required": true},
                {"name": "days", "type": "integer", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var viaLine = declareVia ? "\"via\": [\"module/lending\"]," : string.Empty;
        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            $$"""
            {
              "title": "Send Reminder",
              "kind": "command",
              {{viaLine}}
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Extension days."}
              ],
              "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}
            }
            """);

        var followUp = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending", "module/notifications"],
              "steps": [
                {"id": "send-reminder", "runs": "use-case/notifications.send-reminder"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var fastFollowUp = TestModel.Record(
            "process",
            "process/lending.fast-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "fast-follow-up", "fast-follow-up.yaml"),
            """
            {
              "title": "Fast Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending", "module/notifications"],
              "steps": [
                {"id": "send-reminder", "runs": "use-case/notifications.send-reminder"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregateRecord(root),
            borrowedEvent,
            sendReminderCmd,
            extendCmd,
            followUp,
            fastFollowUp);
    }

    /// <summary>Builds a model whose lending reaction runs a notifications command.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel CrossModuleReactionModel(string root)
    {
        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true},
                {"name": "note", "type": "text", "required": true},
                {"name": "days", "type": "integer", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            """
            {
              "title": "Send Reminder",
              "kind": "command",
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.remind-on-borrow",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", "remind-on-borrow", "remind-on-borrow.yaml"),
            """
            {
              "title": "Remind On Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/notifications.send-reminder",
                  "from": {"reminderId": "reminderId", "note": "note"}
                }
              ]
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregateRecord(root),
            borrowedEvent,
            sendReminderCmd,
            reaction);
    }

    /// <summary>Builds a model whose lending job runs a notifications command.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel CrossModuleJobModel(string root)
    {
        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            """
            {
              "title": "Send Reminder",
              "kind": "command",
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."}
              ]
            }
            """);

        var job = TestModel.Record(
            "job",
            "job/lending.remind-overdue",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "jobs", "remind-overdue", "remind-overdue.yaml"),
            """
            {
              "title": "Remind Overdue",
              "kind": "scheduled",
              "schedule": {"every": "PT15M"},
              "effects": [
                {"runs": "use-case/notifications.send-reminder"}
              ]
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            sendReminderCmd,
            job);
    }

    /// <summary>Builds a model whose lending process trigger lacks one required step input, so its orchestrator specification cannot be built.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel CrossModuleUnmappableModel(string root)
    {
        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            """
            {
              "title": "Send Reminder",
              "kind": "command",
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Extension days."}
              ],
              "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}
            }
            """);

        var followUp = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending", "module/notifications"],
              "steps": [
                {"id": "send-reminder", "runs": "use-case/notifications.send-reminder"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregateRecord(root),
            borrowedEvent,
            sendReminderCmd,
            extendCmd,
            followUp);
    }

    /// <summary>Builds a model whose lending process dispatches a notifications command carrying a money input and a derived workspace input.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel DerivedCrossModuleModel(string root)
    {
        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true},
                {"name": "amount", "type": "money", "required": true},
                {"name": "note", "type": "text", "required": true},
                {"name": "days", "type": "integer", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            """
            {
              "title": "Send Reminder",
              "kind": "command",
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "amount", "type": "money", "required": true, "origin": "caller", "meaning": "Amount."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."},
                {"name": "workspace", "type": "id", "required": true, "origin": "derived", "meaning": "Workspace."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Extension days."}
              ],
              "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}
            }
            """);

        var followUp = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending", "module/notifications"],
              "steps": [
                {"id": "send-reminder", "runs": "use-case/notifications.send-reminder"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregateRecord(root),
            borrowedEvent,
            sendReminderCmd,
            extendCmd,
            followUp);
    }

    /// <summary>Builds a model whose lending process dispatches a public notifications command carrying a derived ledger input.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The hand-built project model.</returns>
    private static LiteSpec.Cli.Model.ProjectModel ContractsDerivedModel(string root)
    {
        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true},
                {"name": "note", "type": "text", "required": true},
                {"name": "days", "type": "integer", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var sendReminderCmd = TestModel.Record(
            "use-case",
            "use-case/notifications.send-reminder",
            Path.Combine(root, ".litespec", "behavior", "modules", "notifications", "use-cases", "send-reminder", "send-reminder.yaml"),
            """
            {
              "title": "Send Reminder",
              "kind": "command",
              "via": ["module/lending"],
              "inputs": [
                {"name": "reminderId", "type": "id", "identifies": "aggregate/notifications.reminder", "required": true, "origin": "caller", "meaning": "Reminder."},
                {"name": "note", "type": "text", "required": true, "origin": "caller", "meaning": "Note."},
                {"name": "ledger", "type": "text", "required": true, "origin": "derived", "meaning": "Ledger."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Extension days."}
              ],
              "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}
            }
            """);

        var followUp = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending", "module/notifications"],
              "steps": [
                {"id": "send-reminder", "runs": "use-case/notifications.send-reminder"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregateRecord(root),
            borrowedEvent,
            sendReminderCmd,
            extendCmd,
            followUp);
    }

    /// <summary>Writes one hand-written C# source file into the prepared fixture folder.</summary>
    /// <param name="folder">The folder holding the file.</param>
    /// <param name="fileName">The file name.</param>
    /// <param name="content">The file text.</param>
    private static void WriteCommandFile(string folder, string fileName, string content)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), content + "\n");
    }

    /// <summary>The lending loan aggregate record declaring the folder the completion command sits in.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    /// <returns>The aggregate record.</returns>
    private static LiteSpec.Cli.Model.Records.Record LoanAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loans.yaml"),
            """{"title": "Loans", "states": ["active", "returned"]}""");

    /// <summary>Builds the sync plan of one model filtered to reaction-dispatch.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

    /// <summary>Builds the unfiltered full sync plan of one model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildFullPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions());

    /// <summary>Appends the reaction-dispatch sync target to the fixture project.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    private static void EnableReactionDispatchSync(string root)
    {
        var text =
            "sync:\n"
            + "- kind: reaction-dispatch\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n";
        SyncCommandTests.AppendGenerate(root, text);
    }

    /// <summary>Appends the use-case-messages and reaction-dispatch sync targets to the fixture project.</summary>
    /// <param name="root">The prepared fixture root folder.</param>
    private static void EnableBothSyncTargets(string root)
    {
        var text =
            "sync:\n"
            + "- kind: use-case-messages\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n"
            + "- kind: reaction-dispatch\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n";
        SyncCommandTests.AppendGenerate(root, text);
    }
}

using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2071, the system identity tenancy rule.</summary>
public sealed class SystemIdentityTenancyAnalyzerTests
{
    /// <summary>The mediators, identities, settings, and tenancy definitions the test sources name.</summary>
    private const string Prefix = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Mediation.Abstractions
        {
            public sealed record ExecutionIdentity
            {
                public static ExecutionIdentity System { get; } = new ExecutionIdentity();

                public string TenantId { get; init; } = "";

                public static ExecutionIdentity ForTenant(string tenantId) => new ExecutionIdentity { TenantId = tenantId };

                public static ExecutionIdentity AsSystem() => System;

                public static ExecutionIdentity AsSystemInTenant(string tenantId) => ForTenant(tenantId);
            }

            public sealed class CommandMediationSettings
            {
                public CommandMediationSettings()
                {
                }

                public CommandMediationSettings(ExecutionIdentity identity)
                {
                    Identity = identity;
                }

                public ExecutionIdentity Identity { get; init; } = ExecutionIdentity.System;

                public static CommandMediationSettings AsSystem() => new CommandMediationSettings { Identity = ExecutionIdentity.System };

                public static CommandMediationSettings AsSystemInTenant(string tenantId) =>
                    new CommandMediationSettings { Identity = ExecutionIdentity.ForTenant(tenantId) };
            }

            public sealed class QueryMediationSettings
            {
                public QueryMediationSettings()
                {
                }

                public QueryMediationSettings(ExecutionIdentity identity)
                {
                    Identity = identity;
                }

                public ExecutionIdentity Identity { get; init; } = ExecutionIdentity.System;

                public static QueryMediationSettings AsSystem() => new QueryMediationSettings { Identity = ExecutionIdentity.System };

                public static QueryMediationSettings AsSystemInTenant(string tenantId) =>
                    new QueryMediationSettings { Identity = ExecutionIdentity.ForTenant(tenantId) };
            }

            public interface IExecutionIdentityProvider
            {
                ExecutionIdentity Identity { get; }
            }
        }

        namespace LiteBus.Commands.Abstractions
        {
            using LiteBus.Mediation.Abstractions;

            public interface ICommandMediator
            {
                Task SendAsync<TCommand>(TCommand command, CommandMediationSettings settings, CancellationToken cancellationToken);

                Task SendAsync<TCommand>(TCommand command, CancellationToken cancellationToken);

                Task TrySendAsync<TCommand>(TCommand command, CommandMediationSettings settings, CancellationToken cancellationToken);

                Task<TAnswer> EvaluateAsync<TCommand, TAnswer>(TCommand command, CommandMediationSettings settings, CancellationToken cancellationToken);
            }
        }

        namespace LiteBus.Queries.Abstractions
        {
            using LiteBus.Mediation.Abstractions;

            public interface IQueryMediator
            {
                Task<TAnswer> QueryAsync<TQuestion, TAnswer>(TQuestion question, QueryMediationSettings settings, CancellationToken cancellationToken);

                Task<TAnswer?> TryQueryAsync<TQuestion, TAnswer>(TQuestion question, QueryMediationSettings settings, CancellationToken cancellationToken);

                Task StreamAsync<TQuestion>(TQuestion question, QueryMediationSettings settings, CancellationToken cancellationToken);
            }
        }

        namespace Claimwick.Spending.Application
        {
            public interface ITenancyDefinition<TMessage>
            {
                TenancyDeclaration Tenancy { get; }
            }

            public sealed class TenancyDeclaration
            {
                public static TenancyDeclaration Required() => new TenancyDeclaration();

                public static TenancyDeclaration CrossTenant(string reason) => new TenancyDeclaration();

                public static TenancyDeclaration None(string reason) => new TenancyDeclaration();

                public static TenancyDeclaration Optional() => new TenancyDeclaration();
            }

            public sealed record SubmitExpenseCommand(string Reference);

            public sealed record ListExpensesQuery(string Reference);

            public sealed record PublicReportQuery(string Reference);

            public sealed record UnscopedQuery(string Reference);

            internal sealed class SubmitExpenseCommandTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
            {
                public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
            }

            internal sealed class ListExpensesQueryTenancyDefinition : ITenancyDefinition<ListExpensesQuery>
            {
                public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
            }

            internal sealed class PublicReportQueryTenancyDefinition : ITenancyDefinition<PublicReportQuery>
            {
                public TenancyDeclaration Tenancy => TenancyDeclaration.CrossTenant("head office reads every tenant");
            }
        }

        """;

    /// <summary>The project file the record-backed tests hand the analyzer.</summary>
    private const string ProjectFile = """
        schemaVersion: 1
        project:
          name: Claimwick
        marks: xml
        paths:
          docs: .litespec
        """;

    /// <summary>Returns a use-case record file stating one tenant reach.</summary>
    /// <param name="tenant">The access tenant value the record states.</param>
    /// <param name="name">The use-case name segment the record states.</param>
    /// <param name="title">The use-case title the record states.</param>
    /// <returns>The record file path and text for the named use case.</returns>
    private static (string Path, string Source) UseCaseRecord(string tenant, string name = "submit-expense", string title = "Submit Expense") =>
        ("/repo/.litespec/use-cases/" + name + ".yaml", $$"""
            type: use-case
            id: use-case/spending.{{name}}
            title: {{title}}
            kind: command
            access:
              grant: signed-in
              tenant: {{tenant}}
            """);

    /// <summary>LS2071 reports a dispatch whose settings name the tenantless system identity for a required message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch whose settings name the tenantless system identity for a required message")]
    public Task ReportsASystemIdentityDispatchToARequiredMessage() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.{|LS2071:SendAsync|}(new SubmitExpenseCommand("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a dispatch whose settings constructor takes the system identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch whose settings constructor takes the system identity")]
    public Task ReportsASystemIdentityPassedToTheSettingsConstructor() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.{|LS2071:TrySendAsync|}(new SubmitExpenseCommand("r1"), new CommandMediationSettings(ExecutionIdentity.System), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a dispatch through the AsSystem settings helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch through the AsSystem settings helper")]
    public Task ReportsAnAsSystemSettingsDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.{|LS2071:SendAsync|}(new SubmitExpenseCommand("r1"), CommandMediationSettings.AsSystem(), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a dispatch whose local identity traces to the system identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch whose local identity traces to the system identity")]
    public Task ReportsALocalSystemIdentityDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken)
                        {
                            var identity = ExecutionIdentity.System;
                            var settings = new CommandMediationSettings { Identity = identity };
                            return _commands.{|LS2071:SendAsync|}(new SubmitExpenseCommand("r1"), settings, cancellationToken);
                        }
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a dispatch through a helper that builds system settings.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch through a helper that builds system settings")]
    public Task ReportsAHelperBuiltSettingsDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.{|LS2071:SendAsync|}(new SubmitExpenseCommand("r1"), BuildSettings(), cancellationToken);

                        private static CommandMediationSettings BuildSettings() =>
                            new CommandMediationSettings { Identity = ExecutionIdentity.System };
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a query dispatch under the tenantless system identity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a query dispatch under the tenantless system identity")]
    public Task ReportsASystemIdentityQueryDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.ListExpenses
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Mediation.Abstractions;
                    using LiteBus.Queries.Abstractions;

                    internal sealed class ExpenseLister
                    {
                        private readonly IQueryMediator _queries;

                        public ExpenseLister(IQueryMediator queries)
                        {
                            _queries = queries;
                        }

                        public Task<string?> HandleAsync(CancellationToken cancellationToken) =>
                            _queries.{|LS2071:QueryAsync|}<ListExpensesQuery, string?>(new ListExpensesQuery("r1"), QueryMediationSettings.AsSystem(), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 reports a dispatch whose field traces to system settings.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a dispatch whose field traces to system settings")]
    public Task ReportsAFieldTracedSettingsDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private static readonly CommandMediationSettings Settings =
                            new CommandMediationSettings { Identity = ExecutionIdentity.System };

                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.{|LS2071:SendAsync|}(new SubmitExpenseCommand("r1"), Settings, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts the system identity with a tenant assigned.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts the system identity with a tenant assigned")]
    public Task AcceptsASystemIdentityWithATenant() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(string tenantId, CancellationToken cancellationToken) =>
                            _commands.SendAsync(
                                new SubmitExpenseCommand("r1"),
                                new CommandMediationSettings { Identity = ExecutionIdentity.System with { TenantId = tenantId } },
                                cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts a tenant identity from ForTenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a tenant identity from ForTenant")]
    public Task AcceptsAForTenantIdentity() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(string tenantId, CancellationToken cancellationToken) =>
                            _commands.SendAsync(
                                new SubmitExpenseCommand("r1"),
                                new CommandMediationSettings { Identity = ExecutionIdentity.ForTenant(tenantId) },
                                cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts the AsSystemInTenant settings helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts the AsSystemInTenant settings helper")]
    public Task AcceptsAnAsSystemInTenantDispatch() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(string tenantId, CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), CommandMediationSettings.AsSystemInTenant(tenantId), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts a system dispatch to a cross-tenant message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a system dispatch to a cross-tenant message")]
    public Task AcceptsASystemDispatchToACrossTenantMessage() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.PublicReport
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ReportSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ReportSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new PublicReportQuery("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts a system dispatch to a message with no readable tenancy.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a system dispatch to a message with no readable tenancy")]
    public Task AcceptsASystemDispatchToAnUnscopedMessage() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.Unscoped
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Queries.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class UnscopedReader
                    {
                        private readonly IQueryMediator _queries;

                        public UnscopedReader(IQueryMediator queries)
                        {
                            _queries = queries;
                        }

                        public Task<string?> HandleAsync(CancellationToken cancellationToken) =>
                            _queries.QueryAsync<UnscopedQuery, string?>(new UnscopedQuery("r1"), QueryMediationSettings.AsSystem(), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts a required dispatch that names no settings.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a required dispatch that names no settings")]
    public Task AcceptsARequiredDispatchWithoutSettings() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 accepts a system dispatch from an execution identity provider.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a system dispatch from an execution identity provider")]
    public Task AcceptsASystemDispatchFromAnIdentityProvider() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter : IExecutionIdentityProvider
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public ExecutionIdentity Identity => ExecutionIdentity.System;

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Application/Source.cs");

    /// <summary>LS2071 stays silent in the Platform project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 stays silent in the Platform project")]
    public Task StaysSilentInThePlatformProject() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending.Platform/Application/Source.cs");

    /// <summary>LS2071 stays silent outside Application, Infrastructure, and Worker.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 stays silent outside Application, Infrastructure, and Worker")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<SystemIdentityTenancyAnalyzer>(
            Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """,
            assemblyName: "Claimwick.Spending",
            path: "Claimwick.Spending/Domain/Source.cs");

    /// <summary>LS2071 reports a system dispatch to a message its use-case record scopes to one tenant.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 reports a system dispatch to a message its use-case record scopes to one tenant")]
    public Task ReportsASystemDispatchScopedByTheRecord() =>
        Verify.AnalyzerWithRecordsAsync<SystemIdentityTenancyAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.Unscoped
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Queries.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class UnscopedReader
                    {
                        private readonly IQueryMediator _queries;

                        public UnscopedReader(IQueryMediator queries)
                        {
                            _queries = queries;
                        }

                        public Task<string?> HandleAsync(CancellationToken cancellationToken) =>
                            _queries.{|LS2071:QueryAsync|}<UnscopedQuery, string?>(new UnscopedQuery("r1"), QueryMediationSettings.AsSystem(), cancellationToken);
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("own", "unscoped-query", "Unscoped Query")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2071 accepts a system dispatch to a message its use-case record scopes across tenants.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 accepts a system dispatch to a message its use-case record scopes across tenants")]
    public Task AcceptsASystemDispatchTheRecordScopesAcrossTenants() =>
        Verify.AnalyzerWithRecordsAsync<SystemIdentityTenancyAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.Unscoped
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Queries.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class UnscopedReader
                    {
                        private readonly IQueryMediator _queries;

                        public UnscopedReader(IQueryMediator queries)
                        {
                            _queries = queries;
                        }

                        public Task<string?> HandleAsync(CancellationToken cancellationToken) =>
                            _queries.QueryAsync<UnscopedQuery, string?>(new UnscopedQuery("r1"), QueryMediationSettings.AsSystem(), cancellationToken);
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("cross", "unscoped-query", "Unscoped Query")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2071 stays silent when the tenancy definition and the use-case record disagree.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2071 stays silent when the tenancy definition and the use-case record disagree")]
    public Task StaysSilentWhenTheDefinitionAndRecordDisagree() =>
        Verify.AnalyzerWithRecordsAsync<SystemIdentityTenancyAnalyzer>(
            [("Claimwick.Spending/Application/Source.cs", Prefix + """
                namespace Claimwick.Spending.Application.SubmitExpense
                {
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Claimwick.Spending.Application;
                    using LiteBus.Commands.Abstractions;
                    using LiteBus.Mediation.Abstractions;

                    internal sealed class ExpenseSubmitter
                    {
                        private readonly ICommandMediator _commands;

                        public ExpenseSubmitter(ICommandMediator commands)
                        {
                            _commands = commands;
                        }

                        public Task HandleAsync(CancellationToken cancellationToken) =>
                            _commands.SendAsync(new SubmitExpenseCommand("r1"), new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
                    }
                }
                """)],
            [("/repo/.litespec/project.yaml", ProjectFile), UseCaseRecord("cross")],
            assemblyName: "Claimwick.Spending");
}

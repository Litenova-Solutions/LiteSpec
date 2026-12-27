using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies LS2098-LS2102 anti-cheat analyzers against both real smuggling patterns and clean Billing reference code.</summary>
public sealed class AntiCheatAnalyzerVerification
{
    private const string StubContracts = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand<TResult> { }
            public interface ICommandHandler<TCommand, TResult> where TCommand : ICommand<TResult>
            {
                Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
            }
        }
        namespace LiteBus.Queries.Abstractions
        {
            public interface IQuery<TResult> { }
            public interface IQueryHandler<TQuery, TResult> where TQuery : IQuery<TResult>
            {
                Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
            }
        }
        namespace LiteBus.Messaging.Abstractions
        {
            public interface IMessageContext<TContext> { TContext Value { get; } }
            public interface ICommandContextLoader<TCommand, TContext> { Task<TContext> LoadAsync(TCommand command, CancellationToken ct); }
        }
        namespace LitePersist.Abstractions.Sessions
        {
            public interface IReadSession { }
        }
        """;

    /// <summary>Verifies LS2098 catches file-scoped helper classes smuggled inside an Application handler file.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2098_FlagsFileScopedHelperInApplicationHandlerAsync()
    {
        const string source = """
            namespace Sample.Billing.Application.UseCases.Plans.DraftPlan
            {
                internal sealed class DraftPlanCommandHandler { }
                file static class DraftPlanCommandCursor { }
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Plans/DraftPlan/DraftPlanCommandHandler.cs",
            new FileScopedTypeSmugglingAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS2098")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2099 catches nested value objects inside a repository interface and nested contexts inside a handler.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2099_FlagsNestedTypesInHandlersAndRepositoriesAsync()
    {
        const string repoSource = """
            namespace Sample.Billing.Domain.Subscriptions
            {
                internal interface ISubscriptionRepository
                {
                    internal sealed record NestedValue(string Code);
                }
            }
            """;

        const string handlerSource = """
            namespace Sample.Billing.Application.UseCases.Subscriptions.CancelSubscription
            {
                internal sealed class CancelSubscriptionCommandHandler
                {
                    internal sealed record CancelContext(string Id);
                }
            }
            """;

        var repoDiags = await RunAsync(
            repoSource,
            "/repo/src/Modules/Sample.Billing/Domain/Subscriptions/ISubscriptionRepository.cs",
            new NestedTypeInHandlerOrRepositoryAnalyzer()).ConfigureAwait(false);

        var handlerDiags = await RunAsync(
            handlerSource,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Subscriptions/CancelSubscription/CancelSubscriptionCommandHandler.cs",
            new NestedTypeInHandlerOrRepositoryAnalyzer()).ConfigureAwait(false);

        Expect.That(repoDiags.Count(d => d.Id == "LS2099")).IsEqualTo(1);
        Expect.That(handlerDiags.Count(d => d.Id == "LS2099")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2100 rejects bloated handlers with loops or excessive branching while accepting thin 4-line handlers.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2100_FlagsLoopAndBranchHeavyHandlerButAllowsThinHandlerAsync()
    {
        const string bloatedSource = StubContracts + """
            namespace Sample.Billing.Application.UseCases.Plans.Bloated
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;

                public sealed class BloatedCommand : ICommand<int> { public int[] Items { get; init; } = []; }
                internal sealed class BloatedCommandHandler : ICommandHandler<BloatedCommand, int>
                {
                    public Task<int> HandleAsync(BloatedCommand command, CancellationToken cancellationToken = default)
                    {
                        var total = 0;
                        foreach (var item in command.Items)
                        {
                            total += item;
                        }
                        return Task.FromResult(total);
                    }
                }
            }
            """;

        const string thinSource = StubContracts + """
            namespace Sample.Billing.Application.UseCases.Plans.Thin
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;

                public sealed class ThinCommand : ICommand<int> { }
                internal sealed class ThinCommandHandler : ICommandHandler<ThinCommand, int>
                {
                    public Task<int> HandleAsync(ThinCommand command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(42);
                }
            }
            """;

        var bloatedDiags = await RunAsync(
            bloatedSource,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Plans/Bloated/BloatedCommandHandler.cs",
            new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);

        var thinDiags = await RunAsync(
            thinSource,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Plans/Thin/ThinCommandHandler.cs",
            new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);

        Expect.That(bloatedDiags.Count(d => d.Id == "LS2100")).IsEqualTo(1);
        Expect.That(thinDiags.Count(d => d.Id == "LS2100")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2101 rejects query handlers injecting write-side repositories while accepting IReadSession.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2101_FlagsRepositoryInjectionInQueryHandlerButAllowsReadSessionAsync()
    {
        const string badQuery = StubContracts + """
            namespace Sample.Billing.Domain.Plans { public interface IPlanRepository { } }
            namespace Sample.Billing.Application.UseCases.Plans.ListPlans
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Queries.Abstractions;
                using Sample.Billing.Domain.Plans;

                public sealed class ListPlansQuery : IQuery<int> { }
                internal sealed class ListPlansQueryHandler : IQueryHandler<ListPlansQuery, int>
                {
                    private readonly IPlanRepository _plans;
                    public ListPlansQueryHandler(IPlanRepository plans) { _plans = plans; }
                    public Task<int> HandleAsync(ListPlansQuery query, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        const string goodQuery = StubContracts + """
            namespace Sample.Billing.Application.UseCases.Plans.ListPlans
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Queries.Abstractions;
                using LitePersist.Abstractions.Sessions;

                public sealed class ListPlansQuery : IQuery<int> { }
                internal sealed class ListPlansQueryHandler : IQueryHandler<ListPlansQuery, int>
                {
                    private readonly IReadSession _readSession;
                    public ListPlansQueryHandler(IReadSession readSession) { _readSession = readSession; }
                    public Task<int> HandleAsync(ListPlansQuery query, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        var badDiags = await RunAsync(
            badQuery,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Plans/ListPlans/ListPlansQueryHandler.cs",
            new QueryHandlerRepositoryInjectionAnalyzer()).ConfigureAwait(false);

        var goodDiags = await RunAsync(
            goodQuery,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Plans/ListPlans/ListPlansQueryHandler.cs",
            new QueryHandlerRepositoryInjectionAnalyzer()).ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2101")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2101")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2102 flags retired ContextLoader and IMessageContext usage.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2102_FlagsContextLoaderAndMessageContextAsync()
    {
        const string source = StubContracts + """
            namespace Sample.Billing.Application.UseCases.Subscriptions.CancelSubscription
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;
                using LiteBus.Messaging.Abstractions;

                public sealed class CancelCommand : ICommand<int> { }
                public sealed class CancelContext { }
                internal sealed class CancelCommandHandler : ICommandHandler<CancelCommand, int>
                {
                    private readonly IMessageContext<CancelContext> _context;
                    public CancelCommandHandler(IMessageContext<CancelContext> context) { _context = context; }
                    public Task<int> HandleAsync(CancelCommand command, CancellationToken cancellationToken = default) => Task.FromResult(0);
                }
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/src/Modules/Sample.Billing/Application/UseCases/Subscriptions/CancelSubscription/CancelCommandHandler.cs",
            new ContextLoaderRetiredAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS2102")).IsEqualTo(1);
    }

    /// <summary>Verifies colocated *.Verification assemblies under Modules/ classify as Test and flat aggregate-first Application files pass LS5017.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task ColocatedVerificationAndFlatAggregateApplicationAreRecognizedAsync()
    {
        var layer = ArchitectureLayerResolver.FileLayer(
            "/repo/apps/api/Modules/Billing/NightHall.Billing.Verification/Plans/PlanLifecycleVerification.cs",
            "NightHall.Billing.Verification",
            declared: null);
        Expect.That(layer).IsEqualTo(ArchitectureLayer.Test);

        const string flatCommand = """
            namespace NightHall.Billing.Application.Plans.DraftPlan
            {
                public sealed class DraftPlanCommand { }
                public sealed class DraftPlanCommandResult { }
            }
            """;

        var diagnostics = await RunAsync(
            flatCommand,
            "/repo/apps/api/Modules/Billing/NightHall.Billing/Application/Plans/DraftPlan/DraftPlanCommand.cs",
            new UnclassifiedApplicationRoleAnalyzer()).ConfigureAwait(false);

        Expect.That(diagnostics.Count(d => d.Id == "LS5017")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        string path,
        DiagnosticAnalyzer analyzer)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };
        var compilation = CSharpCompilation.Create(
            "Sample.Billing",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}

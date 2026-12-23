using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2097, false-pattern discipline in Application and module code.</summary>
public sealed class FalsePatternDisciplineAnalyzerTests
{
    /// <summary>The collaborator surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        namespace Shop.Loans
        {
            public interface IServiceCollection
            {
                IServiceCollection AddSingleton(object instance);
            }

            public interface ICommandMediator
            {
            }

            public interface ILoanRepository
            {
            }

            public abstract class AggregateRoot
            {
            }

            public sealed class Loan : AggregateRoot
            {
            }

            public interface ISagaOrchestrator
            {
            }

            public abstract class SagaOrchestrator : ISagaOrchestrator
            {
            }

            public interface IMessageGuard<TMessage>
            {
            }

            public sealed record RenewLoanCommand(string Id);
        }
        """;

    /// <summary>LS2097 reports a Mappings type in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports a Mappings type in Application")]
    public Task ReportsAMappingsTypeInApplication() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            """
            namespace Shop.Spending.Application.Loans;

            internal static class {|LS2097:LoanMappings|}
            {
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Loans/LoanMappings.cs");

    /// <summary>LS2097 reports an Orchestrator type in Application outside a saga process.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports an Orchestrator type in Application outside a saga process")]
    public Task ReportsAnOrchestratorTypeInApplicationOutsideASagaProcess() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            """
            namespace Shop.Spending.Application.Loans;

            internal sealed class {|LS2097:LoanOrchestrator|}
            {
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Loans/LoanOrchestrator.cs");

    /// <summary>LS2097 accepts a saga orchestrator in the Processes folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 accepts a saga orchestrator in the Processes folder")]
    public Task AcceptsASagaOrchestratorInTheProcessesFolder() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Processes/Stubs.cs", Stubs),
                ("Shop.Spending/Application/Processes/LoanOrchestrator.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Application.Processes;

                    internal sealed class LoanOrchestrator : SagaOrchestrator
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 stays quiet for a Mappings type outside Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 stays quiet for a Mappings type outside Application")]
    public Task StaysQuietForAMappingsTypeOutsideApplication() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            """
            namespace Shop.Spending.Infrastructure.Loans;

            internal static class LoanMappings
            {
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Infrastructure/Loans/LoanMappings.cs");

    /// <summary>LS2097 reports a no-op Add extension on IServiceCollection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports a no-op Add extension on IServiceCollection")]
    public Task ReportsANoOpAddExtensionOnIServiceCollection() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/MailRegistration.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Infrastructure;

                    internal static class MailRegistration
                    {
                        public static IServiceCollection {|LS2097:AddMailServices|}(this IServiceCollection services)
                        {
                            return services;
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 accepts an Add extension that registers a service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 accepts an Add extension that registers a service")]
    public Task AcceptsAnAddExtensionThatRegistersAService() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/MailRegistration.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Infrastructure;

                    internal static class MailRegistration
                    {
                        public static IServiceCollection AddMailServices(this IServiceCollection services)
                        {
                            return services.AddSingleton(new object());
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 reports an extension method on ICommandMediator.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports an extension method on ICommandMediator")]
    public Task ReportsAnExtensionMethodOnICommandMediator() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Stubs.cs", Stubs),
                ("Shop.Spending/Application/LoanMediatorExtensions.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Application;

                    internal static class LoanMediatorExtensions
                    {
                        public static void {|LS2097:RenewViaMediator|}(this ICommandMediator mediator)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 reports an extension method on a repository interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports an extension method on a repository interface")]
    public Task ReportsAnExtensionMethodOnARepositoryInterface() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Stubs.cs", Stubs),
                ("Shop.Spending/Application/LoanRepositoryExtensions.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Application;

                    internal static class LoanRepositoryExtensions
                    {
                        public static void {|LS2097:RenewViaRepository|}(this ILoanRepository repository)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 reports an extension method on an aggregate root subtype.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports an extension method on an aggregate root subtype")]
    public Task ReportsAnExtensionMethodOnAnAggregateRootSubtype() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Stubs.cs", Stubs),
                ("Shop.Spending/Application/LoanExtensions.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Application;

                    internal static class LoanExtensions
                    {
                        public static void {|LS2097:RenewExternally|}(this Loan loan)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 stays quiet for an extension method under a Platform folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 stays quiet for an extension method under a Platform folder")]
    public Task StaysQuietForAnExtensionMethodUnderAPlatformFolder() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Stubs.cs", Stubs),
                ("Shop.Platform/Application/LoanMediatorExtensions.cs", """
                    using Shop.Loans;

                    namespace Shop.Platform.Application;

                    internal static class LoanMediatorExtensions
                    {
                        public static void RenewViaMediator(this ICommandMediator mediator)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 reports a Guard type in Application that implements no guard contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 reports a Guard type in Application implementing no guard contract")]
    public Task ReportsAGuardTypeInApplicationImplementingNoGuardContract() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            """
            namespace Shop.Spending.Application.Loans;

            internal sealed class {|LS2097:LoanGuard|}
            {
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Loans/LoanGuard.cs");

    /// <summary>LS2097 accepts a Guard type that implements the message guard contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 accepts a Guard type that implements the message guard contract")]
    public Task AcceptsAGuardTypeThatImplementsTheMessageGuardContract() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            [
                ("Shop.Spending/Application/Loans/Stubs.cs", Stubs),
                ("Shop.Spending/Application/Loans/LoanGuard.cs", """
                    using Shop.Loans;

                    namespace Shop.Spending.Application.Loans;

                    internal sealed class LoanGuard : IMessageGuard<RenewLoanCommand>
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2097 accepts an abstract Guard base type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2097 accepts an abstract Guard base type")]
    public Task AcceptsAnAbstractGuardBaseType() =>
        Verify.AnalyzerAsync<FalsePatternDisciplineAnalyzer>(
            """
            namespace Shop.Spending.Application.Loans;

            internal abstract class LoanGuard
            {
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Loans/LoanGuard.cs");
}

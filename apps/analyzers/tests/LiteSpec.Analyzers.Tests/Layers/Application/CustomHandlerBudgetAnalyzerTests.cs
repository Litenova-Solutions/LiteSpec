using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2092, unreasoned or generatable custom handlers.</summary>
public sealed class CustomHandlerBudgetAnalyzerTests
{
    /// <summary>The handler surface the test sources name, declared in one file of the project.</summary>
    private const string Stubs = """
        using System.Threading;
        using System.Threading.Tasks;

        namespace Shop.Loans
        {
            public interface ICommandHandler<TCommand>
            {
                Task ExecuteAsync(TCommand command, CancellationToken cancellationToken);
            }

            public interface IQueryHandler<TQuery, TResult>
            {
                Task<TResult> ExecuteAsync(TQuery query, CancellationToken cancellationToken);
            }

            public sealed record RenewLoanCommand(string Id);

            public sealed record RenewLoanResult(decimal Amount);

            public sealed record ReadLoanQuery(string Id);

            public sealed class Loan
            {
                public Loan(decimal amount) => Amount = amount;

                public decimal Amount { get; private set; }

                public void Renew() => Amount += 1;
            }

            public interface ILoanRepository
            {
                Task<Loan> FindAsync(string id, CancellationToken cancellationToken);
            }

            public interface ICommandMediator
            {
                Task SendAsync(object command, CancellationToken cancellationToken);
            }
        }
        """;

    /// <summary>Builds a Bridge v2 payload carrying the given custom-handler entries JSON.</summary>
    /// <param name="customHandlers">The customHandlers array JSON.</param>
    /// <returns>The bridge JSON text.</returns>
    private static string Bridge(string customHandlers) => $$"""
        {
          "schemaVersion": 2,
          "modules": ["shop"],
          "useCases": [],
          "events": [],
          "reactions": [],
          "generatedTypes": [],
          "sanctionedPartials": [],
          "customHandlers": {{customHandlers}},
          "endpoints": [],
          "crossModuleReaders": [],
          "readerRegistrations": []
        }
        """;

    /// <summary>LS2092 reports a hand-written handler the bridge never declares as custom.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 reports a hand-written handler the bridge never declares as custom")]
    public Task ReportsAHandWrittenHandlerTheBridgeNeverDeclaresAsCustom() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class {|LS2092:RenewLoanHandler|} : ICommandHandler<RenewLoanCommand>
                    {
                        public Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken) =>
                            Task.CompletedTask;
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("[]"))],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 reports a declared custom handler whose reason is missing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 reports a declared custom handler whose reason is missing")]
    public Task ReportsADeclaredCustomHandlerWhoseReasonIsMissing() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class {|LS2092:RenewLoanHandler|} : ICommandHandler<RenewLoanCommand>
                    {
                        public Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken) =>
                            Task.CompletedTask;
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("""
                [
                  {
                    "useCaseId": "use-case/shop.renew-loan",
                    "module": "shop",
                    "handlerType": "RenewLoanHandler"
                  }
                ]
                """))],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 reports a reasoned custom handler that matches a generatable template.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 reports a reasoned custom handler matching a generatable template")]
    public Task ReportsAReasonedCustomHandlerMatchingAGeneratableTemplate() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class {|LS2092:RenewLoanHandler|} : ICommandHandler<RenewLoanCommand>
                    {
                        private readonly ILoanRepository _loans;

                        public RenewLoanHandler(ILoanRepository loans) => _loans = loans;

                        public async Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken)
                        {
                            var loan = await _loans.FindAsync(command.Id, cancellationToken);
                            _ = loan.Amount;
                        }
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("""
                [
                  {
                    "useCaseId": "use-case/shop.renew-loan",
                    "module": "shop",
                    "handlerType": "RenewLoanHandler",
                    "customHandlerReason": "coords-the-renewal-saga"
                  }
                ]
                """))],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 accepts a reasoned custom handler with branching multi-step logic.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 accepts a reasoned custom handler with branching multi-step logic")]
    public Task AcceptsAReasonedCustomHandlerWithBranchingMultiStepLogic() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class RenewLoanHandler : ICommandHandler<RenewLoanCommand>
                    {
                        private readonly ILoanRepository _loans;
                        private readonly ICommandMediator _mediator;

                        public RenewLoanHandler(ILoanRepository loans, ICommandMediator mediator)
                        {
                            _loans = loans;
                            _mediator = mediator;
                        }

                        public async Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken)
                        {
                            var loan = await _loans.FindAsync(command.Id, cancellationToken);
                            if (loan.Amount > 1000)
                            {
                                await _mediator.SendAsync(command, cancellationToken);
                            }

                            loan.Renew();
                        }
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("""
                [
                  {
                    "useCaseId": "use-case/shop.renew-loan",
                    "module": "shop",
                    "handlerType": "RenewLoanHandler",
                    "customHandlerReason": "coords-the-renewal-saga"
                  }
                ]
                """))],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 accepts a reasoned custom handler with several sequential calls and no branching.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 accepts a reasoned custom handler with several sequential calls")]
    public Task AcceptsAReasonedCustomHandlerWithSeveralSequentialCalls() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class RenewLoanHandler : ICommandHandler<RenewLoanCommand>
                    {
                        private readonly ILoanRepository _loans;
                        private readonly ICommandMediator _mediator;

                        public RenewLoanHandler(ILoanRepository loans, ICommandMediator mediator)
                        {
                            _loans = loans;
                            _mediator = mediator;
                        }

                        public async Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken)
                        {
                            var loan = await _loans.FindAsync(command.Id, cancellationToken);
                            loan.Renew();
                            await _mediator.SendAsync(command, cancellationToken);
                        }
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("""
                [
                  {
                    "useCaseId": "use-case/shop.renew-loan",
                    "module": "shop",
                    "handlerType": "RenewLoanHandler",
                    "customHandlerReason": "coords-the-renewal-saga"
                  }
                ]
                """))],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 stays quiet under a Bridge v1 payload.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 stays quiet under a Bridge v1 payload")]
    public Task StaysQuietUnderABridgeV1Payload() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class RenewLoanHandler : ICommandHandler<RenewLoanCommand>
                    {
                        public Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken) =>
                            Task.CompletedTask;
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", """
                {
                  "schemaVersion": 1,
                  "modules": ["shop"],
                  "useCases": [],
                  "events": [],
                  "reactions": []
                }
                """)],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 stays quiet without a model bridge.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 stays quiet without a model bridge")]
    public Task StaysQuietWithoutAModelBridge() =>
        Verify.AnalyzerAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/UseCases/Stubs.cs", Stubs),
                ("Shop.Spending/Application/UseCases/RenewLoan/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.UseCases.RenewLoan;

                    internal sealed class RenewLoanHandler : ICommandHandler<RenewLoanCommand>
                    {
                        public Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken) =>
                            Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2092 stays quiet for a handler declared outside the use-case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2092 stays quiet for a handler declared outside the use-case folders")]
    public Task StaysQuietForAHandlerDeclaredOutsideTheUseCaseFolders() =>
        Verify.AnalyzerWithRecordsAsync<CustomHandlerBudgetAnalyzer>(
            [
                ("Shop.Spending/Application/Handlers/Stubs.cs", Stubs),
                ("Shop.Spending/Application/Handlers/RenewLoanHandler.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Shop.Loans;

                    namespace Shop.Spending.Application.Handlers;

                    internal sealed class RenewLoanHandler : ICommandHandler<RenewLoanCommand>
                    {
                        public Task ExecuteAsync(RenewLoanCommand command, CancellationToken cancellationToken) =>
                            Task.CompletedTask;
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge("[]"))],
            assemblyName: "Shop.Spending");
}

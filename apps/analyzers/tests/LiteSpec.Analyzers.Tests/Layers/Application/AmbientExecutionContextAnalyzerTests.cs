using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2044, the ambient execution context rule.</summary>
public sealed class AmbientExecutionContextAnalyzerTests
{
    /// <summary>LS2044 reports an ambient execution context read in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 reports an ambient execution context read in Application")]
    public Task ReportsAnAmbientReadInApplication() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();

                public string EmployeeId => string.Empty;
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public string Handle() => AmbientExecutionContext.{|LS2044:Current|}.EmployeeId;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2044 reports an ambient execution context read in WebApi.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 reports an ambient execution context read in WebApi")]
    public Task ReportsAnAmbientReadInWebApi() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();

                public string EmployeeId => string.Empty;
            }

            internal sealed class SubmitExpenseEndpoint
            {
                public string Handle() => AmbientExecutionContext.{|LS2044:Current|}.EmployeeId;
            }
            """, path: "Claimwick.Spending/WebApi/SubmitExpense/SubmitExpenseEndpoint.cs");

    /// <summary>LS2044 reports each ambient execution context read in one file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 reports each ambient execution context read in one file")]
    public Task ReportsEachAmbientReadInOneFile() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();

                public string EmployeeId => string.Empty;
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public string First() => AmbientExecutionContext.{|LS2044:Current|}.EmployeeId;

                public string Second() => AmbientExecutionContext.{|LS2044:Current|}.EmployeeId;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2044 accepts an injected execution context.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 accepts an injected execution context")]
    public Task AcceptsAnInjectedExecutionContext() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public interface IExecutionContext
            {
                string EmployeeId { get; }
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                private readonly IExecutionContext _executionContext;

                public SubmitExpenseCommandHandler(IExecutionContext executionContext)
                {
                    _executionContext = executionContext;
                }

                public string Handle() => _executionContext.EmployeeId;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2044 accepts an unrelated Current property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 accepts an unrelated Current property")]
    public Task AcceptsAnUnrelatedCurrentProperty() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class LedgerCursor
            {
                public static LedgerCursor Current => new();

                public string Position => string.Empty;
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public string Handle() => LedgerCursor.Current.Position;
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2044 accepts the ambient read inside nameof.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 accepts the ambient read inside nameof")]
    public Task AcceptsTheAmbientReadInsideNameof() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();
            }

            internal sealed class SubmitExpenseCommandHandler
            {
                public string Handle() => nameof(AmbientExecutionContext.Current);
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

    /// <summary>LS2044 stays silent for an ambient execution context read in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 stays silent for an ambient execution context read in Domain")]
    public Task StaysSilentInDomain() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();

                public string EmployeeId => string.Empty;
            }

            public sealed class ExpensePolicy
            {
                public string Handle() => AmbientExecutionContext.Current.EmployeeId;
            }
            """, path: "Claimwick.Spending/Domain/Expenses/ExpensePolicy.cs");

    /// <summary>LS2044 stays silent for an ambient execution context read in Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</proves>
    [Fact(DisplayName = "LS2044 stays silent for an ambient execution context read in Infrastructure")]
    public Task StaysSilentInInfrastructure() =>
        Verify.AnalyzerAsync<AmbientExecutionContextAnalyzer>("""
            namespace Claimwick.Spending;

            public sealed class AmbientExecutionContext
            {
                public static AmbientExecutionContext Current => new();

                public string EmployeeId => string.Empty;
            }

            internal sealed class ExpenseRepository
            {
                public string Handle() => AmbientExecutionContext.Current.EmployeeId;
            }
            """, path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs");
}

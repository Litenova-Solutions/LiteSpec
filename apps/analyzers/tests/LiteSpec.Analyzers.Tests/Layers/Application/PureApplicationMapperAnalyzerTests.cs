using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2049, the pure application mapper rule.</summary>
public sealed class PureApplicationMapperAnalyzerTests
{
    /// <summary>LS2049 reports an asynchronous member in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports an asynchronous member in a mappings class")]
    public Task ReportsAnAsynchronousMemberInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static async Task<ReadLoanQueryResult> {|LS2049:ToResultAsync|}(Loan loan)
                {
                    await Task.Yield();
                    return new ReadLoanQueryResult(loan.Amount);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a repository parameter in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a repository parameter in a mappings class")]
    public Task ReportsARepositoryParameterInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public interface ILoanRepository
            {
                Loan? Find(int id);
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan loan, {|LS2049:ILoanRepository|} loanRepository) =>
                    new(loan.Amount);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a mediator parameter in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a mediator parameter in a mappings class")]
    public Task ReportsAMediatorParameterInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public interface IQueryMediator
            {
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan loan, {|LS2049:IQueryMediator|} queryMediator) =>
                    new(loan.Amount);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a read context parameter in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a read context parameter in a mappings class")]
    public Task ReportsAReadContextParameterInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public interface IReadDbContext
            {
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan loan, {|LS2049:IReadDbContext|} readContext) =>
                    new(loan.Amount);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a domain exception throw in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a domain exception throw in a mappings class")]
    public Task ReportsADomainExceptionThrowInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public abstract class DomainException : Exception
            {
                protected DomainException(string code)
                    : base(code)
                {
                }
            }

            public sealed class LoanMissingDomainException : DomainException
            {
                public LoanMissingDomainException()
                    : base("loan.missing")
                {
                }
            }

            public sealed class Loan
            {
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan? loan) =>
                    loan is null ? throw new {|LS2049:LoanMissingDomainException|}() : new ReadLoanQueryResult(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts a pure mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts a pure mappings class")]
    public Task AcceptsAPureMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan loan) =>
                    new(loan.Amount);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts an asynchronous member outside a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts an asynchronous member outside a mappings class")]
    public Task AcceptsAnAsynchronousMemberOutsideAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class LoanTotals
            {
                public static async Task<ReadLoanQueryResult> ToResultAsync(Loan loan)
                {
                    await Task.Yield();
                    return new ReadLoanQueryResult(loan.Amount);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts a generic exception throw in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts a generic exception throw in a mappings class")]
    public Task AcceptsAGenericExceptionThrowInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(Loan? loan) =>
                    loan is null ? throw new ArgumentNullException(nameof(loan)) : new ReadLoanQueryResult(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts array parameters and an array result in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts array parameters and an array result in a mappings class")]
    public Task AcceptsArrayParametersAndAnArrayResultInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public sealed record ReadLoanQueryResult(int[] Lengths);

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(byte[] bytes, string[] labels) =>
                    new([bytes.Length, labels.Length]);

                public static int[] ToLengths(byte[] bytes) =>
                    [bytes.Length];
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 stays silent outside Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 stays silent outside Application")]
    public Task StaysSilentOutsideApplication() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public decimal Amount { get; }
            }

            public sealed record ReadLoanQueryResult(decimal Amount);

            internal static class ReadLoanMappings
            {
                public static async Task<ReadLoanQueryResult> ToResultAsync(Loan loan)
                {
                    await Task.Yield();
                    return new ReadLoanQueryResult(loan.Amount);
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2049 accepts a sealed class session-named data carrier in an Inputs folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts a sealed class session-named data carrier in an Inputs folder")]
    public Task AcceptsASealedClassSessionDataCarrierInAnInputsFolder() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Spending.Application.UseCases.ReadLoan.Inputs;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            public sealed class ReadLoanQueryResult
            {
                public ReadLoanQueryResult(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(LoanSession loanSession) =>
                    new(loanSession.LoanId);
            }
            """, path: "Shop.Spending/Application/UseCases/ReadLoan/Inputs/Source.cs");

    /// <summary>LS2049 reports a method-less sealed class session service in an Outputs namespace outside a data carrier folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a method-less sealed class session service in an Outputs namespace outside a data carrier folder")]
    public Task ReportsAMethodLessSealedClassSessionServiceInAnOutputsNamespace() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Spending.Application.UseCases.ReadLoan.Outputs;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            public sealed class ReadLoanQueryResult
            {
                public ReadLoanQueryResult(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult({|LS2049:LoanSession|} loanSession) =>
                    new(loanSession.LoanId);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 reports a sealed class session service with a method in a mappings class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a sealed class session service with a method in a mappings class")]
    public Task ReportsASealedClassSessionServiceInAMappingsClass() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Loans;

            public sealed class LoanSession
            {
                public LoanSession(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }

                public string Describe() => LoanId;
            }

            public sealed class ReadLoanQueryResult
            {
                public ReadLoanQueryResult(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult({|LS2049:LoanSession|} loanSession) =>
                    new(loanSession.LoanId);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2049 accepts a process part state in a Ports namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 accepts a process part state in a Ports namespace")]
    public Task AcceptsAProcessPartStateInAPortsNamespace() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Spending.Ports;

            public sealed class LoanProcessState
            {
                public LoanProcessState(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }

                public string Describe() => LoanId;
            }

            public sealed class ReadLoanQueryResult
            {
                public ReadLoanQueryResult(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult(LoanProcessState loanProcessState) =>
                    new(loanProcessState.LoanId);
            }
            """, path: "Shop.Spending/Application/Processes/Source.cs");

    /// <summary>LS2049 reports a read-model reader in a Ports namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#project-queries-directly</proves>
    [Fact(DisplayName = "LS2049 reports a read-model reader in a Ports namespace")]
    public Task ReportsAReadModelReaderInAPortsNamespace() =>
        Verify.AnalyzerAsync<PureApplicationMapperAnalyzer>("""
            namespace Shop.Spending.Ports;

            public sealed class LoanSessionReader
            {
                public LoanSessionReader(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }

                public string Describe() => LoanId;
            }

            public sealed class ReadLoanQueryResult
            {
                public ReadLoanQueryResult(string loanId)
                {
                    LoanId = loanId;
                }

                public string LoanId { get; init; }
            }

            internal static class ReadLoanMappings
            {
                public static ReadLoanQueryResult ToResult({|LS2049:LoanSessionReader|} loanSessionReader) =>
                    new(loanSessionReader.LoanId);
            }
            """, path: "Shop.Spending/Application/ReadModels/Source.cs");
}

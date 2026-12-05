using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2050, the pure message parser rule.</summary>
public sealed class PureMessageParserAnalyzerTests
{
    /// <summary>LS2050 reports a repository held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a repository held by a parser")]
    public Task ReportsARepositoryHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface ILoanRepository
            {
                Loan? Find(int id);
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:ILoanRepository|} loanRepository)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a read context held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a read context held by a parser")]
    public Task ReportsAReadContextHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface IReadDbContext
            {
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:IReadDbContext|} readContext)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a query mediator held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a query mediator held by a parser")]
    public Task ReportsAQueryMediatorHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface IQueryMediator
            {
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:IQueryMediator|} queryMediator)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a rulebook held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a rulebook held by a parser")]
    public Task ReportsARulebookHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface ILoanRulebook
            {
                bool Allows(decimal amount);
            }

            internal sealed class SubmitLoanCommandParser({|LS2050:ILoanRulebook|} rulebook)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 reports a port held by a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 reports a port held by a parser")]
    public Task ReportsAPortHeldByAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>(
            [("Shop.Spending/Application/Parser.cs", """
                using Shop.Loans.Ports;

                namespace Shop.Loans;

                public sealed record SubmitLoanCommand(string Amount);

                public sealed record ParsedLoan(decimal Amount);

                public interface IMessageParser<TMessage, TParsed>
                {
                    TParsed Parse(TMessage message);
                }

                internal sealed class SubmitLoanCommandParser({|LS2050:ILoanPort|} loanPort)
                    : IMessageParser<SubmitLoanCommand, ParsedLoan>
                {
                    public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
                }
                """),
            ("Shop.Spending/Application/Ports.cs", """
                namespace Shop.Loans.Ports;

                public interface ILoanPort
                {
                    decimal ReadLimit();
                }
                """)]);

    /// <summary>LS2050 accepts a parser holding only parsed values.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 accepts a parser holding only parsed values")]
    public Task AcceptsAParserHoldingOnlyParsedValues() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            internal sealed class SubmitLoanCommandParser
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) =>
                    new(decimal.TryParse(message.Amount, out var amount) ? amount : 0m);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 accepts a repository held outside a parser.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 accepts a repository held outside a parser")]
    public Task AcceptsARepositoryHeldOutsideAParser() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public sealed record SubmitLoanCommand(string Amount);

            public interface ILoanRepository
            {
                Loan? Find(int id);
            }

            internal sealed class SubmitLoanCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(SubmitLoanCommand command)
                {
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2050 stays silent outside Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</proves>
    [Fact(DisplayName = "LS2050 stays silent outside Application")]
    public Task StaysSilentOutsideApplication() =>
        Verify.AnalyzerAsync<PureMessageParserAnalyzer>("""
            namespace Shop.Loans;

            public sealed record SubmitLoanCommand(string Amount);

            public sealed record ParsedLoan(decimal Amount);

            public interface IMessageParser<TMessage, TParsed>
            {
                TParsed Parse(TMessage message);
            }

            public interface ILoanRepository
            {
            }

            internal sealed class SubmitLoanCommandParser(ILoanRepository loanRepository)
                : IMessageParser<SubmitLoanCommand, ParsedLoan>
            {
                public ParsedLoan Parse(SubmitLoanCommand message) => new(0m);
            }
            """, path: "Shop.Spending/Domain/Source.cs");
}
